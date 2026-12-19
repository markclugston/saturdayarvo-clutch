using Clutch.API.Domain.Transactions;

namespace Clutch.API.Domain.Categorisation;

/// <summary>The key that was not certain, when a transaction passes on to stage 3 because of one.</summary>
public enum NotCertainKey
{
    Description,
    Merchant,
}

/// <summary>
/// What stages 1 and 2 say about a transaction: a category from a certain key, or none, which
/// passes the transaction on to stage 3 (FR-003).
/// </summary>
public sealed record PipelineDecision(
    Guid? CategoryId,
    AutomaticStage? Stage,
    CertaintyResult? Evidence,
    AutomaticStage StageReached,
    string? Merchant = null,
    NotCertainKey? NotCertain = null,
    decimal? Confidence = null)
{
    public bool PassesOn => CategoryId is null;
}

/// <summary>The signals of one merchant name: the transaction's own key, or a family it belongs to.</summary>
public sealed record MerchantEvidence(
    string Name,
    IReadOnlyCollection<LearningSignal> Signals,
    decimal Confidence = CategorisationSettings.MerchantNameConfidence);

public static class CategorisationPipeline
{
    /// <param name="merchantKey">Null is no merchant.</param>
    /// <param name="descriptionSignals">Signals sharing the description key and direction.</param>
    /// <param name="merchantEvidence">In the transaction's direction, nearest first (074 FR-024).</param>
    /// <param name="evaluationDate">The date the 13-month rule is counted back from.</param>
    public static PipelineDecision Decide(
        string? merchantKey,
        IReadOnlyCollection<LearningSignal> descriptionSignals,
        IEnumerable<MerchantEvidence> merchantEvidence,
        DateOnly evaluationDate)
    {
        var exact = Certainty.Of(descriptionSignals, evaluationDate);
        if (exact is { IsCertain: true })
        {
            return new(exact.CategoryId, AutomaticStage.Exact, exact, AutomaticStage.Exact, Confidence: 1m);
        }

        NotCertainKey? notCertain = exact is null ? null : NotCertainKey.Description;
        if (merchantKey is null)
        {
            return new(null, null, exact, AutomaticStage.Exact, null, notCertain);
        }

        // Step 2 is tried whatever step 1 said; the nearest name with any decision settles it (FR-004).
        foreach (var (name, signals, confidence) in merchantEvidence)
        {
            var merchant = Certainty.Of(signals, evaluationDate);
            if (merchant is null)
            {
                continue;
            }

            return merchant.IsCertain
                ? new(merchant.CategoryId, AutomaticStage.Merchant, merchant, AutomaticStage.Merchant, name,
                    Confidence: confidence)
                : new(null, null, merchant, AutomaticStage.Merchant, name, NotCertainKey.Merchant);
        }

        return new(null, null, exact, AutomaticStage.Merchant, null, notCertain);
    }
}
