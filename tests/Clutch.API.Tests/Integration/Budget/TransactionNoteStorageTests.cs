using Clutch.API.Domain.Budget;
using Clutch.API.Infrastructure.Persistence;
using Clutch.API.Tests.Integration.Accounts;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Clutch.API.Tests.Integration.Budget.BudgetTestSupport;
using static Clutch.API.Tests.Integration.Mortgages.MortgageTestSupport;

namespace Clutch.API.Tests.Integration.Budget;

// 077 data-model.md: the indexes and checks the database itself enforces.
[Collection(SqlServerCollection.Name)]
public sealed class TransactionNoteStorageTests(SqlServerFixture fixture)
{
    private static readonly DateOnly November = new(2026, 11, 14);

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task One_note_per_owner_coverage_and_key()
    {
        var (owner, transactionId) = await SeedAsync("BUNNINGS ALTONA");
        var (otherOwner, otherId) = await SeedAsync("BUNNINGS ALTONA");

        await AddAsync(owner, transactionId, TransactionNoteCoverage.Description);
        await AddAsync(owner, transactionId, TransactionNoteCoverage.Merchant);
        await AddAsync(otherOwner, otherId, TransactionNoteCoverage.Description);

        var duplicate = await Assert.ThrowsAsync<DbUpdateException>(
            () => AddAsync(owner, transactionId, TransactionNoteCoverage.Description));
        Assert.Contains(Assert.IsType<SqlException>(duplicate.InnerException).Number, new[] { 2601, 2627 });
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_transaction_id_is_held_by_a_transaction_note_and_no_other()
    {
        var (owner, transactionId) = await SeedAsync("BUNNINGS ALTONA");
        var id = await AddAsync(owner, transactionId, TransactionNoteCoverage.Description);
        var (blankOwner, blankId) = await SeedAsync("Blank", descriptionKey: string.Empty);
        var own = await AddAsync(blankOwner, blankId, TransactionNoteCoverage.Transaction);

        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Guid? linked = transactionId;
        Guid? none = null;

        await Assert.ThrowsAsync<SqlException>(() => db.TransactionNotes.Where(note => note.Id == id)
            .ExecuteUpdateAsync(setters => setters.SetProperty(note => note.TransactionId, linked)));
        await Assert.ThrowsAsync<SqlException>(() => db.TransactionNotes.Where(note => note.Id == own)
            .ExecuteUpdateAsync(setters => setters.SetProperty(note => note.TransactionId, none)));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Deleting_a_transaction_removes_only_its_transaction_note()
    {
        var (owner, keyedId) = await SeedAsync("BUNNINGS ALTONA");
        var description = await AddAsync(owner, keyedId, TransactionNoteCoverage.Description);
        var merchant = await AddAsync(owner, keyedId, TransactionNoteCoverage.Merchant);
        var (blankOwner, blankId) = await SeedAsync("Blank", descriptionKey: string.Empty);
        var own = await AddAsync(blankOwner, blankId, TransactionNoteCoverage.Transaction);

        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Transactions.Where(row => row.Id == keyedId || row.Id == blankId).ExecuteDeleteAsync();

        var kept = await db.TransactionNotes
            .Where(note => note.Id == description || note.Id == merchant || note.Id == own)
            .Select(note => note.Id)
            .ToListAsync();
        Assert.Equal(new[] { description, merchant }.Order(), kept.Order());
    }

    private async Task<(string Owner, Guid TransactionId)> SeedAsync(string description, string? descriptionKey = null)
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var accountId = await CreateAccountAsync(client, "Everyday");
        var id = await BudgetTestSupport.SeedAsync(fixture, accountId, November, 1m, description);
        if (descriptionKey is not null)
        {
            await SetKeysAsync(fixture, id, descriptionKey, null);
        }

        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var owner = await db.Accounts.Where(account => account.Id == accountId).Select(account => account.OwnerUserId).SingleAsync();
        return (owner!, id);
    }

    private async Task<Guid> AddAsync(string owner, Guid transactionId, TransactionNoteCoverage coverage)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var transaction = await db.Transactions.AsNoTracking().SingleAsync(row => row.Id == transactionId);
        var note = new TransactionNote(owner, coverage, transaction, "a", DateTimeOffset.UtcNow);
        db.TransactionNotes.Add(note);
        await db.SaveChangesAsync();
        return note.Id;
    }
}
