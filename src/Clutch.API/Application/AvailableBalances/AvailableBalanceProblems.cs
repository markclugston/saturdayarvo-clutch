using Clutch.API.Api.ProblemDetails;

namespace Clutch.API.Application.AvailableBalances;

internal static class AvailableBalanceProblems
{
    public static ApiProblemException Invalid(IReadOnlyDictionary<string, string> errors) =>
        new(
            StatusCodes.Status400BadRequest,
            "The available balance is invalid.",
            "Correct the highlighted fields and try again.",
            errors.ToDictionary(pair => pair.Key, pair => new[] { pair.Value }));

    // Unknown, foreign and already deleted entries all look the same (SEC-001).
    public static ApiProblemException NotFound() =>
        new(
            StatusCodes.Status404NotFound,
            "Available balance not found.",
            "The available balance does not exist or is not available to this user.");

    // A foreign account looks exactly like an unknown one (SEC-001).
    public static ApiProblemException AccountNotFound() =>
        new(
            StatusCodes.Status404NotFound,
            "Account not found.",
            "The account does not exist or is not available to this user.");
}
