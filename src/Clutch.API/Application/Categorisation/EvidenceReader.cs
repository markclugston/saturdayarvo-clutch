using System.Collections.Concurrent;
using Clutch.API.Domain.Categorisation;
using Clutch.API.Domain.Transactions;
using Clutch.API.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Clutch.API.Application.Categorisation;

/// <summary>The user's learning signals for the keys of one batch, by direction and key.</summary>
public sealed class Evidence
{
    private readonly ILookup<(TransactionDirection, string), LearningSignal> _byDescription;
    private readonly ILookup<TransactionDirection, (string MerchantKey, LearningSignal Signal)> _byMerchant;
    private readonly IReadOnlySet<string> _knownMerchants;
    private readonly MerchantSpellings _spellings;
    // Training and relearn ask for the same merchant once per row, so each is gathered once.
    private readonly ConcurrentDictionary<(TransactionDirection, string), IReadOnlyList<MerchantEvidence>> _merchants = new();

    /// <summary>
    /// Evidence over signals already in memory, as training reads them. Merchant families are
    /// those of the signals' own merchant keys.
    /// </summary>
    public static Evidence FromSignals(
        IReadOnlyCollection<(TransactionDirection Direction, string? MerchantKey, LearningSignal Signal)> signals,
        IReadOnlySet<string>? known = null) =>
        new(
            signals.ToLookup(item => (item.Direction, item.Signal.DescriptionKey), item => item.Signal),
            signals
                .Where(item => item.MerchantKey is not null)
                .ToLookup(item => item.Direction, item => (item.MerchantKey!, item.Signal)),
            known ?? signals.Select(item => item.MerchantKey).OfType<string>().ToHashSet(StringComparer.Ordinal));

    public Evidence(
        ILookup<(TransactionDirection, string), LearningSignal> byDescription,
        ILookup<TransactionDirection, (string MerchantKey, LearningSignal Signal)> byMerchant,
        IReadOnlySet<string> knownMerchants)
    {
        _byDescription = byDescription;
        _byMerchant = byMerchant;
        _knownMerchants = knownMerchants;
        _spellings = new MerchantSpellings(knownMerchants);
    }

    public PipelineDecision Decide(
        TransactionDirection direction,
        string descriptionKey,
        string? merchantKey,
        DateOnly evaluationDate) =>
        CategorisationPipeline.Decide(
            merchantKey,
            [.. _byDescription[(direction, descriptionKey)]],
            merchantKey is null ? [] : Merchants(direction, merchantKey),
            evaluationDate);

    /// <summary>
    /// The match of step 3 (FR-008, FR-010): the description key's signals and the nearest family
    /// set that has signals, in the transaction's direction. <paramref name="exclude"/> is a training
    /// example's own transaction, left out so it never informs its own prediction (FR-012).
    /// </summary>
    public IReadOnlyList<LearningSignal> Match(
        TransactionDirection direction,
        string descriptionKey,
        string? merchantKey,
        Guid? exclude = null)
    {
        var match = new Dictionary<Guid, LearningSignal>();
        foreach (var signal in _byDescription[(direction, descriptionKey)])
        {
            match[signal.TransactionId] = signal;
        }

        if (merchantKey is not null)
        {
            foreach (var (_, signals, _) in Merchants(direction, merchantKey))
            {
                if (signals.Count == 0)
                {
                    continue;
                }

                foreach (var signal in signals)
                {
                    match[signal.TransactionId] = signal;
                }

                break;
            }
        }

        if (exclude is { } own)
        {
            match.Remove(own);
        }

        return [.. match.Values];
    }

    private IReadOnlyList<MerchantEvidence> Merchants(TransactionDirection direction, string merchantKey) =>
        _merchants.GetOrAdd((direction, merchantKey), key => [.. Gather(key.Item1, key.Item2)]);

    // The key's own signals first, then each family it belongs to (074 FR-024), each name under every
    // spelling of it (078 FR-003).
    private IEnumerable<MerchantEvidence> Gather(TransactionDirection direction, string merchantKey)
    {
        var signals = _byMerchant[direction];
        var spelled = _spellings.Of(merchantKey);
        var own = signals.Where(item => spelled.Contains(item.MerchantKey, StringComparer.Ordinal)).ToList();
        yield return new(
            merchantKey,
            [.. own.Select(item => item.Signal)],
            own.Any(item => item.MerchantKey == merchantKey)
                ? CategorisationSettings.MerchantNameConfidence
                : CategorisationSettings.MerchantVariantConfidence);
        foreach (var name in MerchantFamily.Names(merchantKey, _knownMerchants))
        {
            var names = _spellings.Of(name);
            yield return new(
                name,
                [.. signals.Where(item => names.Any(spelling => MerchantFamily.Includes(spelling, item.MerchantKey)))
                    .Select(item => item.Signal)],
                CategorisationSettings.MerchantVariantConfidence);
        }
    }
}

