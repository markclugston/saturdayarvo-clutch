namespace Clutch.API.Domain.Budget;

/// <summary>One category's monthly budget, the same for every month. Ownership is the category's; there is no currency.</summary>
public sealed class CategoryBudget
{
    private CategoryBudget()
    {
    }

    public CategoryBudget(Guid categoryNodeId, decimal amount, DateTimeOffset updatedAtUtc)
    {
        Id = Guid.NewGuid();
        CategoryNodeId = categoryNodeId;
        Amount = amount;
        UpdatedAtUtc = updatedAtUtc;
    }

    public Guid Id { get; private set; }

    public Guid CategoryNodeId { get; private set; }

    public decimal Amount { get; private set; }

    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public void Change(decimal amount, DateTimeOffset updatedAtUtc)
    {
        Amount = amount;
        UpdatedAtUtc = updatedAtUtc;
    }
}
