using Clutch.API.Domain.Categorisation;

namespace Clutch.API.Tests.Unit.Categorisation;

public sealed class CertaintyTests
{
    private static readonly DateOnly Today = new(2026, 12, 18);
    private static readonly Guid Entertainment = Guid.NewGuid();
    private static readonly Guid Subscriptions = Guid.NewGuid();
    private static readonly Guid Music = Guid.NewGuid();
    private static readonly Guid Fitness = Guid.NewGuid();

    [Fact]
    public void No_signals_is_no_option() => Assert.Null(Certainty.Of([], Today));

    [Fact]
    public void One_signal_is_certain() =>
        Assert.Equal(Entertainment, Certainty.Of([Signal(Entertainment, MonthsAgo(1))], Today)!.CategoryId);

    [Fact]
    public void Signals_naming_one_category_are_certain_whatever_their_age()
    {
        var result = Certainty.Of([Signal(Fitness, MonthsAgo(20)), Signal(Fitness, MonthsAgo(14))], Today)!;

        Assert.Equal(Fitness, result.CategoryId);
        Assert.Equal(0, result.SetAside);
    }

    [Fact]
    public void Four_of_five_agreeing_with_the_latest_is_still_not_certain()
    {
        var result = Certainty.Of(
            [
                Signal(Entertainment, MonthsAgo(1)),
                Signal(Entertainment, MonthsAgo(2)),
                Signal(Entertainment, MonthsAgo(3)),
                Signal(Entertainment, MonthsAgo(4)),
                Signal(Subscriptions, MonthsAgo(5)),
            ],
            Today)!;

        Assert.False(result.IsCertain);
        Assert.Equal(2, result.Options);
    }

    [Fact]
    public void A_conflict_within_thirteen_months_is_not_certain_even_for_an_older_agreeing_majority()
    {
        var result = Certainty.Of(
            [
                Signal(Entertainment, MonthsAgo(1)),
                Signal(Entertainment, MonthsAgo(2)),
                Signal(Entertainment, MonthsAgo(3)),
                Signal(Entertainment, MonthsAgo(4)),
                Signal(Entertainment, MonthsAgo(5)),
                Signal(Subscriptions, MonthsAgo(6)),
            ],
            Today)!;

        Assert.False(result.IsCertain);
    }

    [Fact]
    public void Old_signals_are_set_aside_to_end_a_conflict()
    {
        var result = Certainty.Of(
            [
                Signal(Entertainment, MonthsAgo(1)),
                Signal(Entertainment, MonthsAgo(3)),
                Signal(Subscriptions, MonthsAgo(14)),
            ],
            Today)!;

        Assert.Equal(Entertainment, result.CategoryId);
        Assert.Equal(1, result.SetAside);
        Assert.Equal(2, result.Signals);
    }

    [Fact]
    public void Signals_are_set_aside_oldest_first_and_only_while_the_conflict_lasts()
    {
        var result = Certainty.Of(
            [
                Signal(Subscriptions, MonthsAgo(20)),
                Signal(Music, MonthsAgo(15)),
                Signal(Entertainment, MonthsAgo(1)),
                Signal(Entertainment, MonthsAgo(2)),
            ],
            Today)!;

        Assert.Equal(Entertainment, result.CategoryId);
        Assert.Equal(2, result.SetAside);
    }

    [Fact]
    public void Setting_aside_stops_when_the_conflict_ends()
    {
        var result = Certainty.Of(
            [
                Signal(Subscriptions, MonthsAgo(20)),
                Signal(Entertainment, MonthsAgo(15)),
                Signal(Entertainment, MonthsAgo(2)),
            ],
            Today)!;

        Assert.Equal(Entertainment, result.CategoryId);
        Assert.Equal(1, result.SetAside);
        Assert.Equal(2, result.Signals);
    }

    [Fact]
    public void A_conflict_of_only_old_signals_leaves_the_newest_category()
    {
        var result = Certainty.Of([Signal(Subscriptions, MonthsAgo(20)), Signal(Music, MonthsAgo(15))], Today)!;

        Assert.Equal(Music, result.CategoryId);
        Assert.Equal(1, result.SetAside);
    }

    [Fact]
    public void A_conflict_with_a_signal_inside_thirteen_months_is_not_certain_when_two_remain()
    {
        var result = Certainty.Of(
            [Signal(Subscriptions, MonthsAgo(12)), Signal(Entertainment, MonthsAgo(1))], Today)!;

        Assert.False(result.IsCertain);
        Assert.Equal(0, result.SetAside);
    }

    [Fact]
    public void Signals_on_the_same_date_are_set_aside_earliest_decision_first()
    {
        var date = MonthsAgo(20);
        var early = new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var result = Certainty.Of(
            [
                Signal(Entertainment, date, early.AddDays(1)),
                Signal(Subscriptions, date, early),
            ],
            Today)!;

        Assert.Equal(Entertainment, result.CategoryId);
    }

    private static DateOnly MonthsAgo(int months) => Today.AddMonths(-months);

    private static LearningSignal Signal(Guid category, DateOnly date, DateTimeOffset? decided = null) =>
        new(Guid.NewGuid(), category, decided ?? new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), date, "KEY", 10m);
}
