namespace Clutch.API.Domain.Categorisation;

/// <summary>The engine's fixed values (spec 074 Assumptions). They are not user settings.</summary>
public static class CategorisationSettings
{
    /// <summary>Signals on transactions older than this are set aside only to end a conflict (075 FR-006).</summary>
    public const int ConflictAgeMonths = 13;

    /// <summary>How much the match's own categories count for in step 3 (075 FR-010).</summary>
    public const double MlMatchCategoryWeight = 2.0;

    public const int MlMinimumSignals = 20;
    public const int MlMinimumCategories = 2;
    public const int MlCategoryMinimumSignals = 5;
    public const int MlCrossCheckFolds = 5;
    public const int MlLowestThresholdPercent = 90;
    public const int MlHighestThresholdPercent = 99;
    public const double MlTargetPrecision = 0.97;
    public const int MlMinimumPredictions = 20;
    public const double MlRetentionConfidence = 0.70;
    public const double HalfLifeMonths = 24;
    public const double MinimumTrainingWeight = 0.25;

    /// <summary>Training steps a full relearn reports: the cross-check folds, then the final fit (075 data-model).</summary>
    public const int RelearnTrainingSteps = MlCrossCheckFolds + 1;

    public const int OverdueManualActions = 4;
    public const int BatchSize = 500;
    public const int MaximumFailedAttempts = 4;
    public const int MaximumConcurrentBackgroundRuns = 4;

    public static readonly TimeSpan QuietPeriod = TimeSpan.FromSeconds(30);
    public static readonly TimeSpan LeaseLifetime = TimeSpan.FromMinutes(2);
    public static readonly TimeSpan LeaseRenewalInterval = TimeSpan.FromSeconds(30);
    public static readonly TimeSpan RelearnHeartbeatInterval = TimeSpan.FromSeconds(5);
    public static readonly TimeSpan RelearnCancelPollInterval = TimeSpan.FromSeconds(2);
    public static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(5);

    private static readonly TimeSpan[] RetryDelays =
        [TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(30)];

    /// <summary>The delay after the given number of consecutive failures.</summary>
    public static TimeSpan RetryDelay(int failedAttempts) =>
        RetryDelays[Math.Clamp(failedAttempts - 1, 0, RetryDelays.Length - 1)];
}
