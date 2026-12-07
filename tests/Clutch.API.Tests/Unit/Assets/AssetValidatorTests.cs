using Clutch.API.Domain.Assets;
using Clutch.API.Domain.Shared;

namespace Clutch.API.Tests.Unit.Assets;

public sealed class AssetValidatorTests
{
    private static readonly TimeProvider Clock =
        new FixedTimeProvider(new DateTimeOffset(2026, 11, 27, 12, 0, 0, TimeSpan.Zero));

    [Fact]
    public void A_valid_asset_is_trimmed_and_typed()
    {
        var result = Validate(Candidate(
            name: "  House  ",
            description: "  Family home  ",
            valuations: [new ValuationCandidate(null, 12000.5m, "2026-01-01")]));

        Assert.Empty(result.Errors);
        var asset = result.Value!;
        Assert.Equal("House", asset.Name);
        Assert.Equal("Family home", asset.Description);
        Assert.Equal("AUD", asset.Currency.Code);
        var valuation = Assert.Single(asset.Valuations);
        Assert.Null(valuation.Id);
        Assert.Equal(12000.5m, valuation.Value);
        Assert.Equal(new DateOnly(2026, 1, 1), valuation.ValuationDate);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void A_blank_description_becomes_null(string? description) =>
        Assert.Null(Validate(Candidate(description: description)).Value!.Description);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void A_name_is_required(string? name) =>
        AssertError(Candidate(name: name), "name", "Enter a name");

    [Fact]
    public void A_name_is_limited_to_100_characters_after_trimming()
    {
        Assert.Empty(Validate(Candidate(name: $"  {new string('n', 100)}  ")).Errors);
        AssertError(Candidate(name: new string('n', 101)), "name", "Enter a name of up to 100 characters");
    }

    [Fact]
    public void A_description_is_limited_to_500_characters()
    {
        Assert.Empty(Validate(Candidate(description: new string('d', 500))).Errors);
        AssertError(
            Candidate(description: new string('d', 501)),
            "description",
            "Enter a description of up to 500 characters");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("XXX")]
    [InlineData("aud")]
    public void A_supported_currency_is_required(string? currencyCode) =>
        AssertError(Candidate(currencyCode: currencyCode), "currencyCode", "Select a currency");

    [Fact]
    public void At_least_one_valuation_is_required() =>
        AssertError(Candidate(valuations: []), "valuations", "Add at least one valuation");

    [Fact]
    public void A_value_is_required() =>
        AssertValueError(null, "AUD", "Enter a value");

    [Fact]
    public void A_negative_value_is_rejected_and_zero_is_accepted()
    {
        AssertValueError(-0.01m, "AUD", "Enter a value of 0 or more");
        Assert.Empty(Validate(Candidate(valuations: [new(null, 0m, "2026-01-01")])).Errors);
    }

    [Fact]
    public void The_cap_is_accepted_and_one_cent_more_is_rejected()
    {
        Assert.Empty(Validate(Candidate(valuations: [new(null, 999_999_999_999.99m, "2026-01-01")])).Errors);
        AssertValueError(1_000_000_000_000.00m, "AUD", "Enter a value up to 999,999,999,999.99");
    }

    [Fact]
    public void Decimals_are_limited_to_the_currency_minor_units()
    {
        Assert.Empty(Validate(Candidate(valuations: [new(null, 1.25m, "2026-01-01")])).Errors);
        Assert.Empty(Validate(Candidate(valuations: [new(null, 1.2500m, "2026-01-01")])).Errors);
        AssertValueError(1.255m, "AUD", "Enter at most 2 decimal places");
        AssertValueError(5000.5m, "JPY", "JPY values have no decimal places");
        Assert.Empty(Validate(Candidate(
            currencyCode: "JPY",
            valuations: [new(null, 5000.00m, "2026-01-01")])).Errors);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("01/01/2026")]
    [InlineData("2026-02-30")]
    public void A_valid_valuation_date_is_required(string? date) =>
        AssertError(
            Candidate(valuations: [new(null, 1m, date)]),
            "valuations[0].valuationDate",
            "Enter a valid date");

    [Fact]
    public void A_date_is_not_in_the_future_anywhere_in_the_world()
    {
        // 12:00 UTC on 27 Nov is already 28 Nov at UTC+14.
        Assert.Empty(Validate(Candidate(valuations: [new(null, 1m, "2026-11-28")])).Errors);
        AssertError(
            Candidate(valuations: [new(null, 1m, "2026-11-29")]),
            "valuations[0].valuationDate",
            "Enter a date that is not in the future");
    }

    [Fact]
    public void Valuation_dates_are_unique_within_the_asset()
    {
        var result = Validate(Candidate(valuations:
        [
            new(null, 1m, "2026-01-01"),
            new(null, 2m, "2026-02-01"),
            new(null, 3m, "2026-01-01"),
        ]));

        Assert.Equal(
            ["valuations[0].valuationDate", "valuations[2].valuationDate"],
            result.Errors.Keys.Order(StringComparer.Ordinal));
        Assert.All(result.Errors.Values, message => Assert.Equal("This valuation date is already used", message));
        Assert.Null(result.Value);
    }

    [Fact]
    public void A_valuation_id_is_parsed_and_an_invalid_one_is_a_field_error()
    {
        var id = Guid.NewGuid();
        Assert.Equal(id, Validate(Candidate(valuations: [new(id.ToString(), 1m, "2026-01-01")]))
            .Value!.Valuations[0].Id);
        AssertError(
            Candidate(valuations: [new("not-an-id", 1m, "2026-01-01")]),
            "valuations[0].id",
            AssetValidator.UnknownValuationMessage);
    }

    [Fact]
    public void Every_failing_field_is_reported_together()
    {
        var result = Validate(new AssetCandidate(
            null,
            new string('d', 501),
            null,
            [new(null, -1m, null)]));

        Assert.Equal(
            ["currencyCode", "description", "name", "valuations[0].valuationDate", "valuations[0].value"],
            result.Errors.Keys.Order(StringComparer.Ordinal));
    }

    public sealed record NameSample(string Name, string[] Others, string? Error);

    // The samples the browser rule also runs (050 SC-004). The duplicate check itself is the
    // service's query, which compares the same keys.
    [Fact]
    public void The_shared_name_samples_hold()
    {
        foreach (var sample in ParitySamples.Read<NameSample[]>("assetNameSamples.json"))
        {
            var result = Validate(Candidate(name: sample.Name));

            if (sample.Error == AssetValidator.ReservedNameMessage)
            {
                AssertError(Candidate(name: sample.Name), "name", sample.Error);
                continue;
            }

            Assert.Empty(result.Errors);
            var key = NameKey.For(result.Value!.Name);
            Assert.Equal(
                sample.Error is not null,
                sample.Others.Any(other => NameKey.For(other.Trim()) == key));
        }
    }

    private static AssetCandidate Candidate(
        string? name = "House",
        string? description = null,
        string? currencyCode = "AUD",
        IReadOnlyList<ValuationCandidate>? valuations = null) =>
        new(name, description, currencyCode, valuations ?? [new(null, 100m, "2026-01-01")]);

    private sealed record RuleSample(
        IncomeAccountCandidate[] IncomeAccounts,
        ExpenseSample[] ExpenseAccounts,
        Dictionary<string, string> Errors);

    private sealed record ExpenseSample(string AccountId, string?[]? Descriptions);

    [Fact]
    public void Cash_flow_rules_follow_the_samples_shared_with_the_browser()
    {
        foreach (var sample in ParitySamples.Read<RuleSample[]>("assetCashFlowRuleSamples.json"))
        {
            var result = Validate(Rules(
                sample.IncomeAccounts,
                sample.ExpenseAccounts
                    .Select(entry => new ExpenseAccountCandidate(entry.AccountId, entry.Descriptions ?? []))
                    .ToArray()));

            Assert.Equal(sample.Errors, result.Errors);
        }
    }

    [Fact]
    public void Valid_rules_are_trimmed_typed_and_kept_in_order()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        var third = Guid.NewGuid();
        var fourth = Guid.NewGuid();

        var result = Validate(Rules(
            [new(first.ToString(), ["  Rent ", "Bond"]), new(second.ToString(), ["rent"])],
            [new(third.ToString(), ["Fuel"]), new(fourth.ToString(), [])]));

        Assert.Empty(result.Errors);
        var rules = result.Value!.CashFlowRules!;
        Assert.Equal([first, second], rules.IncomeAccounts.Select(entry => entry.AccountId));
        Assert.Equal(["Rent", "Bond"], rules.IncomeAccounts[0].Descriptions);
        Assert.Equal(["rent"], rules.IncomeAccounts[1].Descriptions);
        Assert.Equal([third, fourth], rules.ExpenseAccounts.Select(entry => entry.AccountId));
        Assert.Equal(["Fuel"], rules.ExpenseAccounts[0].Descriptions);
    }

