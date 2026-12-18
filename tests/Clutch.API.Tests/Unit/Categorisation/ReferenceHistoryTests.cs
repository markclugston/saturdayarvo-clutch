using Clutch.API.Application.Categorisation;
using Clutch.API.Domain.Categorisation;
using Clutch.API.Domain.Transactions;
using Clutch.API.Infrastructure.Categorisation;

namespace Clutch.API.Tests.Unit.Categorisation;

/// <summary>
/// Replays a synthetic, labelled Australian history in date order (SC-001, SC-003, SC-004): each
/// transaction is first offered to the engine, then labelled by the user if the engine abstained.
/// </summary>
public sealed class ReferenceHistoryTests
{
    private static readonly string[] Places =
        ["ALTONA", "NEWPORT", "WERRIBEE", "WILLIAMSTOWN", "FOOTSCRAY", "SUNSHINE", "LAVERTON", "SEDDON"];

    private static readonly Guid Account = new("11111111-1111-1111-1111-111111111111");

    [Fact]
    public void Automatic_categorisations_are_accurate_and_cover_repeated_spending()
    {
        var (automatic, later, occurrences, signalCount) = Replay(History());
        Assert.True(later.Count > 0, $"Only {signalCount} manual categorisations; 100 are needed to measure coverage");
        // Every stage must have decided something, or its precision check proves nothing.
        Assert.Equal(3, automatic.Select(item => item.Stage).Distinct().Count());
        AssertPrecision(automatic, 0.98);
        AssertPrecision([.. automatic.Where(item => item.Stage == AutomaticStage.Exact)], 0.995);
        AssertPrecision([.. automatic.Where(item => item.Stage == AutomaticStage.Merchant)], 0.995);
        AssertPrecision([.. automatic.Where(item => item.Stage == AutomaticStage.Ml)], 0.95);
        var coverage = later.Count(item => item.Covered) / (double)later.Count;
        Assert.True(coverage >= 0.60, $"Coverage {coverage:P1}");
        var repeated = later.Where(item => occurrences[item.Entry.Key] >= 3).ToList();
        var repeatedCoverage = repeated.Count(item => item.Covered) / (double)repeated.Count;
        Assert.True(repeatedCoverage >= 0.85, $"Repeated coverage {repeatedCoverage:P1}");
        // 075 SC-001: steps 1 and 2 never decide against a different decision from the last 13 months.
        Assert.DoesNotContain(automatic, item => item.Stage != AutomaticStage.Ml && item.Disputed);
        // SC-004: a merchant whose purchases go either way is never categorised beyond its own description.
        Assert.DoesNotContain(automatic, item => item.Entry.Ambiguous && item.Stage != AutomaticStage.Exact);
    }

    // 075 SC-002, SC-003: one description whose category follows the date and the amount, which only step 3 can learn.
    [Fact]
    public void A_description_split_by_date_and_amount_is_allocated_by_the_model_at_high_precision()
    {
        var (automatic, later, _, signalCount) = Replay(SplitHistory(), measureAfter: 30);

        Assert.True(later.Count > 0, $"Only {signalCount} manual categorisations; 30 are needed to measure coverage");
        var coverage = later.Count(item => item.Covered) / (double)later.Count;
        Assert.True(coverage >= 0.80, $"Coverage {coverage:P1}");
        AssertPrecision(automatic, 0.95);
    }

    private static List<Entry> SplitHistory()
    {
        var food = Guid.NewGuid();
        var fuel = Guid.NewGuid();
        var random = new Random(7);
        var entries = new List<Entry>();
        for (var index = 0; index < 600; index++)
        {
            var date = new DateOnly(2024, 1, 1).AddDays(index);
            // The same till description: a small early-month spend is lunch, a large late-month one is fuel.
            var early = random.Next(2) == 0;
            var day = early ? 1 + random.Next(8) : 22 + random.Next(7);
            var when = new DateOnly(date.Year, date.Month, day);
            var amount = early ? 12 + random.Next(8) : 80 + random.Next(30);
            entries.Add(Make(when, "CORNER STORE 24 7", early ? food : fuel, amount, false));
        }

        return [.. entries.OrderBy(entry => entry.Date)];
    }

