using System.Security.Claims;
using Clutch.API.Api.ProblemDetails;
using Clutch.API.Application.Imports;

namespace Clutch.API.Api.Endpoints;

public static class ImportEndpoints
{
    private const string NoFileMessage = "Choose a CSV file.";

    public static IEndpointRouteBuilder MapImportEndpoints(this IEndpointRouteBuilder endpoints)
    {
        // Any signed-in user may read the two limits a file is checked against before it is sent.
        // The attempt limit stays with the administrator endpoint.
        endpoints.MapGet(
            "/api/import-limits/upload",
            async (
                ImportLimitSettingsService settingsService,
                CancellationToken cancellationToken) =>
            {
                var limits = await settingsService.GetAsync(cancellationToken);
                return Results.Ok(new ImportUploadLimitsResponse(
                    limits.MaxFileSizeBytes,
                    limits.MaxRowsPerImport));
            })
            .WithTags("Imports")
            .RequireAuthorization();

        endpoints.MapGet(
            "/api/accounts/{accountId:guid}/csv-file-configurations",
            async (
                Guid accountId,
                ClaimsPrincipal principal,
                CsvFileConfigurationService configurationService,
                CancellationToken cancellationToken) =>
            {
                var ownerUserId = principal.FindFirstValue(ClaimTypes.NameIdentifier);
                if (ownerUserId is null)
                {
                    return Results.Problem(statusCode: StatusCodes.Status401Unauthorized);
                }

                var configurations = await configurationService.ListAsync(
                    ownerUserId,
                    accountId,
                    cancellationToken);
                return Results.Ok(configurations);
            })
            .WithTags("Imports")
            .RequireAuthorization();

        endpoints.MapDelete(
            "/api/csv-file-configurations/{configurationId:guid}",
            async (
                Guid configurationId,
                ClaimsPrincipal principal,
                CsvFileConfigurationService configurationService,
                CancellationToken cancellationToken) =>
            {
                var ownerUserId = principal.FindFirstValue(ClaimTypes.NameIdentifier);
                if (ownerUserId is null)
                {
                    return Results.Problem(statusCode: StatusCodes.Status401Unauthorized);
                }

                await configurationService.DeleteAsync(ownerUserId, configurationId, cancellationToken);
                return Results.NoContent();
            })
            .WithTags("Imports")
            .RequireAuthorization();

        endpoints.MapGet(
            "/api/accounts/{accountId:guid}/import-status",
            async (
                Guid accountId,
                string? reviewId,
                ClaimsPrincipal principal,
                HttpContext context,
                ImportStateService importStateService,
                CancellationToken cancellationToken) =>
            {
                context.Response.Headers.CacheControl = "no-store";
                var ownerUserId = principal.FindFirstValue(ClaimTypes.NameIdentifier);
                if (ownerUserId is null)
                {
                    return Results.Problem(statusCode: StatusCodes.Status401Unauthorized);
                }

                var outcome = await importStateService.GetStatusAsync(
                    ownerUserId,
                    accountId,
                    QueryValue.Identifier(reviewId, "reviewId"),
                    cancellationToken);
                if (!outcome.IsSuccess)
                {
                    throw CoordinationProblem(outcome.Error!.Value);
                }

                return Results.Ok(outcome.Value);
            })
            .WithTags("Imports")
            .RequireAuthorization();

        endpoints.MapDelete(
            "/api/accounts/{accountId:guid}/active-import-review",
            async (
                Guid accountId,
                string? reviewId,
                ClaimsPrincipal principal,
                ImportReviewService importReviewService,
                CancellationToken cancellationToken) =>
            {
                var ownerUserId = principal.FindFirstValue(ClaimTypes.NameIdentifier);
                if (ownerUserId is null)
                {
                    return Results.Problem(statusCode: StatusCodes.Status401Unauthorized);
                }

                if (!Guid.TryParse(reviewId, out var targetReviewId) || targetReviewId == Guid.Empty)
                {
                    throw ImportTargetRequired();
                }

                var outcome = await importReviewService.EndReviewElsewhereAsync(
                    ownerUserId,
                    accountId,
                    targetReviewId,
                    cancellationToken);
                if (!outcome.IsSuccess)
                {
                    throw CoordinationProblem(outcome.Error!.Value);
                }

                return Results.NoContent();
            })
            .WithTags("Imports")
            .RequireAuthorization();

        endpoints.MapPost(
            "/api/accounts/{accountId:guid}/import-reviews",
            async (
                Guid accountId,
                HttpRequest request,
                ClaimsPrincipal principal,
                ImportReviewService importReviewService,
                ILoggerFactory loggerFactory,
                CancellationToken cancellationToken) =>
            {
                var ownerUserId = principal.FindFirstValue(ClaimTypes.NameIdentifier);
                if (ownerUserId is null)
                {
                    return Results.Problem(statusCode: StatusCodes.Status401Unauthorized);
                }

                // Ownership, the attempt limit and the declared size are checked before any of the
                // body is received; a body without a declared size is cut off at the same limit.
                var admission = await importReviewService.AdmitAsync(
                    ownerUserId,
                    accountId,
                    request.ContentLength,
                    cancellationToken);

                if (!request.HasFormContentType)
                {
                    throw InvalidMultipartRequest(NoFileMessage);
                }

                request.Body = new LengthLimitedStream(request.Body, admission.MaximumUploadBytes);
                IFormCollection form;
                try
                {
                    form = await request.ReadFormAsync(cancellationToken);
                }
                catch (BadHttpRequestException exception)
                    when (exception.StatusCode == StatusCodes.Status413PayloadTooLarge)
                {
                    // The upload limit or the server's own body limit, met before the file can be measured.
                    throw ImportReviewService.FileSizeLimitExceeded();
                }
                catch (Exception exception) when (exception is InvalidDataException or IOException)
                {
                    // A malformed or cut off body. Logged, as an I/O failure can also be the server's.
                    loggerFactory.CreateLogger(typeof(ImportEndpoints)).LogWarning(
                        "An import upload could not be read because of {ExceptionType}.",
                        exception.GetType().Name);
                    throw InvalidMultipartRequest("The uploaded file could not be read.");
                }

                var file = form.Files.GetFile("file");
                if (file is null)
                {
                    throw InvalidMultipartRequest(NoFileMessage);
                }

                var selection = new CsvFileConfigurationSelection(
                    FormValue(form, "configurationId"),
                    FormValue(form, "configurationName"),
                    FormValue(form, "mapping"),
                    FormValue(form, "configurationVersion"));

                await using var stream = file.OpenReadStream();
                var response = await importReviewService.CreateAsync(
                    ownerUserId,
                    admission,
                    stream,
                    file.Length,
                    selection,
                    cancellationToken);
                return Results.Created($"/api/import-reviews/{response.Id}", response);
            })
            .WithTags("Imports")
            .RequireAuthorization();

        endpoints.MapDelete(
            "/api/import-reviews/{reviewId:guid}",
            async (
                Guid reviewId,
                ClaimsPrincipal principal,
                ImportReviewService importReviewService,
                CancellationToken cancellationToken) =>
            {
                var ownerUserId = principal.FindFirstValue(ClaimTypes.NameIdentifier);
                if (ownerUserId is null)
                {
                    return Results.Problem(statusCode: StatusCodes.Status401Unauthorized);
                }

                await importReviewService.CancelAsync(ownerUserId, reviewId, cancellationToken);
                return Results.NoContent();
            })
            .WithTags("Imports")
            .RequireAuthorization();

        endpoints.MapPost(
            "/api/import-reviews/{reviewId:guid}/confirm",
            async (
                Guid reviewId,
                HttpRequest request,
                ClaimsPrincipal principal,
                ConfirmImportService confirmImportService,
                CancellationToken cancellationToken) =>
            {
                var ownerUserId = principal.FindFirstValue(ClaimTypes.NameIdentifier);
                if (ownerUserId is null)
                {
                    return Results.Problem(statusCode: StatusCodes.Status401Unauthorized);
                }

                var body = await JsonBody.ReadAsync(request, cancellationToken);
                var confirmPossibleDuplicates = body.Boolean("confirmPossibleDuplicates") ?? false;
                body.ThrowIfWrongTypes();

                var response = await confirmImportService.ConfirmAsync(
                    ownerUserId,
                    reviewId,
                    confirmPossibleDuplicates,
                    cancellationToken);
                return Results.Ok(response);
            })
            .WithTags("Imports")
            .RequireAuthorization()
            .WithRequestBodyLimit(RequestBodyLimit.SmallJsonRequestBytes)
            .Accepts<ConfirmImportRequest>("application/json");

        return endpoints;
    }

