using Clutch.API.Domain.Transactions;

namespace Clutch.API.Tests.Unit.Categorisation;

public sealed class TransactionAllocationTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 14, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void A_manual_allocation_records_source_time_and_version()
    {
        var row = Create();

        Assert.True(row.AllocateManually(Guid.NewGuid(), Now));

        Assert.Equal(AllocationSource.Manual, row.AllocationSource);
        Assert.Null(row.AutomaticStage);
        Assert.Equal(Now, row.AllocationDecidedAtUtc);
        Assert.Equal(1, row.AllocationVersion);
    }

    [Fact]
    public void The_engine_never_changes_a_manual_allocation()
    {
        var row = Create();
        var category = Guid.NewGuid();
        row.AllocateManually(category, Now);

        Assert.False(row.TryAllocateAutomatically(Guid.NewGuid(), AutomaticStage.Exact, 1m, Now));
        Assert.False(row.TryAllocateAutomatically(null, AutomaticStage.Ml, 1m, Now));
        Assert.Equal(category, row.CategoryNodeId);
        Assert.Equal(1, row.AllocationVersion);
    }

    [Fact]
    public void Unallocated_clears_source_and_stage()
    {
        var row = Create();
        row.TryAllocateAutomatically(Guid.NewGuid(), AutomaticStage.Merchant, 1m, Now);

        Assert.True(row.AllocateManually(null, Now));

        Assert.Null(row.CategoryNodeId);
        Assert.Null(row.AllocationSource);
        Assert.Null(row.AutomaticStage);
        Assert.Equal(2, row.AllocationVersion);
    }

    [Fact]
    public void Confirming_an_automatic_category_is_a_change()
    {
        var row = Create();
        var category = Guid.NewGuid();
        row.TryAllocateAutomatically(category, AutomaticStage.Exact, 1m, Now);

        Assert.True(row.AllocateManually(category, Now));

        Assert.Equal(AllocationSource.Manual, row.AllocationSource);
        Assert.Equal(2, row.AllocationVersion);
    }

    [Fact]
    public void Repeating_the_current_allocation_changes_nothing()
    {
        var row = Create();

        Assert.False(row.AllocateManually(null, Now));
        var category = Guid.NewGuid();
        row.TryAllocateAutomatically(category, AutomaticStage.Exact, 1m, Now);
        Assert.False(row.TryAllocateAutomatically(category, AutomaticStage.Exact, 1m, Now));
        Assert.Equal(1, row.AllocationVersion);
    }

    [Fact]
    public void An_automatic_allocation_stores_its_confidence()
    {
        var row = Create();

        row.TryAllocateAutomatically(Guid.NewGuid(), AutomaticStage.Ml, 0.9345m, Now);

        Assert.Equal(0.9345m, row.AutomaticConfidence);
    }

    [Fact]
    public void A_manual_allocation_and_unallocated_clear_the_confidence()
    {
        var row = Create();
        var category = Guid.NewGuid();
        row.TryAllocateAutomatically(category, AutomaticStage.Ml, 0.95m, Now);
        row.AllocateManually(category, Now);
        Assert.Null(row.AutomaticConfidence);

        var other = Create();
        other.TryAllocateAutomatically(category, AutomaticStage.Ml, 0.95m, Now);
        other.TryAllocateAutomatically(null, AutomaticStage.Ml, 1m, Now);
        Assert.Null(other.AutomaticConfidence);
    }

    [Fact]
    public void A_confidence_only_update_raises_the_version_and_keeps_the_allocation()
    {
        var row = Create();
        var category = Guid.NewGuid();
        row.TryAllocateAutomatically(category, AutomaticStage.Ml, 0.95m, Now);

        Assert.True(row.TryUpdateAutomaticConfidence(0.96m));

        Assert.Equal(0.96m, row.AutomaticConfidence);
        Assert.Equal(category, row.CategoryNodeId);
        Assert.Equal(Now, row.AllocationDecidedAtUtc);
        Assert.Equal(2, row.AllocationVersion);
        Assert.False(row.TryUpdateAutomaticConfidence(0.96m));
        Assert.Equal(2, row.AllocationVersion);
    }

    [Fact]
    public void A_confidence_only_update_never_touches_a_manual_allocation()
    {
        var row = Create();
        row.AllocateManually(Guid.NewGuid(), Now);

        Assert.False(row.TryUpdateAutomaticConfidence(0.96m));
        Assert.Null(row.AutomaticConfidence);
    }

    [Fact]
    public void Creation_sets_the_keys()
    {
        var row = Create();

        Assert.Equal("WOOLWORTHS ALTONA", row.DescriptionKey);
        Assert.Equal("WOOLWORTHS", row.MerchantKey);
        Assert.Equal(Clutch.API.Domain.Categorisation.MerchantRules.Current.Version, row.MerchantRulesVersion);
    }

    private static Transaction Create()
    {
        Assert.True(Transaction.TryCreate(
            Guid.NewGuid(), new DateOnly(2026, 12, 1), "Woolworths  Altona", 5m,
            TransactionDirection.Outgoing, null, 1, Now, out var row));
        return row!;
    }
}