    private static (List<Applied> Automatic, List<(Entry Entry, bool Covered)> Later, Dictionary<string, int> Occurrences, int SignalCount) Replay(List<Entry> history, int measureAfter = 100)
    {
        var classifier = new MlNetCategoryClassifier();
        var signals = new List<(Entry Entry, LearningSignal Signal)>();
        var automatic = new List<Applied>();
        var later = new List<(Entry Entry, bool Covered)>();
        ICategoryModel? model = null;
        var threshold = 1d;
        var trainedAt = 0;
        var occurrences = history.GroupBy(entry => entry.Key).ToDictionary(group => group.Key, group => group.Count());

        for (var index = 0; index < history.Count; index++)
        {
            var entry = history[index];
            var description = signals.Where(item => item.Entry.Key == entry.Key).Select(item => item.Signal).ToList();
            var merchant = signals
                .Where(item => entry.Merchant is not null && item.Entry.Merchant == entry.Merchant)
                .Select(item => item.Signal)
                .ToList();
            var decision = CategorisationPipeline.Decide(
                entry.Merchant, description, entry.Merchant is null ? [] : [new(entry.Merchant, merchant)], entry.Date);
            var (category, stage) = (decision.CategoryId, decision.Stage);
            var eligibility = MlActivation.Evaluate(
                [.. signals.Select(item => (TransactionDirection.Outgoing, item.Signal.CategoryId))]);
            if (decision.PassesOn && eligibility.IsActive)
            {
                // The engine retrains after every label; every 25 keeps the test quick.
                if (trainedAt == 0 || signals.Count >= trainedAt + 25)
                {
                    trainedAt = signals.Count;
                    var trained = ModelTrainer.Train(
                        classifier,
                        [.. signals.Select(item => new TrainingExample(
                            Features(item.Entry),
                            item.Signal.CategoryId,
                            TrainingWeight.For(item.Entry.Date, entry.Date)))],
                        eligibility,
                        CancellationToken.None);
                    model = trained is null ? null : classifier.Load(trained.Model);
                    threshold = trained is null ? 1d : (double)trained.Calibration.Threshold;
                }

                if (model is not null
                    && MlRetention.Decide(
                        null,
                        model.Score([Features(entry)])[0],
                        eligibility.For(TransactionDirection.Outgoing),
                        threshold) is { } predicted)
                {
                    (category, stage) = (predicted, AutomaticStage.Ml);
                }
            }

            if (signals.Count >= measureAfter)
            {
                later.Add((entry, category is not null));
            }

            if (category is { } applied)
            {
                var key = stage == AutomaticStage.Merchant ? merchant : description;
                var line = entry.Date.AddMonths(-CategorisationSettings.ConflictAgeMonths);
                var disputed = key.Any(signal => signal.TransactionDate >= line && signal.CategoryId != applied);
                automatic.Add(new Applied(entry, stage!.Value, applied == entry.Label, disputed));
            }

            // The user labels what the engine left, and corrects what it got wrong.
            if (category != entry.Label)
            {
                signals.Add((entry, new LearningSignal(
                    Guid.NewGuid(),
                    entry.Label,
                    new DateTimeOffset(entry.Date, TimeOnly.MinValue, TimeSpan.Zero).AddSeconds(index),
                    entry.Date,
                    entry.Key,
                    entry.Amount)));
            }
        }

        return (automatic, later, occurrences, signals.Count);
    }

    private static void AssertPrecision(IReadOnlyCollection<Applied> items, double target)
    {
        if (items.Count == 0)
        {
            return;
        }

        var precision = items.Count(item => item.Correct) / (double)items.Count;
        var wrong = string.Join("; ", items.Where(item => !item.Correct).Select(item => item.Entry.Key).Take(5));
        Assert.True(precision >= target, $"Precision {precision:P2} over {items.Count}: {wrong}");
    }

