using System.Collections.Concurrent;
using System.Diagnostics.Metrics;
using System.Net;
using System.Net.Http.Json;
using Clutch.API.Tests.Integration.Accounts;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using static Clutch.API.Tests.Integration.Budget.BudgetTestSupport;
using static Clutch.API.Tests.Integration.Mortgages.MortgageTestSupport;
using CapturingLoggerProvider = Clutch.API.Tests.Integration.Assets.AssetTestSupport.CapturingLoggerProvider;

namespace Clutch.API.Tests.Integration.Budget;

// 077 contracts/transaction-notes-api.md.
[Collection(SqlServerCollection.Name)]
public sealed class TransactionNoteEndpointTests(SqlServerFixture fixture)
{
    private const string Reload = "This note was changed elsewhere";
    private static readonly DateOnly November = new(2026, 11, 14);
    private static readonly string TooLong = new('a', 501);

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Requires_authentication_and_a_csrf_token()
    {
        using var anonymous = CreateClient(fixture.Factory);
        using var client = await SignedInClientAsync(fixture.Factory);
        var body = new { transactionId = Guid.NewGuid(), coverage = "Description", text = "a" };

        using var post = await SendAsync(anonymous, HttpMethod.Post, "/api/budget-review/notes", body);
        using var put = await PutNoteAsync(anonymous, Guid.NewGuid(), "a", 1);
        using var forged = await SendAsync(client, HttpMethod.Post, "/api/budget-review/notes", body, withCsrf: false);

        Assert.Equal(HttpStatusCode.Unauthorized, post.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, put.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, forged.StatusCode);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Adds_edits_and_removes_a_note()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var id = await SeedOneAsync(client);

        using var added = await PostNoteAsync(client, id, "Merchant", "  Hardware  ");
        Assert.Equal(HttpStatusCode.Created, added.StatusCode);
        var note = (await added.Content.ReadFromJsonAsync<NoteDto>())!;
        Assert.Equal(("Merchant", "Hardware", 1), (note.Coverage, note.Text, note.Version));

        using var edited = await PutNoteAsync(client, note.Id, " Tools ", 1);
        Assert.Equal(HttpStatusCode.OK, edited.StatusCode);
        Assert.Equal(new NoteDto(note.Id, "Merchant", "Tools", 2), await edited.Content.ReadFromJsonAsync<NoteDto>());

        using var removed = await PutNoteAsync(client, note.Id, string.Empty, 2);
        Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);
        Assert.Empty((await ListedAsync(client)).Notes!);
    }

    [Theory]
    [Trait("Category", "SqlServer")]
    [InlineData(null, "Description", "a", "transactionId")]
    [InlineData("not-a-guid", "Description", "a", "transactionId")]
    [InlineData("seeded", null, "a", "coverage")]
    [InlineData("seeded", "Everything", "a", "coverage")]
    [InlineData("seeded", "1", "a", "coverage")]
    [InlineData("seeded", "Transaction", "a", "coverage")]
    [InlineData("seeded", "Description", null, "text")]
    [InlineData("seeded", "Description", "   ", "text")]
    [InlineData("seeded", "Description", "long", "text")]
    public async Task An_invalid_add_names_its_field(string? transaction, string? coverage, string? text, string field)
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var id = await SeedOneAsync(client);

        using var response = await PostNoteAsync(
            client, transaction == "seeded" ? id.ToString() : transaction, coverage, text == "long" ? TooLong : text);

        await AssertFieldAsync(response, field);
        Assert.Empty((await ListedAsync(client)).Notes!);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_value_of_the_wrong_type_names_its_field()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var id = await SeedOneAsync(client);
        var note = await AddNoteAsync(client, id, "Description", "a");

        using var transactionId = await PostNoteAsync(client, 5, "Description", "a");
        using var coverage = await PostNoteAsync(client, id, true, "a");
        using var text = await PostNoteAsync(client, id, "Description", 5);
        using var editText = await PutNoteAsync(client, note.Id, 5, 1);
        using var version = await PutNoteAsync(client, note.Id, "b", "1");

        await AssertFieldAsync(transactionId, "transactionId");
        await AssertFieldAsync(coverage, "coverage");
        await AssertFieldAsync(text, "text");
        await AssertFieldAsync(editText, "text");
        await AssertFieldAsync(version, "version");
    }

    [Theory]
    [Trait("Category", "SqlServer")]
    [InlineData(null, 1, "text")]
    [InlineData("long", 1, "text")]
    [InlineData("b", null, "version")]
    [InlineData("b", 0, "version")]
    public async Task An_invalid_edit_names_its_field(string? text, int? version, string field)
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var note = await AddNoteAsync(client, await SeedOneAsync(client), "Description", "a");

        using var response = await PutNoteAsync(client, note.Id, text == "long" ? TooLong : text, version);

        await AssertFieldAsync(response, field);
        Assert.Equal("a", Assert.Single((await ListedAsync(client)).Notes!).Text);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_duplicate_add_a_stale_version_and_a_removed_note_conflict()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var id = await SeedOneAsync(client);
        var note = await AddNoteAsync(client, id, "Description", "a");

        using var duplicate = await PostNoteAsync(client, id, "Description", "b");
        using var stale = await PutNoteAsync(client, note.Id, "b", 2);
        using var staleRemove = await PutNoteAsync(client, note.Id, string.Empty, 2);
        using var gone = await PutNoteAsync(client, Guid.NewGuid(), "b", 1);

        foreach (var response in new[] { duplicate, stale, staleRemove, gone })
        {
            await AssertConflictAsync(response);
        }

        Assert.Equal(("a", 1), (await ListedAsync(client)).Notes!.Select(item => (item.Text, item.Version)).Single());
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Another_users_transaction_is_not_found_and_their_note_conflicts()
    {
        using var owner = await SignedInClientAsync(fixture.Factory);
        using var other = await SignedInClientAsync(fixture.Factory);
        var id = await SeedOneAsync(owner);
        var note = await AddNoteAsync(owner, id, "Description", "a");

        using var foreignAdd = await PostNoteAsync(other, id, "Merchant", "b");
        using var missing = await PostNoteAsync(other, Guid.NewGuid(), "Merchant", "b");
        using var foreignEdit = await PutNoteAsync(other, note.Id, "b", 1);
        using var foreignRemove = await PutNoteAsync(other, note.Id, string.Empty, 1);

        Assert.Equal(HttpStatusCode.NotFound, foreignAdd.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        await AssertConflictAsync(foreignEdit);
        await AssertConflictAsync(foreignRemove);
        Assert.Equal("a", Assert.Single((await ListedAsync(owner)).Notes!).Text);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task An_oversized_body_is_refused()
    {
        using var client = await SignedInClientAsync(fixture.Factory);

        using var response = await PostNoteAsync(client, Guid.NewGuid(), "Description", new string('a', 20_000));

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
    }

    // SEC-003: note text is financial data.
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Saves_are_counted_by_outcome_and_log_no_note_text()
    {
        var provider = new CapturingLoggerProvider();
        using var factory = fixture.Factory.WithWebHostBuilder(builder =>
            builder.ConfigureServices(services => services.AddSingleton<ILoggerProvider>(provider)));
        using var client = await SignedInClientAsync(factory);
        var id = await SeedOneAsync(client);
        var outcomes = new ConcurrentQueue<string>();
        using var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, meterListener) =>
        {
            if (instrument.Name == "clutch.budget_review.notes.outcomes")
            {
                meterListener.EnableMeasurementEvents(instrument);
            }
        };
        listener.SetMeasurementEventCallback<long>((_, _, tags, _) =>
            outcomes.Enqueue((string)tags.ToArray().Single(tag => tag.Key == "outcome").Value!));
        listener.Start();

        var note = await AddNoteAsync(client, id, "Description", "Quokka");
        using var duplicate = await PostNoteAsync(client, id, "Description", "Numbat");
        using var edit = await PutNoteAsync(client, note.Id, "Wombat", 1);
        using var tooLong = await PutNoteAsync(client, note.Id, "Potoroo" + TooLong, 2);
        using var remove = await PutNoteAsync(client, note.Id, string.Empty, 2);

        Assert.Equal(["added", "conflict", "edited", "removed"], outcomes);
        Assert.All(provider.Entries, entry =>
        {
            foreach (var text in new[] { "Quokka", "Numbat", "Wombat", "Potoroo" })
            {
                Assert.DoesNotContain(text, entry.Text, StringComparison.OrdinalIgnoreCase);
            }
        });
    }

    private async Task<Guid> SeedOneAsync(HttpClient client) =>
        await SeedAsync(fixture, await CreateAccountAsync(client, "Everyday"), November, 1m, "BUNNINGS ALTONA");

    private static async Task<TransactionDto> ListedAsync(HttpClient client) =>
        Assert.Single(await TransactionsAsync(client, "2026-11", "unallocated"));

    private static async Task AssertFieldAsync(HttpResponseMessage response, string field)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await ProblemAsync(response);
        Assert.Equal(field, Assert.Single(problem.Errors!).Key);
    }

    private static async Task AssertConflictAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problem = await ProblemAsync(response);
        Assert.Equal(Reload, problem.Title);
    }
}
