using Clutch.API.Domain.Transactions;

namespace Clutch.API.Domain.Categorisation;

public enum AmbiguousKey
{
    Description,
    Merchant,
}

/// <summary>
/// What stages 1 and 2 say about a transaction: a category, an ambiguous key that stops the
/// pipeline, or neither, which passes the transaction on to stage 3.
/// </summary>
public sealed record PipelineDecision(
    Guid? CategoryId,
    AutomaticStage? Stage,
    AmbiguousKey? Ambiguous,
    ConsensusResult? Evidence,
    AutomaticStage StageReached,
    string? Merchant = null)
{
    public bool PassesOn => CategoryId is null && Ambiguous is null;
}

/// <summary>The signals of one merchant name: the transaction's own key, or a family it belongs to.</summary>
public sealed record MerchantEvidence(string Name, IReadOnlyCollection<LearningSignal> Signals);

public static class CategorisationPipeline
{
    /// <param name="merchantKey">Null is no merchant.</param>
    /// <param name="descriptionSignals">Signals sharing the description key and direction.</param>
    /// <param name="merchantEvidence">In the transaction's direction, nearest first (FR-024).</param>
    public static PipelineDecision Decide(
        string? merchantKey,
        IReadOnlyCollection<LearningSignal> descriptionSignals,
        IEnumerable<MerchantEvidence> merchantEvidence)
    {
        var exact = Consensus.Of(descriptionSignals);
        if (exact is { IsAmbiguous: true })
        {
            return new(null, null, AmbiguousKey.Description, exact, AutomaticStage.Exact);
        }

        // A description with no merchant needs more agreeing decisions (FR-013).
        if (exact is not null
            && (merchantKey is not null || exact.Agreeing >= CategorisationSettings.NoMerchantMinimumSignals))
        {
            return new(exact.CategoryId, AutomaticStage.Exact, null, exact, AutomaticStage.Exact);
        }

        if (merchantKey is null)
        {
            return new(null, null, null, null, AutomaticStage.Exact);
        }

        // The nearest name with any decision settles it; one decision is enough (FR-022, FR-024).
        foreach (var (name, signals) in merchantEvidence)
        {
            var merchant = Consensus.Of(signals);
            if (merchant is null)
            {
                continue;
            }

            return merchant.IsAmbiguous
                ? new(null, null, AmbiguousKey.Merchant, merchant, AutomaticStage.Merchant, name)
                : new(merchant.CategoryId, AutomaticStage.Merchant, null, merchant, AutomaticStage.Merchant, name);
        }

        return new(null, null, null, null, AutomaticStage.Merchant);
    }
}