    private static CategoryFeatures Features(Entry entry) =>
        new(entry.Key, entry.Merchant, TransactionDirection.Outgoing, Account, entry.Amount, entry.Date);

    private static List<Entry> History()
    {
        var categories = new Dictionary<string, Guid>(StringComparer.Ordinal);
        Guid Category(string name) =>
            categories.TryGetValue(name, out var id) ? id : categories[name] = Guid.NewGuid();
        // Merchant, category, typical amount, and whether the description varies by place.
        (string Merchant, string Category, decimal Amount, bool Varies)[] shops =
        [
            ("WOOLWORTHS", "Groceries", 80, true),
            ("COLES", "Groceries", 70, true),
            ("ALDI", "Groceries", 60, true),
            ("BUNNINGS", "Garden", 45, true),
            ("SNAP FITNESS", "Gym", 30, false),
            ("NETFLIX.COM", "Streaming", 23, false),
            ("SPOTIFY", "Streaming", 14, false),
            ("AMPOL FOODARY", "Fuel", 90, true),
            ("BP CONNECT", "Fuel", 85, true),
            ("CHEMIST WAREHOUSE", "Health", 35, true),
            ("TELSTRA", "Phone", 89, false),
            ("ORIGIN ENERGY", "Power", 160, false),
        ];
        // A long tail of local businesses, so most new names still need the user.
        string[] names =
        [
            "AMBER", "BANKSIA", "CORAL", "DINGO", "EMBER", "FERN", "GALAH", "HARBOUR", "IVY", "JARRAH", "KOALA",
            "LORIKEET", "MAGPIE", "NECTAR", "OPAL", "PELICAN", "QUOKKA", "ROSELLA", "SPINIFEX", "TEATREE",
            "URCHIN", "VERBENA", "WATTLE", "XANTHE", "YABBY", "ZAMIA", "BOTTLEBRUSH", "CASUARINA",
        ];
        (string Suffix, string Category)[] trades =
        [
            ("CAFE", "Dining"), ("PIZZA", "Dining"), ("SUSHI", "Dining"), ("HARDWARE", "Garden"),
            ("NURSERY", "Garden"), ("PHARMACY", "Health"), ("DENTAL", "Health"), ("NEWSAGENCY", "Gifts"),
            ("FLORIST", "Gifts"), ("BARBER", "Care"), ("LAUNDRY", "Care"),
        ];
        var random = new Random(42);
        var start = new DateOnly(2024, 1, 1);
        var entries = new List<Entry>();
        for (var index = 0; index < 900; index++)
        {
            var date = start.AddDays(index);
            var shop = shops[random.Next(shops.Length)];
            var description = shop.Varies ? $"{shop.Merchant} {Places[random.Next(Places.Length)]}" : shop.Merchant;
            entries.Add(Make(date, description, Category(shop.Category), shop.Amount + random.Next(10), false));
            if (index % 3 == 0)
            {
                var trade = trades[random.Next(trades.Length)];
                var name = names[random.Next(names.Length)];
                entries.Add(Make(date, $"{name} {trade.Suffix}", Category(trade.Category), 20, false));
            }

            if (index % 40 == 0)
            {
                var name = index % 80 == 0 ? "Household" : "Clothing";
                entries.Add(Make(date, "KMART ALTONA", Category(name), 25, true));
            }
        }

        return entries;
    }

    private static Entry Make(DateOnly date, string description, Guid label, decimal amount, bool ambiguous) =>
        new(date, DescriptionKey.For(description), MerchantKey.For(description), label, amount, ambiguous);

    private sealed record Entry(
        DateOnly Date, string Key, string? Merchant, Guid Label, decimal Amount, bool Ambiguous);

    private sealed record Applied(Entry Entry, AutomaticStage Stage, bool Correct, bool Disputed);
}