    [Fact]
    public void A_null_entry_is_a_missing_account() =>
        AssertError(Rules([null]), "incomeAccounts[0].accountId", "Choose an account or remove this entry");

    [Fact]
    public void A_null_expense_account_is_missing() =>
        AssertError(Rules([], [null]), "expenseAccounts[0].accountId", "Choose an account or remove this entry");

    [Fact]
    public void A_null_description_is_blank() =>
        AssertError(
            Rules([new(Guid.NewGuid().ToString(), [null])]),
            "incomeAccounts[0].descriptions[0]",
            "Enter a description");

    [Fact]
    public void A_null_expense_description_is_blank() =>
        AssertError(
            Rules([], [new(Guid.NewGuid().ToString(), [null])]),
            "expenseAccounts[0].descriptions[0]",
            "Enter a description");

    [Fact]
    public void Expense_descriptions_are_trimmed_and_kept_in_order()
    {
        var account = Guid.NewGuid();

        var result = Validate(Rules([], [new(account.ToString(), ["  Fuel ", "Tolls"])]));

        Assert.Empty(result.Errors);
        Assert.Equal(["Fuel", "Tolls"], result.Value!.CashFlowRules!.ExpenseAccounts[0].Descriptions);
    }

    [Fact]
    public void The_same_invalid_description_gets_the_same_message_on_both_sides()
    {
        foreach (var description in new[] { "", " ", new string('a', 101), "Card 4111 1111 1111 1111" })
        {
            var income = Validate(Rules([new(Guid.NewGuid().ToString(), [description])])).Errors;
            var expense = Validate(Rules([], [new(Guid.NewGuid().ToString(), [description])])).Errors;

            Assert.Equal(
                income.Values.Single(),
                expense.Values.Single());
            Assert.Equal("incomeAccounts[0].descriptions[0]", income.Keys.Single());
            Assert.Equal("expenseAccounts[0].descriptions[0]", expense.Keys.Single());
        }
    }

