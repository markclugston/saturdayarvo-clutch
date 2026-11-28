using Clutch.API.Domain.Accounts;
using Clutch.API.Domain.Shared;

namespace Clutch.API.Tests.Unit.Accounts;

// The validation table of specs/034-account-available-balance/contracts/available-balances.md.
public sealed class AvailableBalanceValidatorTests
{
    private const string RangeMessage = "Enter an amount between -999,999,999,999.99 and 999,999,999,999.99";

    private static readonly TimeProvider Clock =
        new FixedTimeProvider(new DateTimeOffset(2026, 11, 27, 12, 0, 0, TimeSpan.Zero));

    [Fact]
    public void A_valid_entry_is_typed()
    {
        var result = Validate("2026-11-01", 1250.5m);

        Assert.Empty(result.Errors);
        Assert.Equal(new DateOnly(2026, 11, 1), result.Value!.BalanceDate);
        Assert.Equal(1250.5m, result.Value.Amount);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-0.01")]
    [InlineData("-12.50")]
    public void Zero_and_negative_amounts_are_accepted(string amount)
    {
        var result = Validate("2026-11-01", decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture));

        Assert.Empty(result.Errors);
        Assert.NotNull(result.Value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("01/11/2026")]
    [InlineData("2026-02-30")]
    [InlineData(" 2026-11-01")]
    public void A_valid_date_is_required(string? date) =>
        AssertError(Validate(date, 1m), "balanceDate", "Enter a valid date");

    [Fact]
    public void A_date_is_not_in_the_future_anywhere_in_the_world()
    {
        // 12:00 UTC on 27 Nov is already 28 Nov at UTC+14.
        Assert.Empty(Validate("2026-11-28", 1m).Errors);
        AssertError(Validate("2026-11-29", 1m), "balanceDate", "Enter a date that is not in the future");
    }

    [Fact]
    public void An_amount_is_required() =>
        AssertError(Validate("2026-11-01", null), "amount", "Enter an amount");

    [Fact]
    public void The_limits_are_accepted_and_one_cent_beyond_either_is_rejected()
    {
        Assert.Empty(Validate("2026-11-01", 999_999_999_999.99m).Errors);
        Assert.Empty(Validate("2026-11-01", -999_999_999_999.99m).Errors);
        AssertError(Validate("2026-11-01", 1_000_000_000_000.00m), "amount", RangeMessage);
        AssertError(Validate("2026-11-01", -1_000_000_000_000.00m), "amount", RangeMessage);
        AssertError(Validate("2026-11-01", decimal.MaxValue), "amount", RangeMessage);
        AssertError(Validate("2026-11-01", decimal.MinValue), "amount", RangeMessage);
    }

    [Fact]
    public void Decimals_are_limited_to_the_currency_minor_units()
    {
        Assert.Empty(Validate("2026-11-01", 1.25m).Errors);
        Assert.Empty(Validate("2026-11-01", -1.2500m).Errors);
        AssertError(Validate("2026-11-01", 1.255m), "amount", "Enter at most 2 decimal places");
        AssertError(Validate("2026-11-01", -1.255m), "amount", "Enter at most 2 decimal places");
    }

    [Fact]
    public void A_currency_without_minor_units_takes_whole_amounts_only()
    {
        Assert.Empty(Validate("2026-11-01", -5000.00m, "JPY").Errors);
        AssertError(Validate("2026-11-01", 5000.5m, "JPY"), "amount", "JPY values have no decimal places");
    }

    [Fact]
    public void An_acceptable_date_is_reported_even_when_the_amount_fails()
    {
        Assert.Equal(new DateOnly(2026, 11, 1), Validate("2026-11-01", null).BalanceDate);
        Assert.Null(Validate("2026-11-29", 1m).BalanceDate);
    }

    [Fact]
    public void Every_failing_field_is_reported_together()
    {
        var result = Validate(null, null);

        Assert.Null(result.Value);
        Assert.Equal(["amount", "balanceDate"], result.Errors.Keys.Order(StringComparer.Ordinal));
    }

    private static AvailableBalanceValidationResult Validate(
        string? date,
        decimal? amount,
        string currencyCode = "AUD")
    {
        Assert.True(Currency.TryGet(currencyCode, out var currency));
        return AvailableBalanceValidator.Validate(
            new AvailableBalanceCandidate(date, amount),
            currency!,
            Clock);
    }

    private static void AssertError(AvailableBalanceValidationResult result, string field, string message)
    {
        Assert.Null(result.Value);
        var error = Assert.Single(result.Errors);
        Assert.Equal(field, error.Key);
        Assert.Equal(message, error.Value);
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
