using Clutch.API.Domain.Budget;
using Clutch.API.Domain.Transactions;
using static Clutch.API.Domain.Budget.TransactionNoteCoverage;

namespace Clutch.API.Tests.Unit.Budget;

public sealed class TransactionNoteTests
{
    private static readonly DateTimeOffset Created = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);

    public static TheoryData<string?, string?, TransactionNoteCoverage[]> Offers() => new()
    {
        { null, null, [] },
        { null, "BUNNINGS", [] },
        { "", null, [TransactionNoteCoverage.Transaction] },
        { "", "BUNNINGS", [TransactionNoteCoverage.Transaction] },
        { "SHRI DURGA ALTONA", null, [Description] },
        { "BUNNINGS ALTONA", "BUNNINGS", [Description, Merchant] },
    };

    [Theory]
    [MemberData(nameof(Offers))]
    public void Offers_the_coverages_the_keys_allow(
        string? descriptionKey,
        string? merchantKey,
        TransactionNoteCoverage[] offered)
    {
        Assert.Equal(offered, TransactionNote.CoveragesFor(descriptionKey, merchantKey));
    }

    [Fact]
    public void A_note_takes_its_key_from_the_coverage_at_version_1()
    {
        var transaction = Keyed("BUNNINGS ALTONA", "BUNNINGS");

        var description = new TransactionNote("owner", Description, transaction, "a", Created);
        var merchant = new TransactionNote("owner", Merchant, transaction, "b", Created);

        Assert.Equal(("BUNNINGS ALTONA", (Guid?)null, 1), (description.Key, description.TransactionId, description.Version));
        Assert.Equal(("BUNNINGS", (Guid?)null), (merchant.Key, merchant.TransactionId));
        Assert.Equal(("owner", "b", Created, Created), (merchant.OwnerUserId, merchant.Text, merchant.CreatedAtUtc, merchant.UpdatedAtUtc));
    }

    [Fact]
    public void A_this_transaction_note_is_keyed_by_its_transaction()
    {
        var transaction = Keyed("", null);

        var note = new TransactionNote("owner", TransactionNoteCoverage.Transaction, transaction, "a", Created);

        Assert.Equal((transaction.Id.ToString("D"), (Guid?)transaction.Id), (note.Key, note.TransactionId));
    }

    [Theory]
    [InlineData("", null, Description)]
    [InlineData("A", null, Merchant)]
    [InlineData("A", null, TransactionNoteCoverage.Transaction)]
    [InlineData(null, null, Description)]
    public void A_coverage_not_offered_is_refused(string? descriptionKey, string? merchantKey, TransactionNoteCoverage coverage)
    {
        var transaction = Keyed(descriptionKey, merchantKey);

        Assert.Throws<ArgumentException>(() => new TransactionNote("owner", coverage, transaction, "a", Created));
    }

    [Fact]
    public void An_edit_raises_the_version_and_keeps_the_coverage()
    {
        var note = new TransactionNote("owner", Merchant, Keyed("BUNNINGS ALTONA", "BUNNINGS"), "a", Created);

        note.Change("new", Created.AddDays(1));

        Assert.Equal(("new", 2, Merchant, "BUNNINGS"), (note.Text, note.Version, note.Coverage, note.Key));
        Assert.Equal((Created, Created.AddDays(1)), (note.CreatedAtUtc, note.UpdatedAtUtc));
    }

    private static Domain.Transactions.Transaction Keyed(string? descriptionKey, string? merchantKey)
    {
        Assert.True(Domain.Transactions.Transaction.TryCreate(
            Guid.NewGuid(), new DateOnly(2026, 12, 1), "Seeded", 1m, TransactionDirection.Outgoing, null, 1, Created, out var transaction));
        if (descriptionKey is null)
        {
            // A row from before keys were stored has none.
            typeof(Domain.Transactions.Transaction).GetProperty("DescriptionKey")!.SetValue(transaction, null);
            typeof(Domain.Transactions.Transaction).GetProperty("MerchantKey")!.SetValue(transaction, merchantKey);
        }
        else
        {
            transaction!.SetKeys(descriptionKey, merchantKey, 1);
        }

        return transaction!;
    }
}