    [Fact]
    public void The_same_text_saves_under_an_income_and_an_expense_account()
    {
        var result = Validate(Rules(
            [new(Guid.NewGuid().ToString(), ["Rent"])],
            [new(Guid.NewGuid().ToString(), ["Rent"])]));

        Assert.Empty(result.Errors);
    }

    [Fact]
    public void An_income_account_without_descriptions_is_refused() =>
        AssertError(
            Rules([new(Guid.NewGuid().ToString(), [])]),
            "incomeAccounts[0].descriptions",
            "Add at least one description");

    [Fact]
    public void An_expense_account_may_have_no_descriptions()
    {
        var result = Validate(Rules([], [new(Guid.NewGuid().ToString(), [])]));

        Assert.Empty(result.Errors);
    }

    [Fact]
    public void An_account_on_both_sides_needs_expense_descriptions()
    {
        var account = Guid.NewGuid().ToString();

        AssertError(
            Rules([new(account, ["Rent"])], [new(account.ToUpperInvariant(), [])]),
            "expenseAccounts[0].descriptions",
            "Add a description: this account is also an income account");
    }

    [Fact]
    public void An_account_may_be_income_and_expense_when_the_expense_has_descriptions()
    {
        var account = Guid.NewGuid().ToString();

        var result = Validate(Rules([new(account, ["Rent"])], [new(account, ["Gympie"])]));

        Assert.Empty(result.Errors);
    }

    [Fact]
    public void A_create_has_no_rules() => Assert.Null(Validate(Candidate()).Value!.CashFlowRules);

    private static AssetCandidate Rules(
        IReadOnlyList<IncomeAccountCandidate?> income,
        IReadOnlyList<ExpenseAccountCandidate?>? expense = null) =>
        Candidate() with { CashFlowRules = new CashFlowRulesCandidate(income, expense ?? []) };

    private static AssetValidationResult Validate(AssetCandidate candidate) =>
        AssetValidator.Validate(candidate, Clock);

    private static void AssertError(AssetCandidate candidate, string field, string message)
    {
        var result = Validate(candidate);
        Assert.Null(result.Value);
        var error = Assert.Single(result.Errors);
        Assert.Equal(field, error.Key);
        Assert.Equal(message, error.Value);
    }

    private static void AssertValueError(decimal? value, string currencyCode, string message) =>
        AssertError(
            Candidate(currencyCode: currencyCode, valuations: [new(null, value, "2026-01-01")]),
            "valuations[0].value",
            message);

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
