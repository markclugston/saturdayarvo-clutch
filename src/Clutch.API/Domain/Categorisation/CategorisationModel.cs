namespace Clutch.API.Domain.Categorisation;

/// <summary>A user's trained model and the precision measured for it. At most one per user.</summary>
public sealed class CategorisationModel
{
    private CategorisationModel()
    {
    }

    public CategorisationModel(string ownerUserId)
    {
        OwnerUserId = ownerUserId;
    }

    public string OwnerUserId { get; private set; } = string.Empty;

    public byte[] Model { get; private set; } = [];

    public int FormatVersion { get; private set; }

    public int ModelVersion { get; private set; }

    public DateTimeOffset TrainedAtUtc { get; private set; }

    public long SignalsRevision { get; private set; }

    public decimal ApplyThreshold { get; private set; }

    public decimal CrossCheckedPrecision { get; private set; }

    public void Replace(
        byte[] model,
        int formatVersion,
        Calibration calibration,
        long signalsRevision,
        DateTimeOffset now)
    {
        Model = model;
        FormatVersion = formatVersion;
        ModelVersion++;
        TrainedAtUtc = now;
        SignalsRevision = signalsRevision;
        ApplyThreshold = calibration.Threshold;
        CrossCheckedPrecision = calibration.Precision;
    }
}