    // The body's shape, for the API description; the endpoint reads it.
    private sealed record ConfirmImportRequest(bool ConfirmPossibleDuplicates);

    private sealed record ImportUploadLimitsResponse(int MaxFileSizeBytes, int MaxRowsPerImport);

    // Null when the field is absent, which differs from a field sent empty.
    private static string? FormValue(IFormCollection form, string name) =>
        form.TryGetValue(name, out var value) ? value.ToString() : null;

    private static ApiProblemException InvalidMultipartRequest(string fileError) =>
        new(
            StatusCodes.Status400BadRequest,
            "The import request is invalid.",
            "Provide a CSV file and its configuration.",
            new Dictionary<string, string[]> { ["file"] = [fileError] });

    private static ApiProblemException CoordinationProblem(ImportCoordinationError error) =>
        error switch
        {
            ImportCoordinationError.AccountNotFound or ImportCoordinationError.ReviewNotFound =>
                new ApiProblemException(
                    StatusCodes.Status404NotFound,
                    "Import status not found.",
                    "The account or watched import does not exist or is not available to this user."),
            ImportCoordinationError.ImportNotEndable =>
                new ApiProblemException(
                    StatusCodes.Status409Conflict,
                    "The import is already being processed.",
                    "Once confirmation has been accepted, an import cannot be ended.",
                    new Dictionary<string, string[]> { ["code"] = ["ImportNotEndable"] }),
            ImportCoordinationError.ImportChanged or ImportCoordinationError.ImportExpired =>
                new ApiProblemException(
                    StatusCodes.Status409Conflict,
                    "The import has changed.",
                    "Recheck the account import status before continuing.",
                    new Dictionary<string, string[]> { ["code"] = ["ImportChanged"] }),
            ImportCoordinationError.ImportEndedElsewhere =>
                new ApiProblemException(
                    StatusCodes.Status409Conflict,
                    "The import was ended elsewhere.",
                    "Return to the account's transactions before continuing.",
                    new Dictionary<string, string[]> { ["code"] = ["ImportEndedElsewhere"] }),
            ImportCoordinationError.ImportOutcomeUnknown =>
                new ApiProblemException(
                    StatusCodes.Status500InternalServerError,
                    "The import outcome could not be verified.",
                    "Recheck the account import status before continuing.",
                    new Dictionary<string, string[]> { ["code"] = ["ImportOutcomeUnknown"] }),
            ImportCoordinationError.EndingIdentityUnavailable =>
                new ApiProblemException(
                    StatusCodes.Status500InternalServerError,
                    "Import status is unavailable.",
                    "The ending user's identity could not be resolved.",
                    new Dictionary<string, string[]> { ["code"] = ["ImportStatusUnavailable"] }),
            _ =>
                new ApiProblemException(
                    StatusCodes.Status500InternalServerError,
                    "Import status is unavailable.",
                    "The current import status could not be established.",
                    new Dictionary<string, string[]> { ["code"] = ["ImportStatusUnavailable"] }),
        };

    private static ApiProblemException ImportTargetRequired()
    {
        const string provideTarget = "Provide the exact review ID returned by import status.";
        return new ApiProblemException(
            StatusCodes.Status400BadRequest,
            "An import review target is required.",
            provideTarget,
            new Dictionary<string, string[]>
            {
                ["code"] = ["ImportTargetRequired"],
                ["reviewId"] = [provideTarget],
            });
    }
}
