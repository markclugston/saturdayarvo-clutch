using Clutch.API.Domain.Imports;

namespace Clutch.API.Application.Imports;

/// <summary>
/// An import upload that passed the checks made before its body is read; one attempt is counted.
/// </summary>
public sealed record ImportAdmission(Guid AccountId, ImportLimits Limits, long MaximumUploadBytes);
