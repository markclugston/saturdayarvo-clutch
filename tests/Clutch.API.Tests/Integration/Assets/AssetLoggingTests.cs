using System.Collections.Concurrent;
using System.Diagnostics.Metrics;
using System.Net;
using Clutch.API.Tests.Integration.Accounts;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using static Clutch.API.Tests.Integration.Assets.AssetTestSupport;

namespace Clutch.API.Tests.Integration.Assets;

[Collection(SqlServerCollection.Name)]
public sealed class AssetLoggingTests(SqlServerFixture fixture)
{
    // 050: the list reads account money, and a refused name is an "invalid" save.
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Listing_savings_and_refusing_names_log_no_amounts_or_names()
    {
        var provider = new CapturingLoggerProvider();
        using var factory = fixture.Factory.WithWebHostBuilder(builder =>
            builder.ConfigureServices(services => services.AddSingleton<ILoggerProvider>(provider)));
        using var client = await SignedInClientAsync(factory);
        var accountId = await Mortgages.MortgageTestSupport.CreateAccountAsync(client);
        await Mortgages.MortgageTestSupport.SeedTransactionAsync(
            fixture, accountId, new DateOnly(2026, 1, 3), 7654321.09m);
        await CreateAsync(client, Body("Quokka Manor"));
        var outcomes = new ConcurrentQueue<string>();
        using var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, meterListener) =>
        {
            if (instrument.Name == "clutch.asset.save.outcomes")
            {
                meterListener.EnableMeasurementEvents(instrument);
            }
        };
        listener.SetMeasurementEventCallback<long>((_, _, tags, _) =>
            outcomes.Enqueue((string)tags.ToArray().Single(tag => tag.Key == "outcome").Value!));
        listener.Start();

        await FullListAsync(client);
        using var duplicate = await SendAsync(client, HttpMethod.Post, "/api/assets", Body("QUOKKA manor"));
        using var reserved = await SendAsync(client, HttpMethod.Post, "/api/assets", Body("Savings"));

        Assert.Equal(HttpStatusCode.BadRequest, duplicate.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, reserved.StatusCode);
        Assert.Equal(["invalid", "invalid"], outcomes);
        Assert.All(provider.Entries, entry =>
        {
            Assert.DoesNotContain("Quokka", entry.Text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("7654321", entry.Text);
        });
    }

    // 053, 057: income and expense descriptions are user data.
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Saving_and_refusing_cash_flow_rules_logs_no_descriptions()
    {
        var provider = new CapturingLoggerProvider();
        using var factory = fixture.Factory.WithWebHostBuilder(builder =>
            builder.ConfigureServices(services => services.AddSingleton<ILoggerProvider>(provider)));
        using var client = await SignedInClientAsync(factory);
        var created = await CreateAsync(client, Body());
        var accountId = await Mortgages.MortgageTestSupport.CreateAccountAsync(client);
        var costsId = await Mortgages.MortgageTestSupport.CreateAccountAsync(client, "Costs");
        var saved = await SaveRulesAsync(client, created, [Income(accountId, "Wombat rent")], [Expense(costsId, "Bandicoot fuel")]);
        var lease = await LeaseAsync(client, created.Id);
        var outcomes = new ConcurrentQueue<string>();
        using var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, meterListener) =>
        {
            if (instrument.Name == "clutch.asset.save.outcomes")
            {
                meterListener.EnableMeasurementEvents(instrument);
            }
        };
        listener.SetMeasurementEventCallback<long>((_, _, tags, _) =>
            outcomes.Enqueue((string)tags.ToArray().Single(tag => tag.Key == "outcome").Value!));
        listener.Start();

        using var invalid = await SaveAsync(client, created.Id, RulesBody(
            saved, lease.EditId, [Income(accountId, "Numbat", "NUMBAT")]));
        using var unknown = await SaveAsync(client, created.Id, RulesBody(
            saved, lease.EditId, [Income(Guid.NewGuid(), "Quokka")]));

        using var invalidExpense = await SaveAsync(client, created.Id, RulesBody(
            saved, lease.EditId, null, [Expense(accountId, "Potoroo", "POTOROO")]));

        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, unknown.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidExpense.StatusCode);
        // A refused rule is measured as an invalid save, whichever check refused it.
        Assert.Equal(["invalid", "invalid", "invalid"], outcomes);
        Assert.Contains(provider.Entries, entry => entry.Text.Contains(created.Id.ToString()));
        Assert.All(provider.Entries, entry =>
        {
            Assert.DoesNotContain("Wombat", entry.Text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("Numbat", entry.Text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("Quokka", entry.Text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("Bandicoot", entry.Text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("Potoroo", entry.Text, StringComparison.OrdinalIgnoreCase);
        });
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Logs_carry_asset_ids_and_never_names_descriptions_or_values()
    {
        var provider = new CapturingLoggerProvider();
        using var factory = fixture.Factory.WithWebHostBuilder(builder =>
            builder.ConfigureServices(services => services.AddSingleton<ILoggerProvider>(provider)));
        using var client = await SignedInClientAsync(factory);

        // Distinctive text and numbers so any leak is unmistakable.
        const decimal value = 7654321.09m;
        var created = await CreateAsync(client, Body("Quokka Manor", "Wombat description", valuations: [Valuation(value)]));
        using var invalid = await SendAsync(client, HttpMethod.Post, "/api/assets", Body(
            "Quokka Manor", new string('w', 501), valuations: [Valuation(value)]));
        var lease = await LeaseAsync(client, created.Id);
        using var blocked = await AcquireAsync(client, created.Id);
        using var refusedDelete = await DeleteAsync(client, created.Id);
        (await StatusAsync(client, created.Id, lease.EditId)).ToString();
        using var save = await SaveAsync(client, created.Id, Body(
            "Numbat Lodge",
            "Wombat description",
            valuations: [Valuation(created.Valuations[0]), Valuation(8765432.1m, "2026-02-01")],
            editId: lease.EditId));
        var second = await LeaseAsync(client, created.Id);
        using var end = await EndAsync(client, created.Id, second.EditId);
        using var stale = await SaveAsync(client, created.Id, Body("Numbat Lodge", editId: second.EditId));
        var third = await LeaseAsync(client, created.Id);
        using var release = await ReleaseAsync(client, created.Id, third.EditId);
        using var delete = await DeleteAsync(client, created.Id);

        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, refusedDelete.StatusCode);
        Assert.Equal(HttpStatusCode.OK, save.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, end.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, release.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);

        var assetLogs = provider.Entries
            .Where(entry => entry.Category.StartsWith("Clutch.API.Application.Assets", StringComparison.Ordinal))
            .ToList();
        Assert.True(assetLogs.Count >= 8);
        Assert.All(assetLogs, entry => Assert.DoesNotContain("@example.test", entry.Text));
        Assert.Contains(assetLogs, entry => entry.Text.Contains(created.Id.ToString()));
        Assert.All(provider.Entries, entry =>
        {
            Assert.DoesNotContain("Quokka", entry.Text);
            Assert.DoesNotContain("Numbat", entry.Text);
            Assert.DoesNotContain("Wombat", entry.Text);
            Assert.DoesNotContain("7654321", entry.Text);
            Assert.DoesNotContain("8765432", entry.Text);
        });
    }
}
