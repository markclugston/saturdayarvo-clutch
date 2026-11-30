using System.Data;
using System.Globalization;
using Clutch.API.Api.ProblemDetails;
using Clutch.API.Domain.Accounts;
using Clutch.API.Domain.Imports;
using Clutch.API.Domain.Transactions;
using Clutch.API.Infrastructure.Imports;
using Clutch.API.Infrastructure.Persistence;
using Clutch.API.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace Clutch.API.Application.Imports;

public sealed class ImportReviewService(
    AppDbContext dbContext,
    CsvImportParser parser,
    AccountImportLease importLease,
    ImportAuditWriter auditWriter,
    IImportAttemptLimiter attemptLimiter,
    CsvFileConfigurationService configurationService,
    TimeProvider timeProvider)
{
    private const string IncompleteSelectionMessage =
        "Select a CSV file configuration or enter a new one.";
    private static readonly TimeSpan ReviewLifetime = TimeSpan.FromMinutes(5);

    /// <summary>Room for the upload's form fields and multipart framing beside the file.</summary>
    public const long UploadFormAllowanceBytes = 64 * 1024;

    public async Task<ImportReviewResponse> CreateAsync(
        string ownerUserId,
        Guid accountId,
        Stream file,
        long fileSize,
        CsvFileConfigurationSelection selection,
        CancellationToken cancellationToken)
    {
        var admission = await AdmitAsync(ownerUserId, accountId, declaredUploadBytes: null, cancellationToken);
        return await CreateAsync(ownerUserId, admission, file, fileSize, selection, cancellationToken);
    }

    /// <summary>
    /// Checks an upload before its body is read: account ownership, then the attempt limit (one
    /// attempt is counted), then the declared upload size. Each refusal is the response a full
    /// upload would get.
    /// </summary>
    public async Task<ImportAdmission> AdmitAsync(
        string ownerUserId,
        Guid accountId,
        long? declaredUploadBytes,
        CancellationToken cancellationToken)
    {
        var account = await FindAccountAsync(ownerUserId, accountId, cancellationToken);
        var limits = await GetLimitsAsync(cancellationToken);
        if (!await attemptLimiter.TryConsumeAsync(
            ownerUserId,
            limits.MaxImportAttemptsPerUserPerMinute,
            cancellationToken))
        {
            await auditWriter.WriteAsync(
                account.Description,
                ownerUserId,
                "RateLimitExceeded",
                cancellationToken);
            throw Problem(
                StatusCodes.Status429TooManyRequests,
                "The import attempt limit has been reached.",
                "RateLimitExceeded");
        }

        var admission = new ImportAdmission(
            accountId,
            limits,
            limits.MaxFileSizeBytes + UploadFormAllowanceBytes);
        if (declaredUploadBytes > admission.MaximumUploadBytes)
        {
            await RejectFileSizeAsync(account.Description, ownerUserId, cancellationToken);
        }

        return admission;
    }

    /// <summary>Creates a review for an upload that <see cref="AdmitAsync"/> admitted.</summary>
    public async Task<ImportReviewResponse> CreateAsync(
        string ownerUserId,
        ImportAdmission admission,
        Stream file,
        long fileSize,
        CsvFileConfigurationSelection selection,
        CancellationToken cancellationToken)
    {
        // Read again: the upload arrived after admission, and the active import may have changed.
        var accountId = admission.AccountId;
        var account = await FindAccountAsync(ownerUserId, accountId, cancellationToken);
        var requested = ReadSelection(selection);
        var limits = admission.Limits;
        if (fileSize > limits.MaxFileSizeBytes)
        {
            await RejectFileSizeAsync(account.Description, ownerUserId, cancellationToken);
        }

        var validationStartedAt = ImportMetrics.StartConfigurationOperation();
        ResolvedConfiguration configuration;
        try
        {
            configuration = requested.IsChange
                ? await ValidateChangeAsync(
                    ownerUserId,
                    account.CurrencyCode,
                    requested.ConfigurationId,
                    selection,
                    cancellationToken)
                : await LoadSavedConfigurationAsync(
                    ownerUserId,
                    requested.ConfigurationId!.Value,
                    cancellationToken);
        }
        catch (RejectedConfigurationException rejected)
        {
            // Only a change is a configuration operation; one sent with a version asks for an update.
            if (requested.IsChange && SaveOutcome(rejected.EventCode) is { } rejectedOutcome)
            {
                RecordSave(selection.ConfigurationVersion is not null, rejectedOutcome, validationStartedAt);
            }

            await auditWriter.WriteAsync(
                account.Description,
                ownerUserId,
                rejected.EventCode,
                cancellationToken);
            throw rejected.Problem;
        }

        var mapping = configuration.Mapping;
        var now = timeProvider.GetUtcNow();
        if (account.ActiveImportId is not null)
        {
            await ExpireStaleReviewAsync(
                account.Id,
                account.ActiveImportId.Value,
                account.Description,
                now,
                cancellationToken);
        }

        CsvImportResult parsed;
        try
        {
            parsed = await parser.ParseAsync(
                file,
                account.CurrencyCode,
                mapping,
                limits,
                cancellationToken);
        }
        catch (ImportValidationException exception)
        {
            await auditWriter.WriteAsync(
                account.Description,
                ownerUserId,
                exception.Code,
                cancellationToken);
            throw ToProblem(exception);
        }

        var reviewId = Guid.NewGuid();
        var strategy = dbContext.Database.CreateExecutionStrategy();
        var saveStartedAt = ImportMetrics.StartConfigurationOperation();
        var saveOutcome = "failed";
        CreationAttempt attempt;
        try
        {
            attempt = await strategy.ExecuteAsync(async () =>
            {
                dbContext.ChangeTracker.Clear();
                await using var transaction = await dbContext.Database.BeginTransactionAsync(
                    IsolationLevel.ReadCommitted,
                    cancellationToken);
                // The configuration is written before the account row is leased, which is the order
                // deletion locks them in. Any later failure rolls the write back.
                CsvFileConfigurationSaveResult? saved = null;
                if (configuration.Change is { } change)
                {
                    saved = await configurationService.SaveAsync(ownerUserId, change, cancellationToken);
                    if (saved.IsRejected)
                    {
                        await transaction.RollbackAsync(cancellationToken);
                        dbContext.ChangeTracker.Clear();
                        // A retried attempt can be rejected by the save its first attempt committed.
                        return new CreationAttempt(
                            await FindCreatedReviewAsync(
                                ownerUserId, reviewId, account.CurrencyCode, cancellationToken),
                            saved);
                    }
                }

                if (!await importLease.TryAcquireAsync(accountId, reviewId, cancellationToken))
                {
                    var existing = await FindCreatedReviewAsync(
                        ownerUserId, reviewId, account.CurrencyCode, cancellationToken);
                    await transaction.RollbackAsync(cancellationToken);
                    dbContext.ChangeTracker.Clear();
                    return new CreationAttempt(existing, saved);
                }

                var createdAt = timeProvider.GetUtcNow();
                var review = new ImportReview(
                    reviewId,
                    accountId,
                    ownerUserId,
                    createdAt,
                    createdAt.Add(ReviewLifetime),
                    ImportMappingSerializer.CurrentSchemaVersion,
                    ImportMappingSerializer.Serialize(mapping),
                    saved?.ConfigurationId ?? configuration.SavedConfigurationId,
                    newCsvFileConfigurationName: null);
                review.AddRows(await CreateReviewRows(
                    review.Id,
                    parsed.Rows,
                    accountId,
                    mapping.BalanceColumn is not null,
                    cancellationToken));
                dbContext.ImportReviews.Add(review);
                auditWriter.Add(account.Description, ownerUserId, "ReviewCreated", createdAt);
                var result = ToResponse(review, account.CurrencyCode);
                await dbContext.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return new CreationAttempt(result, saved);
            });
            saveOutcome = SaveOutcome(attempt);
        }
        finally
        {
            if (configuration.Change is { } change)
            {
                RecordSave(change.UpdatedConfigurationId is not null, saveOutcome, saveStartedAt);
            }
        }

        if (attempt.Response is not null)
        {
            return attempt.Response;
        }

        if (attempt.Save is { IsRejected: true })
        {
            var rejected = RejectSave(attempt.Save.Status);
            await auditWriter.WriteAsync(
                account.Description,
                ownerUserId,
                rejected.EventCode,
                cancellationToken);
            throw rejected.Problem;
        }

        await auditWriter.WriteAsync(
            account.Description,
            ownerUserId,
            "ConcurrentImportRejected",
            cancellationToken);
        throw Problem(
            StatusCodes.Status409Conflict,
            "An import is already active for this account.",
            "ConcurrentImport");
    }

    public async Task CancelAsync(
        string ownerUserId,
        Guid reviewId,
        CancellationToken cancellationToken)
    {
        var review = await dbContext.ImportReviews
            .AsNoTracking()
            .Where(candidate => candidate.Id == reviewId)
            .Join(
                dbContext.Accounts
                    .AsNoTracking()
                    .Where(account => account.OwnerUserId == ownerUserId),
                candidate => candidate.AccountId,
                account => account.Id,
                (candidate, account) => new
                {
                    candidate.Id,
                    candidate.AccountId,
                    AccountDescription = account.Description,
                })
            .SingleOrDefaultAsync(cancellationToken);
        if (review is null)
        {
            throw ReviewNotFound();
        }

        if (!await CancelReadyAsync(
            ownerUserId,
            review.AccountId,
            reviewId,
            review.AccountDescription,
            cancellationToken))
        {
            throw Problem(
                StatusCodes.Status409Conflict,
                "The import has changed.",
                "Recheck the account import status before continuing.",
                "ImportChanged");
        }
    }

    public async Task CancelActiveAsync(
        string ownerUserId,
        Guid accountId,
        CancellationToken cancellationToken)
    {
        var account = await OwnedAccounts(ownerUserId)
            .AsNoTracking()
            .Where(candidate => candidate.Id == accountId)
            .Select(candidate => new { candidate.ActiveImportId, candidate.Description })
            .SingleOrDefaultAsync(cancellationToken);
        if (account is null)
        {
            throw AccountNotFound();
        }

        if (account.ActiveImportId is Guid reviewId
            && !await CancelReadyAsync(
                ownerUserId,
                accountId,
                reviewId,
                account.Description,
                cancellationToken))
        {
            throw Problem(
                StatusCodes.Status409Conflict,
                "The active import is still processing or has already changed. Try again shortly.",
                "ImportNotEndable");
        }
    }

    public async Task<ImportCoordinationOutcome<bool>> EndReviewElsewhereAsync(
        string ownerUserId,
        Guid accountId,
        Guid reviewId,
        CancellationToken cancellationToken)
    {
        using var measurement = ImportMetrics.StartCoordination(ImportCoordinationOperation.End);
        var now = timeProvider.GetUtcNow();
        var strategy = dbContext.Database.CreateExecutionStrategy();
        var outcome = await strategy.ExecuteAsync(async () =>
        {
            dbContext.ChangeTracker.Clear();
            await using var transaction = await dbContext.Database.BeginTransactionAsync(
                IsolationLevel.ReadCommitted,
                cancellationToken);
            var account = await OwnedAccounts(ownerUserId)
                .AsNoTracking()
                .Where(candidate => candidate.Id == accountId)
                .Select(candidate => candidate.Description)
                .SingleOrDefaultAsync(cancellationToken);
            if (account is null)
            {
                await transaction.RollbackAsync(cancellationToken);
                return ImportCoordinationOutcome<bool>.Failed(ImportCoordinationError.AccountNotFound);
            }

            var review = await OwnedReviews(ownerUserId)
                .AsNoTracking()
                .Where(candidate => candidate.Id == reviewId && candidate.AccountId == accountId)
                .Select(candidate => new
                {
                    candidate.State,
                    candidate.ExpiresAtUtc,
                    candidate.EndedByUserId,
                    candidate.EndedAtUtc,
                })
                .SingleOrDefaultAsync(cancellationToken);
            if (review is null)
            {
                var existsInAnotherAccount = await dbContext.ImportReviews
                    .AsNoTracking()
                    .AnyAsync(candidate => candidate.Id == reviewId, cancellationToken);
                await transaction.RollbackAsync(cancellationToken);
                return ImportCoordinationOutcome<bool>.Failed(
                    existsInAnotherAccount
                        ? ImportCoordinationError.ReviewNotFound
                        : ImportCoordinationError.ImportChanged);
            }

            if (IsExternallyEnded(review.State, review.EndedByUserId, review.EndedAtUtc))
            {
                await transaction.RollbackAsync(cancellationToken);
                return ImportCoordinationOutcome<bool>.Succeeded(true);
            }

            if (review.State == ImportReviewState.Processing)
            {
                await transaction.RollbackAsync(cancellationToken);
                return ImportCoordinationOutcome<bool>.Failed(ImportCoordinationError.ImportNotEndable);
            }

            if (review.State != ImportReviewState.Ready || review.ExpiresAtUtc <= now)
            {
                await transaction.RollbackAsync(cancellationToken);
                return ImportCoordinationOutcome<bool>.Failed(ImportCoordinationError.ImportChanged);
            }

            var locked = await OwnedReviews(ownerUserId)
                .Where(candidate =>
                    candidate.Id == reviewId
                    && candidate.AccountId == accountId
                    && candidate.State == ImportReviewState.Ready
                    && candidate.ExpiresAtUtc > now
                    && dbContext.Accounts.Any(ownedAccount =>
                        ownedAccount.Id == accountId
                        && ownedAccount.OwnerUserId == ownerUserId
                        && ownedAccount.ActiveImportId == candidate.Id))
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(candidate => candidate.State, candidate => candidate.State),
                    cancellationToken);

            if (locked != 1)
            {
                var latest = await OwnedReviews(ownerUserId)
                    .AsNoTracking()
                    .Where(candidate => candidate.Id == reviewId && candidate.AccountId == accountId)
                    .Select(candidate => new
                    {
                        candidate.State,
                        candidate.EndedByUserId,
                        candidate.EndedAtUtc,
                    })
                    .SingleOrDefaultAsync(cancellationToken);
                await transaction.RollbackAsync(cancellationToken);
                if (latest is not null
                    && IsExternallyEnded(latest.State, latest.EndedByUserId, latest.EndedAtUtc))
                {
                    return ImportCoordinationOutcome<bool>.Succeeded(true);
                }

                if (latest?.State == ImportReviewState.Processing)
                {
                    return ImportCoordinationOutcome<bool>.Failed(ImportCoordinationError.ImportNotEndable);
                }

                return ImportCoordinationOutcome<bool>.Failed(ImportCoordinationError.ImportChanged);
            }

            dbContext.ChangeTracker.Clear();
            var reviewToEnd = await OwnedReviews(ownerUserId)
                .SingleOrDefaultAsync(
                    candidate => candidate.Id == reviewId && candidate.AccountId == accountId,
                    cancellationToken);
            if (reviewToEnd is null || !reviewToEnd.TryEndElsewhere(ownerUserId, now))
            {
                await transaction.RollbackAsync(cancellationToken);
                return ImportCoordinationOutcome<bool>.Failed(ImportCoordinationError.ImportChanged);
            }

            await dbContext.ImportReviewRows
                .Where(row => row.ReviewId == reviewId)
                .ExecuteDeleteAsync(cancellationToken);
            if (!await importLease.ReleaseAsync(accountId, reviewId, cancellationToken))
            {
                await transaction.RollbackAsync(cancellationToken);
                return ImportCoordinationOutcome<bool>.Failed(ImportCoordinationError.ImportChanged);
            }

            auditWriter.Add(account, ownerUserId, "ReviewEndedElsewhere", now);
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return ImportCoordinationOutcome<bool>.Succeeded(true);
        });

        if (outcome.IsSuccess)
        {
            measurement.MarkSucceeded();
        }
        else
        {
            measurement.MarkFailed(outcome.Error!.Value);
        }

        return outcome;
    }

    private async Task<bool> CancelReadyAsync(
        string ownerUserId,
        Guid accountId,
        Guid reviewId,
        string accountDescription,
        CancellationToken cancellationToken,
        string eventCode = "ReviewCancelled")
    {
        var strategy = dbContext.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            dbContext.ChangeTracker.Clear();
            await using var transaction = await dbContext.Database.BeginTransactionAsync(
                IsolationLevel.ReadCommitted,
                cancellationToken);
            var transitioned = await OwnedReviews(ownerUserId)
                .Where(review => review.Id == reviewId
                    && review.AccountId == accountId
                    && review.State == ImportReviewState.Ready)
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(review => review.State, ImportReviewState.Cancelled),
                    cancellationToken);
            if (transitioned == 0)
            {
                var currentState = await OwnedReviews(ownerUserId)
                    .AsNoTracking()
                    .Where(review => review.Id == reviewId && review.AccountId == accountId)
                    .Select(review => new { review.State, review.EndedAtUtc })
                    .SingleOrDefaultAsync(cancellationToken);
                await transaction.RollbackAsync(cancellationToken);
                if (currentState?.State == ImportReviewState.Processing)
                {
                    throw Problem(
                        StatusCodes.Status409Conflict,
                        "The import is already being processed.",
                        "Once confirmation has been accepted, an import cannot be ended.",
                        "ImportNotEndable");
                }

                if (currentState?.State == ImportReviewState.Cancelled
                    && currentState.EndedAtUtc is not null)
                {
                    throw Problem(
                        StatusCodes.Status409Conflict,
                        "The import was ended elsewhere.",
                        "Return to the account's transactions before continuing.",
                        "ImportEndedElsewhere");
                }

                if (currentState is null || currentState.State != ImportReviewState.Ready)
                {
                    return false;
                }

                return false;
            }

            await dbContext.ImportReviewRows
                .Where(row => row.ReviewId == reviewId)
                .ExecuteDeleteAsync(cancellationToken);
            await importLease.ReleaseAsync(accountId, reviewId, cancellationToken);

            auditWriter.Add(accountDescription, ownerUserId, eventCode, timeProvider.GetUtcNow());
            await dbContext.ImportReviews
                .Where(candidate => candidate.Id == reviewId)
                .ExecuteDeleteAsync(cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return true;
        });
    }

    internal async Task<bool> FailProcessingAttemptAsync(
        string ownerUserId,
        Guid reviewId,
        Guid attemptId,
        CancellationToken cancellationToken)
    {
        var strategy = dbContext.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            dbContext.ChangeTracker.Clear();
            await using var transaction = await dbContext.Database.BeginTransactionAsync(
                IsolationLevel.ReadCommitted,
                cancellationToken);
            var review = await OwnedReviews(ownerUserId)
                .Where(candidate => candidate.Id == reviewId)
                .Select(candidate => new
                {
                    candidate.AccountId,
                    candidate.ActingUserId,
                    AccountDescription = dbContext.Accounts
                        .Where(account => account.Id == candidate.AccountId)
                        .Select(account => account.Description)
                        .FirstOrDefault(),
                })
                .SingleOrDefaultAsync(cancellationToken);
            if (review is null)
            {
                await transaction.RollbackAsync(cancellationToken);
                return false;
            }

            var locked = await dbContext.ImportReviews
                .Where(candidate =>
                    candidate.Id == reviewId
                    && candidate.AccountId == review.AccountId
                    && candidate.State == ImportReviewState.Processing
                    && candidate.ConfirmationAttemptId == attemptId
                    && dbContext.Accounts.Any(account =>
                        account.Id == candidate.AccountId
                        && account.OwnerUserId == ownerUserId
                        && account.ActiveImportId == candidate.Id))
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(candidate => candidate.ConfirmationAttemptId, attemptId),
                    cancellationToken);
            if (locked != 1)
            {
                await transaction.RollbackAsync(cancellationToken);
                return false;
            }

            await dbContext.ImportReviewRows
                .Where(row => row.ReviewId == reviewId)
                .ExecuteDeleteAsync(cancellationToken);
            if (!await importLease.ReleaseAsync(review.AccountId, reviewId, cancellationToken))
            {
                await transaction.RollbackAsync(cancellationToken);
                return false;
            }

            auditWriter.Add(
                review.AccountDescription!,
                review.ActingUserId,
                "ConfirmationFailed",
                timeProvider.GetUtcNow());
            await dbContext.ImportReviews
                .Where(candidate => candidate.Id == reviewId
                    && candidate.State == ImportReviewState.Processing
                    && candidate.ConfirmationAttemptId == attemptId)
                .ExecuteDeleteAsync(cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return true;
        });
    }

    internal async Task<bool> ExpireReadyReviewAsync(
        string ownerUserId,
        Guid reviewId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var strategy = dbContext.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            dbContext.ChangeTracker.Clear();
            await using var transaction = await dbContext.Database.BeginTransactionAsync(
                IsolationLevel.ReadCommitted,
                cancellationToken);
            var review = await OwnedReviews(ownerUserId)
                .AsNoTracking()
                .Where(candidate => candidate.Id == reviewId)
                .Select(candidate => new
                {
                    candidate.AccountId,
                    candidate.ActingUserId,
                    AccountDescription = dbContext.Accounts
                        .Where(account => account.Id == candidate.AccountId)
                        .Select(account => account.Description)
                        .FirstOrDefault(),
                })
                .SingleOrDefaultAsync(cancellationToken);
            if (review is null)
            {
                await transaction.RollbackAsync(cancellationToken);
                return false;
            }

            var expired = await dbContext.ImportReviews
                .Where(candidate =>
                    candidate.Id == reviewId
                    && candidate.AccountId == review.AccountId
                    && candidate.State == ImportReviewState.Ready
                    && candidate.ExpiresAtUtc <= now
                    && dbContext.Accounts.Any(account =>
                        account.Id == candidate.AccountId
                        && account.OwnerUserId == ownerUserId
                        && account.ActiveImportId == candidate.Id))
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(candidate => candidate.State, ImportReviewState.Expired),
                    cancellationToken);
            if (expired != 1)
            {
                await transaction.RollbackAsync(cancellationToken);
                return false;
            }

            await dbContext.ImportReviewRows
                .Where(row => row.ReviewId == reviewId)
                .ExecuteDeleteAsync(cancellationToken);
            if (!await importLease.ReleaseAsync(review.AccountId, reviewId, cancellationToken))
            {
                await transaction.RollbackAsync(cancellationToken);
                return false;
            }

            auditWriter.Add(
                review.AccountDescription!,
                review.ActingUserId,
                "ReviewExpired",
                now);
            await dbContext.ImportReviews
                .Where(candidate => candidate.Id == reviewId
                    && candidate.State == ImportReviewState.Expired)
                .ExecuteDeleteAsync(cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return true;
        });
    }

    private async Task ExpireStaleReviewAsync(
        Guid accountId,
        Guid activeReviewId,
        string accountDescription,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var strategy = dbContext.Database.CreateExecutionStrategy();
        var activeReviewIsUnexpired = await strategy.ExecuteAsync(async () =>
        {
            dbContext.ChangeTracker.Clear();
            await using var transaction = await dbContext.Database.BeginTransactionAsync(
                IsolationLevel.ReadCommitted,
                cancellationToken);
            var review = await dbContext.ImportReviews
                .AsNoTracking()
                .Where(candidate =>
                    candidate.Id == activeReviewId
                    && candidate.AccountId == accountId)
                .Select(candidate => new
                {
                    candidate.State,
                    candidate.ExpiresAtUtc,
                    candidate.ActingUserId,
                })
                .SingleOrDefaultAsync(cancellationToken);

            if (review is null)
            {
                await transaction.RollbackAsync(cancellationToken);
                return true;
            }

            if (review.State != ImportReviewState.Ready
                || ImportStateService.IsActive(review.State, review.ExpiresAtUtc, now))
            {
                await transaction.RollbackAsync(cancellationToken);
                return true;
            }

            var transitioned = await dbContext.ImportReviews
                .Where(candidate =>
                    candidate.Id == activeReviewId
                    && candidate.State == ImportReviewState.Ready
                    && candidate.ExpiresAtUtc <= now
                    && dbContext.Accounts.Any(account =>
                        account.Id == accountId
                        && account.ActiveImportId == activeReviewId))
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(
                        candidate => candidate.State,
                        ImportReviewState.Expired),
                    cancellationToken);
            if (transitioned == 0)
            {
                await transaction.RollbackAsync(cancellationToken);
                return true;
            }

            await dbContext.ImportReviewRows
                .Where(row => row.ReviewId == activeReviewId)
                .ExecuteDeleteAsync(cancellationToken);
            if (!await importLease.ReleaseAsync(accountId, activeReviewId, cancellationToken))
            {
                await transaction.RollbackAsync(cancellationToken);
                return true;
            }

            auditWriter.Add(
                accountDescription,
                review.ActingUserId,
                "ReviewExpired",
                now);
            await dbContext.ImportReviews
                .Where(candidate => candidate.Id == activeReviewId)
                .ExecuteDeleteAsync(cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return false;
        });

        if (activeReviewIsUnexpired)
        {
            throw Problem(
                StatusCodes.Status409Conflict,
                "An import is already active for this account.",
                "ConcurrentImport");
        }
    }

    // One form only: a saved configuration's ID alone, or a name with values, which may say which
    // configuration they were changed from, and at which version.
    private static RequestedConfiguration ReadSelection(CsvFileConfigurationSelection selection)
    {
        Guid? configurationId = null;
        if (selection.ConfigurationId is not null)
        {
            configurationId = Guid.TryParse(selection.ConfigurationId, out var parsed) && parsed != Guid.Empty
                ? parsed
                : throw InvalidSelection();
        }

        var hasName = selection.ConfigurationName is not null;
        var hasMapping = selection.MappingJson is not null;
        var hasVersion = selection.ConfigurationVersion is not null;
        // Without an ID, a missing name or mapping goes on to validation, which reports that field
        // and the incomplete selection together.
        var matchesAForm = configurationId is null
            ? (hasName || hasMapping) && !hasVersion
            : hasName == hasMapping && (hasName || !hasVersion);
        return matchesAForm
            ? new RequestedConfiguration(configurationId, hasName || hasMapping)
            : throw InvalidSelection();
    }

    // A saved configuration's values come only from storage, never from the request.
    private async Task<ResolvedConfiguration> LoadSavedConfigurationAsync(
        string ownerUserId,
        Guid configurationId,
        CancellationToken cancellationToken)
    {
        var stored = await configurationService.FindVisibleAsync(ownerUserId, configurationId, cancellationToken)
            ?? throw RejectSave(CsvFileConfigurationSaveStatus.Unavailable);
        var mapping = ImportMappingSerializer.Deserialize(stored.SchemaVersion, stored.MappingJson)
            ?? throw RejectSelection(
                "CsvFileConfigurationUnreadable",
                "This CSV file configuration cannot be read.");
        return new ResolvedConfiguration(mapping, stored.Id, null);
    }

    // Checks everything about a change before anything is written. The save repeats the checks
    // that another request could invalidate.
    private async Task<ResolvedConfiguration> ValidateChangeAsync(
        string ownerUserId,
        string currencyCode,
        Guid? changedFromId,
        CsvFileConfigurationSelection selection,
        CancellationToken cancellationToken)
    {
        // Set only for a user configuration: changes to a system configuration make a new one.
        Guid? updatedId = null;
        var version = 0;
        if (changedFromId is { } sourceId)
        {
            var source = await configurationService.FindVisibleAsync(ownerUserId, sourceId, cancellationToken)
                ?? throw RejectSave(CsvFileConfigurationSaveStatus.Unavailable);
            if (!source.IsSystem)
            {
                if (!int.TryParse(
                        selection.ConfigurationVersion,
                        NumberStyles.None,
                        CultureInfo.InvariantCulture,
                        out version)
                    || version <= 0)
                {
                    throw new RejectedConfigurationException("InvalidMapping", InvalidSelection());
                }

                if (version != source.Version)
                {
                    throw RejectSave(CsvFileConfigurationSaveStatus.Changed);
                }

                updatedId = sourceId;
            }
        }

        var name = selection.ConfigurationName?.Trim() ?? string.Empty;
        var nameError = CsvFileConfigurationName.Validate(name);
        var nameTaken = nameError is null
            && await configurationService.NameExistsAsync(ownerUserId, name, updatedId, cancellationToken);
        var parsed = ImportMappingValidator.Parse(selection.MappingJson, currencyCode);
        if (nameTaken && parsed.Mapping is not null)
        {
            throw RejectSave(CsvFileConfigurationSaveStatus.NameTaken);
        }

        if (nameTaken)
        {
            nameError = CsvFileConfigurationName.DuplicateMessage;
        }

        if (nameError is null && parsed.Mapping is not null)
        {
            return new ResolvedConfiguration(
                parsed.Mapping,
                null,
                new CsvFileConfigurationChange(updatedId, version, name, parsed.Mapping));
        }

        var errors = new Dictionary<string, string[]>(parsed.Errors);
        if (nameError is not null)
        {
            errors["configurationName"] = [nameError];
        }

        // Without a configuration to change, a name or values alone selects nothing.
        if (changedFromId is null
            && (selection.ConfigurationName is null || selection.MappingJson is null))
        {
            errors["configurationId"] = [IncompleteSelectionMessage];
        }

        throw new RejectedConfigurationException(
            "InvalidMapping",
            new ApiProblemException(
                StatusCodes.Status400BadRequest,
                "The CSV file configuration is invalid.",
                "Correct the highlighted fields and try again.",
                errors));
    }

    private static RejectedConfigurationException RejectSave(CsvFileConfigurationSaveStatus status) =>
        status switch
        {
            CsvFileConfigurationSaveStatus.NameTaken => RejectSelection(
                CsvFileConfigurationService.NameTakenCode,
                CsvFileConfigurationName.DuplicateMessage,
                "configurationName"),
            CsvFileConfigurationSaveStatus.Unavailable => RejectSelection(
                CsvFileConfigurationService.UnavailableCode,
                "This CSV file configuration no longer exists."),
            CsvFileConfigurationSaveStatus.Changed => RejectSelection(
                CsvFileConfigurationService.ChangedCode,
                "This CSV file configuration has changed since it was selected."),
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, "The save was not rejected."),
        };

    // The metric outcome of a rejection, or null for one that is not a configuration operation.
    private static string? SaveOutcome(string eventCode) =>
        eventCode switch
        {
            CsvFileConfigurationService.NameTakenCode => "name_taken",
            CsvFileConfigurationService.UnavailableCode => "not_found",
            CsvFileConfigurationService.ChangedCode => "changed",
            _ => null,
        };

    private static string SaveOutcome(CreationAttempt attempt) =>
        attempt.Save?.Status switch
        {
            // A retry can be refused because of the save its first attempt committed, whose review
            // it then finds.
            _ when attempt is { Response: not null, Save.IsRejected: true } => "success",
            CsvFileConfigurationSaveStatus.NameTaken => "name_taken",
            CsvFileConfigurationSaveStatus.Unavailable => "not_found",
            CsvFileConfigurationSaveStatus.Changed => "changed",
            // A write that preceded a refused lease did not survive.
            _ when attempt.Response is null => "rolled_back",
            CsvFileConfigurationSaveStatus.Unchanged => "unchanged",
            _ => "success",
        };

    private static void RecordSave(bool isUpdate, string outcome, long startedAtTimestamp)
    {
        if (isUpdate)
        {
            ImportMetrics.RecordConfigurationUpdate(outcome, startedAtTimestamp);
        }
        else
        {
            ImportMetrics.RecordConfigurationCreate(outcome, startedAtTimestamp);
        }
    }

    private async Task<ImportReviewResponse?> FindCreatedReviewAsync(
        string ownerUserId,
        Guid reviewId,
        string currencyCode,
        CancellationToken cancellationToken)
    {
        var existing = await OwnedReviews(ownerUserId)
            .AsNoTracking()
            .Include(candidate => candidate.Rows)
            .SingleOrDefaultAsync(candidate => candidate.Id == reviewId, cancellationToken);
        return existing is null ? null : ToResponse(existing, currencyCode);
    }

    private static RejectedConfigurationException RejectSelection(
        string code,
        string message,
        string field = "configurationId") =>
        new(
            code,
            new ApiProblemException(
                StatusCodes.Status409Conflict,
                "The import could not be started.",
                message,
                new Dictionary<string, string[]> { ["code"] = [code], [field] = [message] }));

    private static ApiProblemException InvalidSelection() =>
        new(
            StatusCodes.Status400BadRequest,
            "The import request is invalid.",
            IncompleteSelectionMessage,
            new Dictionary<string, string[]> { ["configurationId"] = [IncompleteSelectionMessage] });

    private async Task<IReadOnlyList<ImportReviewRow>> CreateReviewRows(
        Guid reviewId,
        IReadOnlyList<ParsedImportRow> parsedRows,
        Guid accountId,
        bool hasBalanceColumn,
        CancellationToken cancellationToken)
    {
        var excludedRows = ImportExclusions.Determine(
            parsedRows.Select(row => new ImportExclusionRow(
                new ImportOrderRow(
                    row.SourceRowNumber,
                    row.TransactionDate,
                    row.Amount,
                    row.Direction,
                    row.Balance),
                row.Description)).ToArray(),
            hasBalanceColumn).ExcludedRowNumbers;
        var firstDate = parsedRows.Min(row => row.TransactionDate);
        var lastDate = parsedRows.Max(row => row.TransactionDate);
        var existingTransactions = await dbContext.Transactions
            .AsNoTracking()
            .Where(transaction =>
                transaction.AccountId == accountId
                && transaction.TransactionDate >= firstDate
                && transaction.TransactionDate <= lastDate)
            .Select(transaction => new TransactionFingerprint(
                transaction.TransactionDate,
                transaction.Description,
                transaction.Amount,
                transaction.Direction))
            .ToListAsync(cancellationToken);
        var duplicateRows = DuplicateDetector.FindDuplicateRows(
            existingTransactions,
            parsedRows
                .Where(row => !excludedRows.Contains(row.SourceRowNumber))
                .Select(row => new ImportFingerprintRow(
                    row.SourceRowNumber,
                    new TransactionFingerprint(
                        row.TransactionDate,
                        row.Description,
                        row.Amount,
                        row.Direction))));

        return parsedRows
            .Select(row => new ImportReviewRow(
                reviewId,
                row.SourceRowNumber,
                row.TransactionDate,
                row.Description,
                row.Amount,
                row.Direction,
                duplicateRows.Contains(row.SourceRowNumber),
                row.Balance,
                excludedRows.Contains(row.SourceRowNumber)))
            .ToArray();
    }

    private IQueryable<Account> OwnedAccounts(string ownerUserId) =>
        dbContext.Accounts.Where(account => account.OwnerUserId == ownerUserId);

    private async Task<AccountImportInfo> FindAccountAsync(
        string ownerUserId,
        Guid accountId,
        CancellationToken cancellationToken) =>
        await OwnedAccounts(ownerUserId)
            .AsNoTracking()
            .Where(candidate => candidate.Id == accountId)
            .Select(candidate => new AccountImportInfo(
                candidate.Id,
                candidate.CurrencyCode,
                candidate.ActiveImportId,
                candidate.Description))
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw AccountNotFound();

    private async Task RejectFileSizeAsync(
        string accountDescription,
        string ownerUserId,
        CancellationToken cancellationToken)
    {
        await auditWriter.WriteAsync(
            accountDescription,
            ownerUserId,
            "FileSizeLimitExceeded",
            cancellationToken);
        throw FileSizeLimitExceeded();
    }

    public static ApiProblemException FileSizeLimitExceeded()
    {
        const string tooLarge = "The file exceeds the configured size limit.";
        return new ApiProblemException(
            StatusCodes.Status413PayloadTooLarge,
            "The import could not be started.",
            tooLarge,
            new Dictionary<string, string[]> { ["code"] = ["FileSizeLimitExceeded"], ["file"] = [tooLarge] });
    }

    private IQueryable<ImportReview> OwnedReviews(string ownerUserId) =>
        dbContext.ImportReviews.Where(review =>
            dbContext.Accounts.Any(account =>
                account.Id == review.AccountId
                && account.OwnerUserId == ownerUserId));

    private async Task<ImportLimits> GetLimitsAsync(CancellationToken cancellationToken) =>
        await dbContext.ImportLimitSettings
            .AsNoTracking()
            .Select(settings => new ImportLimits(
                settings.MaxFileSizeBytes,
                settings.MaxRowsPerImport,
                settings.MaxImportAttemptsPerUserPerMinute))
            .SingleOrDefaultAsync(cancellationToken) ?? ImportLimits.Default;

    private static ImportReviewResponse ToResponse(ImportReview review, string currencyCode) =>
        new(
            review.Id,
            review.AccountId,
            currencyCode,
            review.Rows.Count,
            review.Rows.Count(row => !row.IsExcluded),
            review.DuplicateConfirmationRequired,
            review.ExpiresAtUtc,
            // Every review created now holds the configuration it used or saved.
            review.CsvFileConfigurationId!.Value,
            review.Rows.OrderBy(row => row.SourceRowNumber).Select(row => new ImportReviewRowResponse(
                row.SourceRowNumber,
                row.TransactionDate,
                row.Description,
                row.Amount.ToString("0.############################", CultureInfo.InvariantCulture),
                row.Direction.ToString(),
                row.IsPossibleDuplicate,
                row.IsExcluded,
                row.Balance?.ToString("0.############################", CultureInfo.InvariantCulture))).ToArray());

    private static ApiProblemException ToProblem(ImportValidationException exception)
    {
        var errors = new Dictionary<string, string[]>();
        if (exception.RowNumber is not null)
        {
            errors.Add("rowNumber", [exception.RowNumber.Value.ToString()]);
        }

        if (exception.Field is not null)
        {
            errors.Add("field", [exception.Field]);
        }

        foreach (var (field, messages) in exception.FieldErrors)
        {
            errors[field] = messages;
        }

        // The whole file is at fault, so there is no row or column to name.
        if (exception.Code is "EmptyFile" or "MalformedCsv" or "InvalidHeader" or "FileSizeLimitExceeded")
        {
            errors["file"] = [exception.Message];
        }

        var statusCode = exception.Code is "FileSizeLimitExceeded" or "RowLimitExceeded"
            ? StatusCodes.Status413PayloadTooLarge
            : StatusCodes.Status400BadRequest;
        return new ApiProblemException(
            statusCode,
            "The import file could not be reviewed.",
            exception.Message,
            errors.Count == 0 ? null : errors);
    }

    private static ApiProblemException Problem(int statusCode, string detail, string code) =>
        new(
            statusCode,
            "The import could not be started.",
            detail,
            new Dictionary<string, string[]> { ["code"] = [code] });

    private static ApiProblemException Problem(int statusCode, string title, string detail, string code) =>
        new(
            statusCode,
            title,
            detail,
            new Dictionary<string, string[]> { ["code"] = [code] });

    private static bool IsExternallyEnded(
        ImportReviewState state,
        string? endedByUserId,
        DateTimeOffset? endedAtUtc) =>
        state == ImportReviewState.Cancelled
        && !string.IsNullOrWhiteSpace(endedByUserId)
        && endedAtUtc is not null;

    private static ApiProblemException AccountNotFound() =>
        new(
            StatusCodes.Status404NotFound,
            "Account not found.",
            "The account does not exist or is not available to this user.");

    private static ApiProblemException ReviewNotFound() =>
        new(
            StatusCodes.Status404NotFound,
            "Import review not found.",
            "The import review does not exist or is not available to this user.");

    private sealed record AccountImportInfo(
        Guid Id,
        string CurrencyCode,
        Guid? ActiveImportId,
        string Description);

    private sealed record RequestedConfiguration(Guid? ConfigurationId, bool IsChange);

    /// <summary>The values to review with: a saved configuration's, or a change still to be saved.</summary>
    private sealed record ResolvedConfiguration(
        ImportMapping Mapping,
        Guid? SavedConfigurationId,
        CsvFileConfigurationChange? Change);

    /// <summary><see cref="Response"/> is null when the save or the account lease was refused.</summary>
    private sealed record CreationAttempt(
        ImportReviewResponse? Response,
        CsvFileConfigurationSaveResult? Save);

    // A rejected selection is audited like any other rejected review before it is reported.
    private sealed class RejectedConfigurationException(string eventCode, ApiProblemException problem)
        : Exception(problem.Title)
    {
        public string EventCode { get; } = eventCode;

        public ApiProblemException Problem { get; } = problem;
    }
}

public sealed record ImportReviewResponse(
    Guid Id,
    Guid AccountId,
    string CurrencyCode,
    int RowCount,
    int ImportRowCount,
    bool DuplicateConfirmationRequired,
    DateTimeOffset ExpiresAtUtc,
    Guid ConfigurationId,
    IReadOnlyList<ImportReviewRowResponse> Rows);

public sealed record ImportReviewRowResponse(
    int SourceRowNumber,
    DateOnly TransactionDate,
    string Description,
    string Amount,
    string Direction,
    bool IsPossibleDuplicate,
    bool IsExcluded,
    string? Balance = null);