/// <summary>
/// Reads evidence from current transaction state (FR-042): only the owner's own manual
/// categorisations teach (FR-005, FR-040).
/// </summary>
public static class EvidenceReader
{
    public static async Task<Evidence> ReadAsync(
        AppDbContext dbContext,
        string ownerUserId,
        IReadOnlyCollection<string> descriptionKeys,
        IReadOnlyCollection<string> merchantKeys,
        IReadOnlyCollection<string> decidedMerchantKeys,
        IReadOnlySet<string> knownMerchantKeys,
        CancellationToken cancellationToken)
    {
        var owned =
            from transaction in dbContext.Transactions.AsNoTracking()
            join account in dbContext.Accounts on transaction.AccountId equals account.Id
            where account.OwnerUserId == ownerUserId
            select transaction;
        var signals = owned.Where(row => row.AllocationSource == AllocationSource.Manual
            && row.CategoryNodeId != null
            && row.DescriptionKey != null);
        var descriptions = await Project(signals.Where(row => descriptionKeys.Contains(row.DescriptionKey!)))
            .ToListAsync(cancellationToken);
        List<Row> merchants = [];
        if (merchantKeys.Count > 0)
        {
            var spellings = new MerchantSpellings(knownMerchantKeys);
            var names = merchantKeys.SelectMany(key => MerchantFamily.Names(key, knownMerchantKeys))
                .SelectMany(spellings.Of)
                .Distinct(StringComparer.Ordinal)
                .ToList();
            var related = decidedMerchantKeys.Where(key => names.Any(name => MerchantFamily.Includes(name, key))).ToList();
            merchants = await Project(signals.Where(row => related.Contains(row.MerchantKey!)))
                .ToListAsync(cancellationToken);
        }

        return new Evidence(
            descriptions.ToLookup(row => (row.Direction, row.DescriptionKey), Signal),
            merchants.ToLookup(row => row.Direction, row => (row.MerchantKey!, Signal(row))),
            knownMerchantKeys);
    }

    /// <summary>Every merchant key the owner's transactions show, in any state.</summary>
    public static async Task<HashSet<string>> MerchantKeysAsync(
        AppDbContext dbContext,
        string ownerUserId,
        CancellationToken cancellationToken)
    {
        var keys = await (
                from transaction in dbContext.Transactions.AsNoTracking()
                join account in dbContext.Accounts on transaction.AccountId equals account.Id
                where account.OwnerUserId == ownerUserId && transaction.MerchantKey != null
                select transaction.MerchantKey!)
            .Distinct()
            .ToListAsync(cancellationToken);
        return keys.ToHashSet(StringComparer.Ordinal);
    }

    /// <summary>The owner's merchant keys that have at least one learning signal.</summary>
    public static Task<List<string>> DecidedMerchantKeysAsync(
        AppDbContext dbContext,
        string ownerUserId,
        CancellationToken cancellationToken) =>
        (from transaction in dbContext.Transactions.AsNoTracking()
         join account in dbContext.Accounts on transaction.AccountId equals account.Id
         where account.OwnerUserId == ownerUserId
             && transaction.AllocationSource == AllocationSource.Manual
             && transaction.CategoryNodeId != null
             && transaction.DescriptionKey != null
             && transaction.MerchantKey != null
         select transaction.MerchantKey!)
            .Distinct()
            .ToListAsync(cancellationToken);

    // Every merchant key of the user that a change to one of these keys can affect (FR-043).
    public static async Task<List<string>> AffectedMerchantKeysAsync(
        AppDbContext dbContext,
        string ownerUserId,
        IReadOnlyCollection<string> changed,
        CancellationToken cancellationToken)
    {
        if (changed.Count == 0)
        {
            return [];
        }

        var known = await MerchantKeysAsync(dbContext, ownerUserId, cancellationToken);
        var spellings = new MerchantSpellings(known);
        // Every name linked by a cut, ambiguous or not, and the families of each (078 FR-006).
        var families = changed.SelectMany(spellings.Related)
            .SelectMany(key => spellings.Related(MerchantFamily.Names(key, known)[^1]))
            .Distinct(StringComparer.Ordinal)
            .ToList();
        return [.. changed.Union(
            known.Where(key => families.Any(name => MerchantFamily.Includes(name, key))),
            StringComparer.Ordinal)];
    }

    private static IQueryable<Row> Project(IQueryable<Transaction> query) =>
        query.Select(row => new Row(
            row.Direction,
            row.DescriptionKey!,
            row.MerchantKey,
            row.CategoryNodeId!.Value,
            row.AllocationDecidedAtUtc,
            row.TransactionDate,
            row.Id,
            row.Amount));

    private static LearningSignal Signal(Row row) =>
        new(
            row.TransactionId,
            row.CategoryId,
            row.DecidedAtUtc ?? DateTimeOffset.MinValue,
            row.TransactionDate,
            row.DescriptionKey,
            row.Amount);

    private sealed record Row(
        TransactionDirection Direction,
        string DescriptionKey,
        string? MerchantKey,
        Guid CategoryId,
        DateTimeOffset? DecidedAtUtc,
        DateOnly TransactionDate,
        Guid TransactionId,
        decimal Amount);
}
