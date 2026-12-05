using System.Collections.Concurrent;
using System.Data.Common;
using System.Diagnostics.Metrics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using Clutch.API.Api.ProblemDetails;
using Clutch.API.Application.Imports;
using Clutch.API.Domain.Imports;
using Clutch.API.Domain.Shared;
using Clutch.API.Domain.Transactions;
using Clutch.API.Infrastructure.Imports;
using Clutch.API.Infrastructure.Persistence;
using Clutch.API.Tests.Integration.Accounts;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

namespace Clutch.API.Tests.Integration.Imports;

[Collection(SqlServerCollection.Name)]
public sealed class CsvFileConfigurationsTests(SqlServerFixture fixture)
{
    private const string SignedCsv = "Date,Description,Amount\n2025-01-15,Market,10.00";
    private const string BankwestCsv =
        "BSB,Number,Transaction Date,Narration,Cheque,Debit,Credit,Balance\n"
        + "x,x,15/01/2025,Market,,12.34,,100.00\n"
        + "x,x,16/01/2025,Salary,,,50.00,150.00";

    private static readonly Guid BankwestId = new("6f0d8c0e-2b1a-4c55-9d53-0a6b4f0b7a11");
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    // List

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_new_account_remembers_nothing_and_offers_Bankwest()
    {
        using var client = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(client, "New account");

        var response = await GetConfigurationsAsync(client, accountId);

        Assert.Null(response.RememberedConfigurationId);
        var bankwest = Assert.Single(response.Configurations, configuration => configuration.Id == BankwestId);
        Assert.Equal("Bankwest", bankwest.Name);
        Assert.True(bankwest.IsSystem);
        Assert.Equal(
            new ImportMapping(
                2,
                3,
                "dd/MM/yyyy",
                ImportAmountMode.SeparateIncomingOutgoing,
                IncomingAmountColumn: 6,
                OutgoingAmountColumn: 5,
                BalanceColumn: 7),
            bankwest.Mapping);
        var macquarie = Assert.Single(response.Configurations, configuration => configuration.Name == "Macquarie Bank");
        Assert.True(macquarie.IsSystem);
        Assert.Equal(
            new ImportMapping(
                0,
                1,
                "dd MMM yyyy",
                ImportAmountMode.SeparateIncomingOutgoing,
                IncomingAmountColumn: 8,
                OutgoingAmountColumn: 7,
                BalanceColumn: 9),
            macquarie.Mapping);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Configurations_list_system_first_then_own_names_ignoring_case_and_no_other_users()
    {
        using var owner = await CreateSignedInClientAsync();
        using var other = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(owner, "Listing");
        var otherAccountId = await CreateAccountAsync(other, "Other listing");
        await ImportNewAsync(owner, accountId, "gamma");
        await ImportNewAsync(owner, accountId, "Alpha", date: "2025-02-01");
        await ImportNewAsync(owner, accountId, "beta", date: "2025-03-01");
        await ImportNewAsync(other, otherAccountId, "Private");

        var response = await GetConfigurationsAsync(owner, accountId);

        Assert.Equal(
            ["Bankwest", "Macquarie Bank", "Alpha", "beta", "gamma"],
            response.Configurations.Select(configuration => configuration.Name));
        Assert.Equal([true, true, false, false, false], response.Configurations.Select(configuration => configuration.IsSystem));
        Assert.Equal(
            ["Bankwest", "Macquarie Bank", "Private"],
            (await GetConfigurationsAsync(other, otherAccountId)).Configurations.Select(configuration => configuration.Name));

        using var foreignAccount = await other.GetAsync($"/api/accounts/{accountId}/csv-file-configurations");
        Assert.Equal(HttpStatusCode.NotFound, foreignAccount.StatusCode);
        using var anonymous = CreateClient();
        using var unauthenticated = await anonymous.GetAsync($"/api/accounts/{accountId}/csv-file-configurations");
        Assert.Equal(HttpStatusCode.Unauthorized, unauthenticated.StatusCode);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task An_unreadable_configuration_is_listed_without_values_and_cannot_be_reviewed()
    {
        using var client = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(client, "Unreadable");
        var configurationId = await CsvFileConfigurationSeed.ForAccountAsync(fixture, accountId, Signed());
        await ExecuteSqlAsync(db => db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE CsvFileConfigurations SET SchemaVersion = {2} WHERE Id = {configurationId}"));

        var listed = Assert.Single(
            (await GetConfigurationsAsync(client, accountId)).Configurations,
            configuration => configuration.Id == configurationId);
        Assert.Null(listed.Mapping);

        using var response = await ReviewSavedAsync(client, accountId, configurationId, SignedCsv);
        await AssertProblemAsync(response, HttpStatusCode.Conflict, "CsvFileConfigurationUnreadable", "configurationId");
        await AssertNoImportAsync(accountId);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Listing_uses_one_database_read()
    {
        using var client = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(client, "Query account");
        var ownerUserId = await GetOwnerUserIdAsync(accountId);
        var interceptor = new CapturingCommandInterceptor();
        await using var db = CreateDbContext(interceptor);

        await CsvFileConfigurationSeed.ConfigurationService(db)
            .ListAsync(ownerUserId, accountId, CancellationToken.None);

        Assert.Single(interceptor.Commands);
    }

    // Review selection

    [Theory]
    [InlineData(null, null, null)]
    [InlineData("6f0d8c0e-2b1a-4c55-9d53-0a6b4f0b7a11", "Name", null)]
    [InlineData("6f0d8c0e-2b1a-4c55-9d53-0a6b4f0b7a11", null, "{}")]
    [InlineData("not-an-id", null, null)]
    [InlineData("00000000-0000-0000-0000-000000000000", null, null)]
    [Trait("Category", "SqlServer")]
    public async Task A_review_needs_exactly_one_well_formed_selection(
        string? configurationId,
        string? configurationName,
        string? mapping)
    {
        using var client = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(client, "Selection");

        using var response = await PostReviewAsync(
            client, accountId, SignedCsv, configurationId, configurationName, mapping);

        await AssertProblemAsync(response, HttpStatusCode.BadRequest, null, "configurationId");
        await AssertNoImportAsync(accountId);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Missing_and_other_users_configurations_are_equally_unavailable()
    {
        using var owner = await CreateSignedInClientAsync();
        using var other = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(owner, "Mine");
        var otherAccountId = await CreateAccountAsync(other, "Theirs");
        var theirs = await CsvFileConfigurationSeed.ForAccountAsync(fixture, otherAccountId, Signed());

        foreach (var configurationId in new[] { theirs, Guid.NewGuid() })
        {
            using var response = await ReviewSavedAsync(owner, accountId, configurationId, SignedCsv);
            await AssertProblemAsync(
                response, HttpStatusCode.Conflict, "CsvFileConfigurationUnavailable", "configurationId");
        }

        await AssertNoImportAsync(accountId);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_saved_configuration_that_does_not_fit_the_file_or_currency_reports_its_fields()
    {
        using var client = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(client, "Does not fit");

        using var narrow = await ReviewSavedAsync(client, accountId, BankwestId, SignedCsv);
        var errors = await AssertProblemAsync(
            narrow, HttpStatusCode.BadRequest, null, "incomingAmountColumn");
        Assert.Contains("outgoingAmountColumn", errors.Keys);
        Assert.Contains("balanceColumn", errors.Keys);

        await AssertNoImportAsync(accountId);
    }

    // Confirm with a saved configuration

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_Bankwest_file_imports_by_selecting_one_configuration_which_is_then_remembered()
    {
        using var client = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(client, "Bankwest account");

        using var response = await ReviewSavedAsync(client, accountId, BankwestId, BankwestCsv);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var review = (await response.Content.ReadFromJsonAsync<ReviewResponse>())!;
        Assert.Equal(["Outgoing", "Incoming"], review.Rows.Select(row => row.Direction));
        Assert.Null((await GetConfigurationsAsync(client, accountId)).RememberedConfigurationId);

        using var confirmation = await ConfirmAsync(client, review.Id);

        Assert.Equal(HttpStatusCode.OK, confirmation.StatusCode);
        using var body = JsonDocument.Parse(await confirmation.Content.ReadAsStringAsync());
        Assert.Equal(2, body.RootElement.GetProperty("importedCount").GetInt32());
        Assert.False(body.RootElement.TryGetProperty("configurationsSaved", out _));
        Assert.Equal(BankwestId, (await GetConfigurationsAsync(client, accountId)).RememberedConfigurationId);
        // Another sign-in sees the same remembered configuration.
        Assert.Equal(1, await CountAsync(db => db.Accounts.CountAsync(
            account => account.Id == accountId && account.CsvFileConfigurationId == BankwestId)));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task The_last_successful_import_decides_the_remembered_configuration()
    {
        using var client = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(client, "Changing");
        var first = await CsvFileConfigurationSeed.ForAccountAsync(fixture, accountId, Signed());
        var second = await CsvFileConfigurationSeed.ForAccountAsync(fixture, accountId, Signed());
        await ImportSavedAsync(client, accountId, first, "2025-01-15");
        Assert.Equal(first, (await GetConfigurationsAsync(client, accountId)).RememberedConfigurationId);

        using var cancelled = await ReviewSavedAsync(client, accountId, second, Csv("2025-01-16"));
        var review = (await cancelled.Content.ReadFromJsonAsync<ReviewResponse>())!;
        using var cancellation = await SendAsync(
            client, HttpMethod.Delete, $"/api/import-reviews/{review.Id}");
        Assert.Equal(HttpStatusCode.NoContent, cancellation.StatusCode);
        using var rejected = await ReviewSavedAsync(client, accountId, second, "Date\nbad");
        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
        Assert.Equal(first, (await GetConfigurationsAsync(client, accountId)).RememberedConfigurationId);

        await ImportSavedAsync(client, accountId, second, "2025-01-17");
        Assert.Equal(second, (await GetConfigurationsAsync(client, accountId)).RememberedConfigurationId);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_configuration_deleted_after_review_still_imports_and_is_not_remembered()
    {
        using var client = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(client, "Deleted after review");
        var remembered = await CsvFileConfigurationSeed.ForAccountAsync(fixture, accountId, Signed());
        await ImportSavedAsync(client, accountId, remembered, "2025-01-15");
        var configurationId = await CsvFileConfigurationSeed.ForAccountAsync(fixture, accountId, Signed());
        using var response = await ReviewSavedAsync(client, accountId, configurationId, Csv("2025-01-16"));
        var review = (await response.Content.ReadFromJsonAsync<ReviewResponse>())!;
        using var deletion = await DeleteConfigurationAsync(client, configurationId);
        Assert.Equal(HttpStatusCode.NoContent, deletion.StatusCode);

        using var confirmation = await ConfirmAsync(client, review.Id);

        Assert.Equal(HttpStatusCode.OK, confirmation.StatusCode);
        Assert.Null((await GetConfigurationsAsync(client, accountId)).RememberedConfigurationId);
        Assert.Equal(2, await CountAsync(db => db.Transactions.CountAsync(
            transaction => transaction.AccountId == accountId)));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Concurrent_deletion_and_confirmation_never_deadlock_or_remember_a_deleted_configuration()
    {
        for (var day = 1; day <= 5; day++)
        {
            // A new user each time keeps within the per-user import attempt limit.
            using var client = await CreateSignedInClientAsync();
            var accountId = await CreateAccountAsync(client, $"Delete race {day}");
            var configurationId = await CsvFileConfigurationSeed.ForAccountAsync(fixture, accountId, Signed());
            await ImportSavedAsync(client, accountId, configurationId, $"2025-01-0{day}");
            using var response = await ReviewSavedAsync(
                client, accountId, configurationId, Csv($"2025-02-0{day}"));
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            var review = (await response.Content.ReadFromJsonAsync<ReviewResponse>())!;
            var token = await GetCsrfTokenAsync(client);

            var results = await Task.WhenAll(
                SendAsync(client, HttpMethod.Post, $"/api/import-reviews/{review.Id}/confirm",
                    new { confirmPossibleDuplicates = false }, token),
                SendAsync(client, HttpMethod.Delete, $"/api/csv-file-configurations/{configurationId}", null, token));

            Assert.Equal(HttpStatusCode.OK, results[0].StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, results[1].StatusCode);
            Assert.Null((await GetConfigurationsAsync(client, accountId)).RememberedConfigurationId);
            foreach (var result in results)
            {
                result.Dispose();
            }
        }
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_review_staged_without_a_configuration_source_cannot_be_confirmed()
    {
        using var client = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(client, "Staged before upgrade");
        using var response = await ReviewSavedAsync(client, accountId, BankwestId, BankwestCsv);
        var review = (await response.Content.ReadFromJsonAsync<ReviewResponse>())!;
        await ExecuteSqlAsync(db => db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE ImportReviews SET CsvFileConfigurationId = NULL WHERE Id = {review.Id}"));

        using var confirmation = await ConfirmAsync(client, review.Id);

        await AssertProblemAsync(confirmation, HttpStatusCode.Conflict, "ImportChanged", null);
        await AssertNoImportAsync(accountId);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Cancelling_a_review_keeps_the_configuration_saved_with_it_and_remembers_nothing()
    {
        using var client = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(client, "Cancellation account");
        using var response = await ReviewNewAsync(client, accountId, "  Kept  ", SignedCsv);
        var review = (await response.Content.ReadFromJsonAsync<ReviewResponse>())!;
        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var stored = await db.ImportReviews.AsNoTracking().SingleAsync(item => item.Id == review.Id);
            Assert.Equal(review.ConfigurationId, stored.CsvFileConfigurationId);
            Assert.Null(stored.NewCsvFileConfigurationName);
            Assert.Equal(Signed(), ImportMappingSerializer.Deserialize(
                stored.SchemaVersion!.Value, stored.MappingJson!));
        }

        using var cancellation = await SendAsync(
            client, HttpMethod.Delete, $"/api/import-reviews/{review.Id}");

        Assert.Equal(HttpStatusCode.NoContent, cancellation.StatusCode);
        await AssertNoImportAsync(accountId);
        var listed = await GetConfigurationsAsync(client, accountId);
        Assert.Null(listed.RememberedConfigurationId);
        var saved = Assert.Single(listed.Configurations, configuration => !configuration.IsSystem);
        Assert.Equal(review.ConfigurationId, saved.Id);
        Assert.Equal("Kept", saved.Name);
    }

    // New configurations

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task New_configurations_are_saved_audited_remembered_and_usable_on_every_account()
    {
        using var client = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(client, "First");
        var secondAccountId = await CreateAccountAsync(client, "Second");
        var ownerUserId = await GetOwnerUserIdAsync(accountId);

        await ImportNewAsync(client, accountId, "  My Bank  ");

        var response = await GetConfigurationsAsync(client, accountId);
        var saved = Assert.Single(response.Configurations, configuration => !configuration.IsSystem);
        Assert.Equal("My Bank", saved.Name);
        Assert.Equal(Signed(), saved.Mapping);
        Assert.Equal(saved.Id, response.RememberedConfigurationId);
        var second = await GetConfigurationsAsync(client, secondAccountId);
        Assert.Null(second.RememberedConfigurationId);
        Assert.Contains(second.Configurations, configuration => configuration.Id == saved.Id);
        await ImportSavedAsync(client, secondAccountId, saved.Id, "2025-01-15");

        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var audit = await db.Audits.SingleAsync(item =>
            item.EventCode == "CsvFileConfigurationCreated" && item.ActingUserId == ownerUserId);
        Assert.Contains(saved.Id.ToString(), audit.Description, StringComparison.Ordinal);
        Assert.Contains("My Bank", audit.Description, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Saving_changed_values_under_a_new_name_leaves_the_original_unchanged()
    {
        using var client = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(client, "Prefilled");
        await ImportNewAsync(client, accountId, "Original");
        var original = Assert.Single(
            (await GetConfigurationsAsync(client, accountId)).Configurations, configuration => !configuration.IsSystem);
        var changed = Signed() with { IncomingSign = IncomingSign.Negative };

        await ImportNewAsync(client, accountId, "Changed", changed, "2025-02-01");

        var response = await GetConfigurationsAsync(client, accountId);
        Assert.Equal(Signed(), response.Configurations.Single(configuration => configuration.Id == original.Id).Mapping);
        var added = response.Configurations.Single(configuration => configuration.Name == "Changed");
        Assert.Equal(changed, added.Mapping);
        Assert.Equal(added.Id, response.RememberedConfigurationId);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Different_users_may_use_the_same_name()
    {
        using var first = await CreateSignedInClientAsync();
        using var second = await CreateSignedInClientAsync();
        var firstAccount = await CreateAccountAsync(first, "First user");
        var secondAccount = await CreateAccountAsync(second, "Second user");

        await ImportNewAsync(first, firstAccount, "Shared Name");
        await ImportNewAsync(second, secondAccount, "Shared Name");

        var firstConfiguration = Assert.Single(
            (await GetConfigurationsAsync(first, firstAccount)).Configurations, configuration => !configuration.IsSystem);
        var secondConfiguration = Assert.Single(
            (await GetConfigurationsAsync(second, secondAccount)).Configurations, configuration => !configuration.IsSystem);
        Assert.NotEqual(firstConfiguration.Id, secondConfiguration.Id);
    }

    [Theory]
    [InlineData("my bank")]
    [InlineData("  MY BANK ")]
    [InlineData("bankwest")]
    [InlineData(" Bankwest ")]
    [Trait("Category", "SqlServer")]
    public async Task A_name_already_visible_is_rejected(string name)
    {
        using var client = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(client, "Duplicates");
        await ImportNewAsync(client, accountId, "My Bank");

        using var response = await ReviewNewAsync(client, accountId, name, Csv("2025-02-01"));

        await AssertProblemAsync(
            response, HttpStatusCode.Conflict, "CsvFileConfigurationNameTaken", "configurationName");
        Assert.Null(await ActiveImportAsync(accountId));
        Assert.Equal(1, await CountUserConfigurationsAsync(accountId));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    [InlineData("Account number 12345678")]
    [InlineData("4111 1111 1111 1111")]
    [InlineData("12345678901234567890123456789012345678901234567890123456789012345678901234567890123456789012345678901")]
    [Trait("Category", "SqlServer")]
    public async Task An_unusable_name_is_rejected(string? name)
    {
        using var client = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(client, "Names");

        using var response = await PostReviewAsync(
            client, accountId, SignedCsv, null, name, Json(Signed()));

        await AssertProblemAsync(response, HttpStatusCode.BadRequest, null, "configurationName");
        await AssertNoImportAsync(accountId);
        Assert.Equal(0, await CountUserConfigurationsAsync(accountId));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Every_failing_new_configuration_field_is_reported_together()
    {
        using var client = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(client, "Fields");

        using var response = await PostReviewAsync(
            client,
            accountId,
            SignedCsv,
            null,
            "bankwest",
            """{"descriptionColumn":1,"dateFormat":"nope","amountMode":"Signed","signedAmountColumn":1}""");

        var errors = await AssertProblemAsync(response, HttpStatusCode.BadRequest, null, "configurationName");
        Assert.Superset(
            new HashSet<string> { "dateColumn", "dateFormat", "incomingSign", "signedAmountColumn" },
            errors.Keys.ToHashSet());
        // The selection itself is complete: only its fields are at fault.
        Assert.DoesNotContain("configurationId", errors.Keys);
        await AssertNoImportAsync(accountId);
    }

    [Theory]
    [InlineData("Name", false, new[] { "configurationId", "mapping" })]
    [InlineData("bankwest", false, new[] { "configurationId", "configurationName", "mapping" })]
    [InlineData(null, true, new[] { "configurationId", "configurationName" })]
    [Trait("Category", "SqlServer")]
    public async Task A_new_configuration_without_a_name_or_values_also_identifies_the_selection(
        string? name,
        bool withMapping,
        string[] fields)
    {
        using var client = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(client, "Incomplete");

        using var response = await PostReviewAsync(
            client, accountId, SignedCsv, null, name, withMapping ? Json(Signed()) : null);

        var errors = await AssertProblemAsync(response, HttpStatusCode.BadRequest, null, "configurationId");
        Assert.Equal(fields, errors.Keys.Order(StringComparer.Ordinal));
        await AssertNothingSavedAsync(accountId);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("{")]
    [InlineData("null")]
    [Trait("Category", "SqlServer")]
    public async Task Unreadable_mapping_json_is_rejected(string? mapping)
    {
        using var client = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(client, "Unreadable mapping");

        using var response = await PostReviewAsync(
            client, accountId, SignedCsv, null, "Name", mapping);

        await AssertProblemAsync(response, HttpStatusCode.BadRequest, null, "mapping");
        await AssertNoImportAsync(accountId);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_column_beyond_the_header_is_reported_and_nothing_is_saved()
    {
        using var client = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(client, "Header");

        using var response = await PostReviewAsync(
            client, accountId, SignedCsv, null, "Beyond", Json(Signed() with { BalanceColumn = 9 }));

        await AssertProblemAsync(response, HttpStatusCode.BadRequest, null, "balanceColumn");
        await AssertNoImportAsync(accountId);
        await AssertNotSavedAsync(accountId, "Beyond");
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_review_staged_before_deployment_saves_its_new_configuration_on_confirmation()
    {
        using var client = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(client, "Staged new");
        var ownerUserId = await GetOwnerUserIdAsync(accountId);
        var reviewId = await StageBeforeDeploymentAsync(client, accountId, "Staged Bank", SignedCsv);
        Assert.Equal(0, await CountUserConfigurationsAsync(accountId));

        using var confirmation = await ConfirmAsync(client, reviewId);

        Assert.Equal(HttpStatusCode.OK, confirmation.StatusCode);
        var listed = await GetConfigurationsAsync(client, accountId);
        var saved = Assert.Single(listed.Configurations, configuration => !configuration.IsSystem);
        Assert.Equal("Staged Bank", saved.Name);
        Assert.Equal(Signed(), saved.Mapping);
        Assert.Equal(1, saved.Version);
        Assert.Equal(saved.Id, listed.RememberedConfigurationId);
        Assert.Equal(1, await CountAuditsAsync(ownerUserId, "CsvFileConfigurationCreated"));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_staged_name_taken_before_confirmation_saves_nothing_and_ends_the_review()
    {
        using var client = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(client, "Slow");
        var fastAccountId = await CreateAccountAsync(client, "Fast");
        var reviewId = await StageBeforeDeploymentAsync(client, accountId, "Contested", SignedCsv);
        await ImportNewAsync(client, fastAccountId, "contested");

        using var confirmation = await ConfirmAsync(client, reviewId);

        await AssertProblemAsync(
            confirmation, HttpStatusCode.Conflict, "CsvFileConfigurationNameTaken", "configurationName");
        await AssertNoImportAsync(accountId);
        Assert.Null((await GetConfigurationsAsync(client, accountId)).RememberedConfigurationId);
        Assert.Equal(1, await CountUserConfigurationsAsync(accountId));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Concurrent_confirmations_of_one_staged_name_save_it_once()
    {
        for (var attempt = 0; attempt < 3; attempt++)
        {
            using var client = await CreateSignedInClientAsync();
            var first = await CreateAccountAsync(client, $"Race first {attempt}");
            var second = await CreateAccountAsync(client, $"Race second {attempt}");
            var name = $"Race {attempt}";
            var firstReviewId = await StageBeforeDeploymentAsync(client, first, name, SignedCsv);
            var secondReviewId = await StageBeforeDeploymentAsync(client, second, name, SignedCsv);

            var results = await Task.WhenAll(
                ConfirmAsync(client, firstReviewId),
                ConfirmAsync(client, secondReviewId));

            Assert.Single(results, result => result.StatusCode == HttpStatusCode.OK);
            var loser = Assert.Single(results, result => result.StatusCode == HttpStatusCode.Conflict);
            await AssertProblemAsync(
                loser, HttpStatusCode.Conflict, "CsvFileConfigurationNameTaken", "configurationName");
            Assert.Equal(1, await CountUserConfigurationsAsync(first));
            foreach (var result in results)
            {
                result.Dispose();
            }
        }
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_failed_confirmation_saves_no_configuration_and_keeps_the_remembered_one()
    {
        using var client = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(client, "Failure account");
        await ImportNewAsync(client, accountId, "Kept");
        var kept = (await GetConfigurationsAsync(client, accountId)).RememberedConfigurationId;
        var reviewId = await StageBeforeDeploymentAsync(client, accountId, "Rolled back", Csv("2025-01-16"));
        var ownerUserId = await GetOwnerUserIdAsync(accountId);
        var interceptor = new FailWriteInterceptor("INTO [Transactions]");
        await using var db = CreateDbContext(interceptor);

        await Assert.ThrowsAnyAsync<Exception>(() => CsvFileConfigurationSeed
            .ConfirmService(db, new AllowImportAttempts())
            .ConfirmAsync(ownerUserId, reviewId, false, CancellationToken.None));

        Assert.True(interceptor.Triggered);
        Assert.Equal(kept, (await GetConfigurationsAsync(client, accountId)).RememberedConfigurationId);
        await AssertNotSavedAsync(accountId, "Rolled back");
        Assert.Equal(1, await CountAsync(context => context.Transactions.CountAsync(
            transaction => transaction.AccountId == accountId)));
        Assert.Equal(1, await CountAsync(context => context.Audits.CountAsync(
            audit => audit.EventCode == "CsvFileConfigurationCreated" && audit.ActingUserId == ownerUserId)));
        Assert.Null(await ActiveImportAsync(accountId));
    }

    // Delete

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Deleting_a_configuration_blanks_only_the_accounts_remembering_it_and_is_audited()
    {
        using var client = await CreateSignedInClientAsync();
        var first = await CreateAccountAsync(client, "Remembers first");
        var second = await CreateAccountAsync(client, "Remembers second");
        var unaffected = await CreateAccountAsync(client, "Remembers other");
        await ImportNewAsync(client, first, "Doomed");
        var doomed = (await GetConfigurationsAsync(client, first)).RememberedConfigurationId!.Value;
        await ImportSavedAsync(client, second, doomed, "2025-01-15");
        await ImportNewAsync(client, unaffected, "Survivor");
        var survivor = (await GetConfigurationsAsync(client, unaffected)).RememberedConfigurationId;
        var ownerUserId = await GetOwnerUserIdAsync(first);

        using var response = await DeleteConfigurationAsync(client, doomed);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        foreach (var accountId in new[] { first, second })
        {
            var configurations = await GetConfigurationsAsync(client, accountId);
            Assert.Null(configurations.RememberedConfigurationId);
            Assert.DoesNotContain(configurations.Configurations, configuration => configuration.Id == doomed);
            Assert.Equal(1, await CountAsync(db => db.Transactions.CountAsync(
                transaction => transaction.AccountId == accountId)));
        }

        Assert.Equal(survivor, (await GetConfigurationsAsync(client, unaffected)).RememberedConfigurationId);
        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var audit = await db.Audits.SingleAsync(item =>
                item.EventCode == "CsvFileConfigurationDeleted" && item.ActingUserId == ownerUserId);
            Assert.Contains(doomed.ToString(), audit.Description, StringComparison.Ordinal);
            Assert.Contains("Doomed", audit.Description, StringComparison.Ordinal);
        }

        using var again = await DeleteConfigurationAsync(client, doomed);
        await AssertProblemAsync(again, HttpStatusCode.NotFound, "CsvFileConfigurationUnavailable", null);
        using var reuse = await ReviewSavedAsync(client, first, doomed, Csv("2025-02-01"));
        await AssertProblemAsync(
            reuse, HttpStatusCode.Conflict, "CsvFileConfigurationUnavailable", "configurationId");
        await ImportNewAsync(client, first, "Doomed", date: "2025-03-01");
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_deleted_configurations_name_can_be_entered_again_in_any_case_and_spacing()
    {
        using var client = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(client, "Reused name");
        await ImportNewAsync(client, accountId, "My Bank");
        var deleted = (await GetConfigurationsAsync(client, accountId)).RememberedConfigurationId!.Value;
        using var deletion = await DeleteConfigurationAsync(client, deleted);
        Assert.Equal(HttpStatusCode.NoContent, deletion.StatusCode);

        await ImportNewAsync(client, accountId, "  MY BANK  ", date: "2025-02-01");

        var response = await GetConfigurationsAsync(client, accountId);
        var saved = Assert.Single(response.Configurations, configuration => !configuration.IsSystem);
        Assert.NotEqual(deleted, saved.Id);
        Assert.Equal("MY BANK", saved.Name);
        Assert.Equal(Signed(), saved.Mapping);
        Assert.Equal(saved.Id, response.RememberedConfigurationId);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task System_and_other_users_configurations_cannot_be_deleted()
    {
        using var owner = await CreateSignedInClientAsync();
        using var other = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(owner, "Owner");
        var otherAccountId = await CreateAccountAsync(other, "Intruder");
        var configurationId = await CsvFileConfigurationSeed.ForAccountAsync(fixture, accountId, Signed());
        await ImportSavedAsync(owner, accountId, configurationId, "2025-01-15");

        using var system = await DeleteConfigurationAsync(owner, BankwestId);
        await AssertProblemAsync(system, HttpStatusCode.Forbidden, "SystemCsvFileConfiguration", null);
        using var foreign = await DeleteConfigurationAsync(other, configurationId);
        await AssertProblemAsync(foreign, HttpStatusCode.NotFound, "CsvFileConfigurationUnavailable", null);
        using var missing = await DeleteConfigurationAsync(other, Guid.NewGuid());
        await AssertProblemAsync(missing, HttpStatusCode.NotFound, "CsvFileConfigurationUnavailable", null);

        Assert.Contains(
            (await GetConfigurationsAsync(other, otherAccountId)).Configurations,
            configuration => configuration.Id == BankwestId);
        Assert.Equal(configurationId, (await GetConfigurationsAsync(owner, accountId)).RememberedConfigurationId);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Deletion_requires_sign_in_and_an_anti_forgery_token()
    {
        using var client = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(client, "Forgery");
        var configurationId = await CsvFileConfigurationSeed.ForAccountAsync(fixture, accountId, Signed());

        using var forged = await client.DeleteAsync($"/api/csv-file-configurations/{configurationId}");
        Assert.Equal(HttpStatusCode.BadRequest, forged.StatusCode);
        using var anonymous = CreateClient();
        using var unauthenticated = await SendAsync(
            anonymous, HttpMethod.Delete, $"/api/csv-file-configurations/{configurationId}");
        Assert.Equal(HttpStatusCode.Unauthorized, unauthenticated.StatusCode);

        Assert.Equal(1, await CountUserConfigurationsAsync(accountId));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_failed_deletion_changes_nothing()
    {
        using var client = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(client, "Failed deletion");
        var configurationId = await CsvFileConfigurationSeed.ForAccountAsync(fixture, accountId, Signed());
        await ImportSavedAsync(client, accountId, configurationId, "2025-01-15");
        var ownerUserId = await GetOwnerUserIdAsync(accountId);
        var interceptor = new FailWriteInterceptor("INTO [Audit]");
        await using var db = CreateDbContext(interceptor);

        await Assert.ThrowsAnyAsync<Exception>(() => CsvFileConfigurationSeed.ConfigurationService(db)
            .DeleteAsync(ownerUserId, configurationId, CancellationToken.None));

        Assert.True(interceptor.Triggered);
        Assert.Equal(configurationId, (await GetConfigurationsAsync(client, accountId)).RememberedConfigurationId);
        Assert.Equal(0, await CountAsync(context => context.Audits.CountAsync(
            audit => audit.EventCode == "CsvFileConfigurationDeleted" && audit.ActingUserId == ownerUserId)));
    }

    // Saving a changed configuration with a review

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Changes_from_a_system_configuration_create_a_user_configuration_and_leave_it_unchanged()
    {
        using var client = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(client, "From system");
        var ownerUserId = await GetOwnerUserIdAsync(accountId);
        var bankwest = (await GetConfigurationsAsync(client, accountId)).Configurations
            .Single(configuration => configuration.Id == BankwestId);
        var changed = bankwest.Mapping! with { BalanceColumn = null };

        using var response = await SaveAsync(
            client, accountId, BankwestCsv, "  Bankwest Credit ", changed, BankwestId);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var review = (await response.Content.ReadFromJsonAsync<ReviewResponse>())!;
        Assert.NotEqual(BankwestId, review.ConfigurationId);
        var listed = (await GetConfigurationsAsync(client, accountId)).Configurations;
        var saved = listed.Single(configuration => configuration.Id == review.ConfigurationId);
        Assert.Equal("Bankwest Credit", saved.Name);
        Assert.False(saved.IsSystem);
        Assert.Equal(1, saved.Version);
        Assert.Equal(changed, saved.Mapping);
        Assert.Equal(bankwest, listed.Single(configuration => configuration.Id == BankwestId));
        Assert.Equal(review.ConfigurationId, await ReviewConfigurationAsync(review.Id));
        Assert.Equal(1, await CountAuditsAsync(ownerUserId, "CsvFileConfigurationCreated"));
        Assert.Equal(0, await CountAuditsAsync(ownerUserId, "CsvFileConfigurationUpdated"));
    }

    [Theory]
    [InlineData("Bankwest")]
    [InlineData(" bankWEST ")]
    [Trait("Category", "SqlServer")]
    public async Task A_changed_system_configuration_keeping_its_name_is_rejected(string name)
    {
        using var client = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(client, "Same name");
        var ownerUserId = await GetOwnerUserIdAsync(accountId);

        using var response = await SaveAsync(client, accountId, SignedCsv, name, Signed(), BankwestId);

        await AssertProblemAsync(
            response, HttpStatusCode.Conflict, "CsvFileConfigurationNameTaken", "configurationName");
        await AssertNothingSavedAsync(accountId);
        Assert.Equal(1, await CountAuditsAsync(ownerUserId, "CsvFileConfigurationNameTaken"));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Changes_from_a_user_configuration_update_it_in_place_for_every_account()
    {
        using var client = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(client, "Remembers");
        var otherAccountId = await CreateAccountAsync(client, "Edits");
        var ownerUserId = await GetOwnerUserIdAsync(accountId);
        await ImportNewAsync(client, accountId, "Original");
        var original = (await GetConfigurationsAsync(client, accountId)).Configurations
            .Single(configuration => !configuration.IsSystem);
        var changed = Signed() with { IncomingSign = IncomingSign.Negative };

        using var response = await SaveAsync(
            client, otherAccountId, SignedCsv, "Renamed", changed, original.Id, original.Version);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var review = (await response.Content.ReadFromJsonAsync<ReviewResponse>())!;
        Assert.Equal(original.Id, review.ConfigurationId);
        var listed = await GetConfigurationsAsync(client, accountId);
        Assert.Equal(original.Id, listed.RememberedConfigurationId);
        var updated = Assert.Single(listed.Configurations, configuration => !configuration.IsSystem);
        Assert.Equal(original.Id, updated.Id);
        Assert.Equal("Renamed", updated.Name);
        Assert.Equal(changed, updated.Mapping);
        Assert.Equal(2, updated.Version);
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var audit = await db.Audits.SingleAsync(item =>
            item.EventCode == "CsvFileConfigurationUpdated" && item.ActingUserId == ownerUserId);
        Assert.Equal(
            $"CSV file configuration {original.Id} named Renamed was updated. It was named Original.",
            audit.Description);
        Assert.Equal(1, await CountAuditsAsync(ownerUserId, "CsvFileConfigurationCreated"));
    }

    [Theory]
    [InlineData("original")]
    [InlineData("  Original  ")]
    [Trait("Category", "SqlServer")]
    public async Task A_user_configuration_may_keep_its_own_name(string name)
    {
        using var client = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(client, "Own name");
        var ownerUserId = await GetOwnerUserIdAsync(accountId);
        var configurationId = await SeedNamedAsync(client, accountId, "Original");

        using var response = await SaveAsync(
            client, accountId, SignedCsv, name, Signed() with { IncomingSign = IncomingSign.Negative },
            configurationId, 1);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var updated = await StoredAsync(configurationId);
        Assert.Equal(name.Trim(), updated.Name);
        Assert.Equal(2, updated.Version);
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var audit = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Audits.SingleAsync(item =>
            item.EventCode == "CsvFileConfigurationUpdated" && item.ActingUserId == ownerUserId);
        // The old name is recorded only when the name changed.
        Assert.Equal(
            name.Trim() != "Original",
            audit.Description.Contains("It was named", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("Original")]
    [InlineData(" Original ")]
    [Trait("Category", "SqlServer")]
    public async Task Saving_the_stored_name_and_values_writes_nothing(string name)
    {
        using var client = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(client, "No change");
        var ownerUserId = await GetOwnerUserIdAsync(accountId);
        var configurationId = await SeedNamedAsync(client, accountId, "Original");

        using var response = await SaveAsync(
            client, accountId, SignedCsv, name, Signed(), configurationId, 1);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var review = (await response.Content.ReadFromJsonAsync<ReviewResponse>())!;
        Assert.Equal(configurationId, review.ConfigurationId);
        Assert.Equal(1, (await StoredAsync(configurationId)).Version);
        Assert.Equal(0, await CountAuditsAsync(ownerUserId, "CsvFileConfigurationUpdated"));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task An_unreadable_user_configuration_can_be_replaced_with_readable_values()
    {
        using var client = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(client, "Repair");
        var configurationId = await SeedNamedAsync(client, accountId, "Broken");
        await ExecuteSqlAsync(db => db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE CsvFileConfigurations SET SchemaVersion = {2} WHERE Id = {configurationId}"));

        using var response = await SaveAsync(
            client, accountId, SignedCsv, "Broken", Signed(), configurationId, 1);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var listed = (await GetConfigurationsAsync(client, accountId)).Configurations
            .Single(configuration => configuration.Id == configurationId);
        Assert.Equal(Signed(), listed.Mapping);
        Assert.Equal(2, listed.Version);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_staged_review_keeps_its_values_when_its_configuration_is_updated()
    {
        using var client = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(client, "Staged first");
        var otherAccountId = await CreateAccountAsync(client, "Updated second");
        var configurationId = await SeedNamedAsync(client, accountId, "Shared");
        using var staged = await ReviewSavedAsync(client, accountId, configurationId, SignedCsv);
        var review = (await staged.Content.ReadFromJsonAsync<ReviewResponse>())!;

        using var update = await SaveAsync(
            client, otherAccountId, SignedCsv, "Shared",
            Signed() with { IncomingSign = IncomingSign.Negative }, configurationId, 1);
        Assert.Equal(HttpStatusCode.Created, update.StatusCode);
        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var stored = await db.ImportReviews.AsNoTracking().SingleAsync(item => item.Id == review.Id);
            Assert.Equal(Signed(), ImportMappingSerializer.Deserialize(
                stored.SchemaVersion!.Value, stored.MappingJson!));
        }

        using var confirmation = await ConfirmAsync(client, review.Id);

        Assert.Equal(HttpStatusCode.OK, confirmation.StatusCode);
        await using var verify = fixture.Factory.Services.CreateAsyncScope();
        var transaction = await verify.ServiceProvider.GetRequiredService<AppDbContext>().Transactions
            .SingleAsync(item => item.AccountId == accountId);
        Assert.Equal(TransactionDirection.Incoming, transaction.Direction);
        Assert.Equal(configurationId, (await GetConfigurationsAsync(client, accountId)).RememberedConfigurationId);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Concurrent_reviews_saving_one_new_name_save_it_once()
    {
        for (var attempt = 0; attempt < 3; attempt++)
        {
            using var client = await CreateSignedInClientAsync();
            var first = await CreateAccountAsync(client, $"Save race first {attempt}");
            var second = await CreateAccountAsync(client, $"Save race second {attempt}");

            var results = await Task.WhenAll(
                ReviewNewAsync(client, first, $"Save race {attempt}", SignedCsv),
                ReviewNewAsync(client, second, $"SAVE RACE {attempt}", SignedCsv));

            Assert.Single(results, result => result.StatusCode == HttpStatusCode.Created);
            var loser = Assert.Single(results, result => result.StatusCode == HttpStatusCode.Conflict);
            await AssertProblemAsync(
                loser, HttpStatusCode.Conflict, "CsvFileConfigurationNameTaken", "configurationName");
            Assert.Equal(1, await CountUserConfigurationsAsync(first));
            foreach (var result in results)
            {
                result.Dispose();
            }
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Category", "SqlServer")]
    public async Task A_name_taken_during_the_save_is_rejected_by_the_unique_index(bool update)
    {
        using var client = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(client, "Index race");
        var ownerUserId = await GetOwnerUserIdAsync(accountId);
        var existing = update ? await SeedNamedAsync(client, accountId, "Mine") : (Guid?)null;
        var interceptor = new BeforeWriteInterceptor(
            update ? "UPDATE [CsvFileConfigurations]" : "INSERT INTO [CsvFileConfigurations]",
            () => InsertConfigurationAsync(ownerUserId, "Contested"));

        var problem = await Assert.ThrowsAsync<ApiProblemException>(() => CreateReviewDirectlyAsync(
            interceptor, ownerUserId, accountId,
            Change(existing, update ? "1" : null, "Contested", Signed())));

        Assert.True(interceptor.Triggered);
        Assert.Equal(StatusCodes.Status409Conflict, problem.StatusCode);
        Assert.Equal(["CsvFileConfigurationNameTaken"], problem.Errors!["code"]);
        Assert.Equal(1, await CountAsync(db => db.CsvFileConfigurations.CountAsync(
            configuration => configuration.OwnerUserId == ownerUserId && configuration.Name == "Contested")));
        Assert.Equal(0, await CountAuditsAsync(ownerUserId, "CsvFileConfigurationCreated"));
        Assert.Equal(0, await CountAuditsAsync(ownerUserId, "CsvFileConfigurationUpdated"));
        Assert.Equal(1, await CountAuditsAsync(ownerUserId, "CsvFileConfigurationNameTaken"));
        await AssertNoImportAsync(accountId);
    }

    [Theory]
    [InlineData("UPDATE CsvFileConfigurations SET Version = Version + 1 WHERE Id = {0}")]
    [InlineData("DELETE FROM CsvFileConfigurations WHERE Id = {0}")]
    [Trait("Category", "SqlServer")]
    public async Task A_configuration_changed_or_deleted_during_the_save_is_rejected(string interference)
    {
        using var client = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(client, "Save conflict");
        var ownerUserId = await GetOwnerUserIdAsync(accountId);
        var configurationId = await SeedNamedAsync(client, accountId, "Contended");
        var interceptor = new BeforeWriteInterceptor(
            "UPDATE [CsvFileConfigurations]",
            async () =>
            {
                await using var other = CreateDbContext();
                await other.Database.ExecuteSqlRawAsync(interference, configurationId);
            });

        var problem = await Assert.ThrowsAsync<ApiProblemException>(() => CreateReviewDirectlyAsync(
            interceptor, ownerUserId, accountId, Change(configurationId, "1", "Mine now", Signed())));

        Assert.True(interceptor.Triggered);
        Assert.Equal(["CsvFileConfigurationChanged"], problem.Errors!["code"]);
        Assert.NotEmpty(problem.Errors["configurationId"]);
        await AssertNotSavedAsync(accountId, "Mine now");
        Assert.Equal(0, await CountAuditsAsync(ownerUserId, "CsvFileConfigurationUpdated"));
        await AssertNoImportAsync(accountId);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Concurrent_deletion_and_update_never_deadlock_and_the_configuration_ends_deleted()
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            using var client = await CreateSignedInClientAsync();
            var accountId = await CreateAccountAsync(client, $"Update delete race {attempt}");
            var configurationId = await SeedNamedAsync(client, accountId, "Racing");
            await ImportSavedAsync(client, accountId, configurationId, "2025-01-15");
            var token = await GetCsrfTokenAsync(client);

            var update = SaveAsync(
                client, accountId, Csv("2025-02-01"), "Racing 2", Signed(), configurationId, 1);
            var deletion = SendAsync(
                client, HttpMethod.Delete, $"/api/csv-file-configurations/{configurationId}", null, token);
            using var updated = await update;
            using var deleted = await deletion;

            Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
            Assert.True(
                updated.StatusCode is HttpStatusCode.Created or HttpStatusCode.Conflict,
                $"Unexpected status {updated.StatusCode}.");
            Assert.Equal(0, await CountUserConfigurationsAsync(accountId));
            Assert.Null((await GetConfigurationsAsync(client, accountId)).RememberedConfigurationId);
        }
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_configuration_updated_during_its_deletion_is_still_deleted_and_audited_once()
    {
        using var client = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(client, "Delete conflict");
        var ownerUserId = await GetOwnerUserIdAsync(accountId);
        var configurationId = await SeedNamedAsync(client, accountId, "Moving");
        var interceptor = new BeforeWriteInterceptor(
            "DELETE FROM [CsvFileConfigurations]",
            async () =>
            {
                await using var other = CreateDbContext();
                await other.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE CsvFileConfigurations SET Name = {"Moved"}, Version = Version + 1 WHERE Id = {configurationId}");
            });
        await using var db = CreateDbContext(interceptor);

        await CsvFileConfigurationSeed.ConfigurationService(db)
            .DeleteAsync(ownerUserId, configurationId, CancellationToken.None);

        Assert.True(interceptor.Triggered);
        Assert.Equal(0, await CountUserConfigurationsAsync(accountId));
        await using var verify = CreateDbContext();
        var audit = await verify.Audits.SingleAsync(item =>
            item.EventCode == "CsvFileConfigurationDeleted" && item.ActingUserId == ownerUserId);
        Assert.Contains("named Moved", audit.Description, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Category", "SqlServer")]
    public async Task A_lease_taken_during_creation_rolls_the_configuration_save_back(bool update)
    {
        using var client = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(client, "Lease taken");
        var ownerUserId = await GetOwnerUserIdAsync(accountId);
        var existing = update ? await SeedNamedAsync(client, accountId, "Before") : (Guid?)null;
        var interceptor = new BeforeWriteInterceptor(
            update ? "UPDATE [CsvFileConfigurations]" : "INSERT INTO [CsvFileConfigurations]",
            async () =>
            {
                await using var other = CreateDbContext();
                await other.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE Accounts SET ActiveImportId = {Guid.NewGuid()} WHERE Id = {accountId}");
            });

        var problem = await Assert.ThrowsAsync<ApiProblemException>(() => CreateReviewDirectlyAsync(
            interceptor, ownerUserId, accountId,
            Change(existing, update ? "1" : null, "After", Signed())));

        Assert.True(interceptor.Triggered);
        Assert.Equal(["ConcurrentImport"], problem.Errors!["code"]);
        await AssertNotSavedAsync(accountId, "After");
        if (existing is { } configurationId)
        {
            var stored = await StoredAsync(configurationId);
            Assert.Equal("Before", stored.Name);
            Assert.Equal(1, stored.Version);
        }

        Assert.Equal(0, await CountAuditsAsync(ownerUserId, "CsvFileConfigurationCreated"));
        Assert.Equal(0, await CountAuditsAsync(ownerUserId, "CsvFileConfigurationUpdated"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Category", "SqlServer")]
    public async Task A_failed_review_save_rolls_the_configuration_save_back(bool update)
    {
        using var client = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(client, "Review failed");
        var ownerUserId = await GetOwnerUserIdAsync(accountId);
        var existing = update ? await SeedNamedAsync(client, accountId, "Before") : (Guid?)null;
        var interceptor = new FailWriteInterceptor("INTO [ImportReviews]");
        await using var db = CreateDbContext(interceptor);

        await Assert.ThrowsAnyAsync<Exception>(() => CreateReviewAsync(
            db, ownerUserId, accountId, Change(existing, update ? "1" : null, "After", Signed())));

        Assert.True(interceptor.Triggered);
        await AssertNotSavedAsync(accountId, "After");
        Assert.Equal(update ? 1 : 0, await CountUserConfigurationsAsync(accountId));
        Assert.Equal(0, await CountAuditsAsync(ownerUserId, "CsvFileConfigurationCreated"));
        Assert.Equal(0, await CountAuditsAsync(ownerUserId, "CsvFileConfigurationUpdated"));
        await AssertNoImportAsync(accountId);
    }

    // Server validation of changed configurations

    [Theory]
    [InlineData("name taken", HttpStatusCode.Conflict, "CsvFileConfigurationNameTaken", "configurationName")]
    [InlineData("system name", HttpStatusCode.Conflict, "CsvFileConfigurationNameTaken", "configurationName")]
    [InlineData("stale version", HttpStatusCode.Conflict, "CsvFileConfigurationChanged", "configurationId")]
    [InlineData("missing", HttpStatusCode.Conflict, "CsvFileConfigurationUnavailable", "configurationId")]
    [InlineData("another user's", HttpStatusCode.Conflict, "CsvFileConfigurationUnavailable", "configurationId")]
    [InlineData("blank name", HttpStatusCode.BadRequest, null, "configurationName")]
    [InlineData("identifier name", HttpStatusCode.BadRequest, null, "configurationName")]
    [InlineData("long name", HttpStatusCode.BadRequest, null, "configurationName")]
    [InlineData("unreadable mapping", HttpStatusCode.BadRequest, null, "mapping")]
    [InlineData("column twice", HttpStatusCode.BadRequest, null, "descriptionColumn")]
    [InlineData("column beyond the file", HttpStatusCode.BadRequest, null, "balanceColumn")]
    [InlineData("direction identifier", HttpStatusCode.BadRequest, null, "incomingDirectionValue")]
    [InlineData("unreadable row", HttpStatusCode.BadRequest, null, "rowNumber")]
    [InlineData("empty file", HttpStatusCode.BadRequest, null, null)]
    [Trait("Category", "SqlServer")]
    public async Task A_rejected_change_identifies_its_field_and_saves_nothing(
        string failure,
        HttpStatusCode status,
        string? code,
        string? field)
    {
        using var client = await CreateSignedInClientAsync();
        using var stranger = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(client, "Rejected change");
        var strangerAccountId = await CreateAccountAsync(stranger, "Stranger");
        var ownerUserId = await GetOwnerUserIdAsync(accountId);
        var mine = await SeedNamedAsync(client, accountId, "Mine");
        await SeedNamedAsync(client, accountId, "Other");
        var theirs = await SeedNamedAsync(stranger, strangerAccountId, "Theirs");
        Guid? id = mine;
        var version = "1";
        var name = "Changed";
        var csv = SignedCsv;
        var mapping = Json(Signed() with { IncomingSign = IncomingSign.Negative });
        switch (failure)
        {
            case "name taken": name = " OTHER "; break;
            case "system name": name = "bankwest"; break;
            case "stale version": version = "2"; break;
            case "missing": id = Guid.NewGuid(); break;
            case "another user's": id = theirs; break;
            case "blank name": name = "   "; break;
            case "identifier name": name = "Card 4111 1111 1111 1111"; break;
            case "long name": name = new string('a', 101); break;
            case "unreadable mapping": mapping = "{"; break;
            case "column twice": mapping = Json(Signed() with { DescriptionColumn = 0 }); break;
            case "column beyond the file": mapping = Json(Signed() with { BalanceColumn = 9 }); break;
            case "direction identifier":
                mapping = Json(new ImportMapping(
                    0, 1, "yyyy-MM-dd", ImportAmountMode.AmountWithDirection,
                    AmountColumn: 2, DirectionColumn: 3,
                    IncomingDirectionValue: "4111111111111111", OutgoingDirectionValue: "DR"));
                break;
            case "unreadable row": csv = "Date,Description,Amount\nnot-a-date,Market,10.00"; break;
            case "empty file": csv = string.Empty; break;
        }

        using var response = await PostReviewAsync(
            client, accountId, csv, id.ToString(), name, mapping, version);

        var body = await response.Content.ReadAsStringAsync();
        Assert.Equal(status, response.StatusCode);
        Assert.DoesNotContain("Theirs", body, StringComparison.Ordinal);
        Assert.DoesNotContain("Exception", body, StringComparison.Ordinal);
        if (field is not null)
        {
            await AssertProblemAsync(response, status, code, field);
        }

        var stored = await StoredAsync(mine);
        Assert.Equal("Mine", stored.Name);
        Assert.Equal(1, stored.Version);
        Assert.Equal("Theirs", (await StoredAsync(theirs)).Name);
        Assert.Equal(2, await CountUserConfigurationsAsync(accountId));
        Assert.Equal(0, await CountAuditsAsync(ownerUserId, "CsvFileConfigurationUpdated"));
        await AssertNoImportAsync(accountId);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("1.5")]
    [InlineData(" 1")]
    [InlineData("99999999999999999999")]
    [Trait("Category", "SqlServer")]
    public async Task A_change_to_a_user_configuration_needs_a_well_formed_version(string? version)
    {
        using var client = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(client, "Version");
        var ownerUserId = await GetOwnerUserIdAsync(accountId);
        var configurationId = await SeedNamedAsync(client, accountId, "Mine");

        using var response = await PostReviewAsync(
            client, accountId, SignedCsv, configurationId.ToString(), "Changed", Json(Signed()), version);

        await AssertProblemAsync(response, HttpStatusCode.BadRequest, null, "configurationId");
        Assert.Equal("Mine", (await StoredAsync(configurationId)).Name);
        Assert.Equal(1, await CountAuditsAsync(ownerUserId, "InvalidMapping"));
        await AssertNoImportAsync(accountId);
    }

    [Theory]
    [InlineData(true, null, null, "1")]
    [InlineData(false, "Name", "{}", "1")]
    [InlineData(false, null, null, "1")]
    [InlineData(true, "Name", null, "1")]
    [InlineData(true, null, "{}", "1")]
    [Trait("Category", "SqlServer")]
    public async Task A_version_belongs_only_to_a_complete_change(
        bool withId,
        string? name,
        string? mapping,
        string version)
    {
        using var client = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(client, "Forms");
        var configurationId = await SeedNamedAsync(client, accountId, "Mine");

        using var response = await PostReviewAsync(
            client, accountId, SignedCsv, withId ? configurationId.ToString() : null, name, mapping, version);

        await AssertProblemAsync(response, HttpStatusCode.BadRequest, null, "configurationId");
        await AssertNoImportAsync(accountId);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Every_failing_field_of_a_change_is_reported_together()
    {
        using var client = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(client, "Together");
        var configurationId = await SeedNamedAsync(client, accountId, "Mine");
        await SeedNamedAsync(client, accountId, "Other");

        using var response = await PostReviewAsync(
            client, accountId, SignedCsv, configurationId.ToString(), "other",
            """{"descriptionColumn":1,"dateFormat":"nope","amountMode":"Signed","signedAmountColumn":1}""", "1");

        var errors = await AssertProblemAsync(response, HttpStatusCode.BadRequest, null, "configurationName");
        Assert.Superset(
            new HashSet<string> { "dateColumn", "dateFormat", "incomingSign", "signedAmountColumn" },
            errors.Keys.ToHashSet());
        await AssertNoImportAsync(accountId);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Saving_requires_a_file_sign_in_and_an_anti_forgery_token()
    {
        using var client = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(client, "Boundaries");

        using var noFile = ReviewForm(null, null, "Name", Json(Signed()), null);
        using var withoutFile = await PostAsync(client, accountId, noFile, await GetCsrfTokenAsync(client));
        Assert.Equal(HttpStatusCode.BadRequest, withoutFile.StatusCode);
        using var forgedForm = ReviewForm(SignedCsv, null, "Name", Json(Signed()), null);
        using var forged = await client.PostAsync($"/api/accounts/{accountId}/import-reviews", forgedForm);
        Assert.Equal(HttpStatusCode.BadRequest, forged.StatusCode);
        using var anonymous = CreateClient();
        using var anonymousForm = ReviewForm(SignedCsv, null, "Name", Json(Signed()), null);
        using var unauthenticated = await PostAsync(
            anonymous, accountId, anonymousForm, await GetCsrfTokenAsync(anonymous));
        Assert.Equal(HttpStatusCode.Unauthorized, unauthenticated.StatusCode);

        await AssertNothingSavedAsync(accountId);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Nothing_is_saved_while_another_import_is_active()
    {
        using var client = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(client, "Busy");
        using var first = await ReviewSavedAsync(client, accountId, BankwestId, BankwestCsv);
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        using var response = await ReviewNewAsync(client, accountId, "Blocked", SignedCsv);

        await AssertProblemAsync(response, HttpStatusCode.Conflict, "ConcurrentImport", null);
        await AssertNotSavedAsync(accountId, "Blocked");
    }

    // Server validation of the file

    [Theory]
    [InlineData("no file")]
    [InlineData("not multipart")]
    [InlineData("unreadable multipart")]
    [InlineData("cut off multipart")]
    [InlineData("empty file")]
    [InlineData("header only")]
    [InlineData("malformed CSV")]
    [InlineData("unsupported encoding")]
    [Trait("Category", "SqlServer")]
    public async Task A_rejected_file_is_identified_and_nothing_is_saved(string failure)
    {
        using var client = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(client, "Files");
        using HttpContent content = failure switch
        {
            "no file" => ReviewForm(null, null, "Name", Json(Signed()), null),
            "not multipart" => JsonContent.Create(new { configurationName = "Name" }),
            "unreadable multipart" => WithoutBoundary(),
            "cut off multipart" => CutOffMultipart(),
            "empty file" => FileForm([]),
            "header only" => FileForm("Date,Description,Amount\n"u8.ToArray()),
            "malformed CSV" => FileForm("Date,Description,Amount\n2025-01-15,Mar\"ket,10.00"u8.ToArray()),
            "unsupported encoding" => FileForm(
                [.. "Date,Description,Amount\n2025-01-15,Market "u8, 0xFF, .. ",10.00"u8]),
            _ => throw new ArgumentOutOfRangeException(nameof(failure)),
        };

        using var response = await PostAsync(client, accountId, content, await GetCsrfTokenAsync(client));

        var errors = await AssertProblemAsync(response, HttpStatusCode.BadRequest, null, "file");
        Assert.DoesNotContain("Exception", string.Join(' ', errors["file"]), StringComparison.Ordinal);
        Assert.DoesNotContain(
            "end of Stream", await response.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
        await AssertNothingSavedAsync(accountId);
    }

    // The in-memory test server has no body limit, so this one runs on Kestrel.
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_body_over_the_server_limit_is_identified_and_nothing_is_saved()
    {
        const int serverLimit = 64 * 1024;
        using var certificate = SelfSignedCertificate();
        await using var server = new SqlServerFixture.TestApiFactory(fixture.ConnectionString);
        server.UseKestrel(options =>
        {
            options.Limits.MaxRequestBodySize = serverLimit;
            options.Listen(IPAddress.Loopback, 0, listen => listen.UseHttps(certificate));
        });
        server.StartServer();
        var address = server.Services.GetRequiredService<IServer>().Features
            .Get<IServerAddressesFeature>()!.Addresses.Single();
        using var handler = new HttpClientHandler
        {
            ServerCertificateCustomValidationCallback =
                (_, presented, _, _) => presented?.Thumbprint == certificate.Thumbprint,
        };
        using var client = new HttpClient(handler) { BaseAddress = new Uri(address) };
        await SignInAsync(client);
        var accountId = await CreateAccountAsync(client, "Oversized body");
        using var content = FileForm(new byte[serverLimit * 2]);

        using var response = await PostAsync(client, accountId, content, await GetCsrfTokenAsync(client));

        var errors = await AssertProblemAsync(
            response, HttpStatusCode.RequestEntityTooLarge, "FileSizeLimitExceeded", "file");
        Assert.NotEmpty(errors["file"]);
        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("body too large", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(
            serverLimit.ToString(System.Globalization.CultureInfo.InvariantCulture),
            body,
            StringComparison.Ordinal);
        await AssertNothingSavedAsync(accountId);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Category", "SqlServer")]
    public async Task A_file_over_the_size_limit_is_identified_and_nothing_is_saved(bool foundWhileReading)
    {
        using var client = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(client, "Large file");
        var ownerUserId = await GetOwnerUserIdAsync(accountId);
        var limit = await CountAsync(db => db.ImportLimitSettings
            .Select(settings => (long?)settings.MaxFileSizeBytes)
            .SingleOrDefaultAsync()) ?? ImportLimits.Default.MaxFileSizeBytes;
        await using var db = CreateDbContext();
        // The declared size is checked first; the content is measured again as it is read.
        await using var file = new MemoryStream(new byte[foundWhileReading ? limit + 1 : 1]);

        var problem = await Assert.ThrowsAsync<ApiProblemException>(() =>
            CsvFileConfigurationSeed.ReviewService(db, new AllowImportAttempts()).CreateAsync(
                ownerUserId,
                accountId,
                file,
                foundWhileReading ? 1 : limit + 1,
                Change(null, null, "Large", Signed()),
                CancellationToken.None));

        Assert.Equal(StatusCodes.Status413PayloadTooLarge, problem.StatusCode);
        Assert.NotEmpty(problem.Errors!["file"]);
        if (!foundWhileReading)
        {
            Assert.Equal(["FileSizeLimitExceeded"], problem.Errors["code"]);
        }

        await AssertNothingSavedAsync(accountId);
    }

    // Metrics for saving a configuration with a review

    [Theory]
    [InlineData("created", "configuration_create", "success")]
    [InlineData("updated", "configuration_update", "success")]
    [InlineData("stored values", "configuration_update", "unchanged")]
    [InlineData("name taken", "configuration_create", "name_taken")]
    [InlineData("name taken during the save", "configuration_create", "name_taken")]
    [InlineData("missing", "configuration_update", "not_found")]
    [InlineData("stale version", "configuration_update", "changed")]
    [InlineData("changed during the save", "configuration_update", "changed")]
    [InlineData("lease taken", "configuration_create", "rolled_back")]
    [InlineData("review save failed", "configuration_update", "failed")]
    [Trait("Category", "SqlServer")]
    public async Task Review_creation_records_the_outcome_of_saving_a_configuration(
        string scenario,
        string operation,
        string outcome)
    {
        using var client = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(client, "Measured save");
        var ownerUserId = await GetOwnerUserIdAsync(accountId);
        var mine = await SeedNamedAsync(client, accountId, "Mine");
        var selection = scenario switch
        {
            "created" or "name taken during the save" => Change(null, null, "Contested", Signed()),
            "updated" or "changed during the save" or "review save failed" =>
                Change(mine, "1", "After", Signed()),
            "stored values" => Change(mine, "1", "Mine", Signed()),
            "name taken" => Change(null, null, "bankwest", Signed()),
            "missing" => Change(Guid.NewGuid(), "1", "After", Signed()),
            "stale version" => Change(mine, "2", "After", Signed()),
            "lease taken" => Change(null, null, "After", Signed()),
            _ => throw new ArgumentOutOfRangeException(nameof(scenario)),
        };
        IInterceptor? interference = scenario switch
        {
            "name taken during the save" => new BeforeWriteInterceptor(
                "INSERT INTO [CsvFileConfigurations]",
                () => InsertConfigurationAsync(ownerUserId, "Contested")),
            "changed during the save" => new BeforeWriteInterceptor(
                "UPDATE [CsvFileConfigurations]",
                () => ExecuteSqlAsync(db => db.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE CsvFileConfigurations SET Version = Version + 1 WHERE Id = {mine}"))),
            "lease taken" => new BeforeWriteInterceptor(
                "INSERT INTO [CsvFileConfigurations]",
                () => ExecuteSqlAsync(db => db.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE Accounts SET ActiveImportId = {Guid.NewGuid()} WHERE Id = {accountId}"))),
            "review save failed" => new FailWriteInterceptor("INTO [ImportReviews]"),
            _ => null,
        };
        await using var db = CreateDbContext(interference is null ? [] : [interference]);

        Exception? failure = null;
        var measured = await MeasureConfigurationSavesAsync(async () => failure = await Record.ExceptionAsync(
            () => CreateReviewAsync(db, ownerUserId, accountId, selection)));

        Assert.Equal(outcome is "success" or "unchanged", failure is null);
        Assert.Equal(Measurements(operation, outcome), measured);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Reviewing_a_saved_configuration_unchanged_records_no_save()
    {
        using var client = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(client, "Nothing saved");
        var ownerUserId = await GetOwnerUserIdAsync(accountId);
        var configurationId = await SeedNamedAsync(client, accountId, "Mine");
        await using var db = CreateDbContext();

        var measured = await MeasureConfigurationSavesAsync(() => CreateReviewAsync(
            db, ownerUserId, accountId, CsvFileConfigurationSelection.Saved(configurationId)));

        Assert.Empty(measured);
    }

    [Theory]
    [InlineData(false, "configuration_create")]
    [InlineData(true, "configuration_update")]
    [Trait("Category", "SqlServer")]
    public async Task A_retry_that_finds_its_committed_review_records_a_successful_save(
        bool update,
        string operation)
    {
        using var client = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(client, "Retried save");
        var ownerUserId = await GetOwnerUserIdAsync(accountId);
        var existing = update ? await SeedNamedAsync(client, accountId, "Before") : (Guid?)null;
        var interceptor = new LoseFirstCommitAcknowledgementInterceptor();
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(
                fixture.ConnectionString,
                sql => sql.ExecutionStrategy(dependencies => new RetryLostCommitStrategy(dependencies)))
            .AddInterceptors(interceptor)
            .Options);

        ImportReviewResponse? review = null;
        var measured = await MeasureConfigurationSavesAsync(async () => review = await CreateReviewAsync(
            db, ownerUserId, accountId, Change(existing, update ? "1" : null, "After", Signed())));

        Assert.True(interceptor.Triggered);
        Assert.NotNull(review);
        Assert.Equal(1, await CountAsync(context => context.ImportReviews.CountAsync(
            candidate => candidate.AccountId == accountId)));
        Assert.Equal(1, await CountUserConfigurationsAsync(accountId));
        Assert.Equal(Measurements(operation, "success"), measured);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_month_name_format_is_saved_and_the_number_format_is_read_from_each_file()
    {
        using var client = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(client, "Month names");
        var mapping = Signed() with { DateFormat = "dd-MMM-yy" };

        // First dot-decimal, then comma-decimal with the same saved configuration.
        using var first = await ReviewNewAsync(
            client, accountId, "Month names", "Date,Description,Amount\n14-Aug-26,Market,10.00", mapping);
        await ConfirmReviewedAsync(client, first);
        var saved = Assert.Single(
            (await GetConfigurationsAsync(client, accountId)).Configurations,
            configuration => !configuration.IsSystem);
        using var second = await ReviewSavedAsync(
            client, accountId, saved.Id, "Date,Description,Amount\n15-Aug-26,Rent,\"1.234,56\"");
        await ConfirmReviewedAsync(client, second);

        Assert.Equal(mapping, saved.Mapping);
        Assert.DoesNotContain(
            "numberFormat", (await StoredAsync(saved.Id)).MappingJson, StringComparison.OrdinalIgnoreCase);
        await using var db = CreateDbContext();
        var imported = await db.Transactions
            .Where(transaction => transaction.AccountId == accountId)
            .OrderBy(transaction => transaction.TransactionDate)
            .ToListAsync();
        Assert.Equal([new DateOnly(2026, 8, 14), new DateOnly(2026, 8, 15)], imported.Select(t => t.TransactionDate));
        Assert.Equal([10.00m, 1234.56m], imported.Select(t => t.Amount));
    }

    private static ImportMapping Signed() =>
        new(
            0,
            1,
            "yyyy-MM-dd",
            ImportAmountMode.Signed,
            SignedAmountColumn: 2,
            IncomingSign: IncomingSign.Positive);

    private static string Csv(string date) => $"Date,Description,Amount\n{date},Market,10.00";

    private static string Json(ImportMapping mapping) => JsonSerializer.Serialize(mapping, JsonOptions);

    private HttpClient CreateClient() =>
        fixture.Factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false,
        });

    private AppDbContext CreateDbContext(params IInterceptor[] interceptors) =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(fixture.ConnectionString)
            .AddInterceptors(interceptors)
            .Options);

    private async Task<HttpClient> CreateSignedInClientAsync()
    {
        var client = CreateClient();
        await SignInAsync(client);
        return client;
    }

    private static async Task SignInAsync(HttpClient client)
    {
        var email = $"{Guid.NewGuid():N}@example.test";
        using var registration = await SendAsync(
            client,
            HttpMethod.Post,
            "/api/security/register",
            new { email, password = "Test-only!Password-123" });
        Assert.Equal(HttpStatusCode.Created, registration.StatusCode);
        using var login = await SendAsync(
            client,
            HttpMethod.Post,
            "/api/security/login",
            new { email, password = "Test-only!Password-123" });
        Assert.Equal(HttpStatusCode.NoContent, login.StatusCode);
    }

    private static X509Certificate2 SelfSignedCertificate()
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest(
            "CN=localhost", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var created = request.CreateSelfSigned(
            DateTimeOffset.UtcNow.AddMinutes(-5), DateTimeOffset.UtcNow.AddHours(1));
        // Windows can serve TLS only with a key reloaded from an export.
        return X509CertificateLoader.LoadPkcs12(created.Export(X509ContentType.Pkcs12), null);
    }

    private static async Task<Guid> CreateAccountAsync(HttpClient client, string description)
    {
        using var response = await SendAsync(
            client,
            HttpMethod.Post,
            "/api/accounts",
            new { description, currencyCode = "AUD" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<AccountResponse>())!.Id;
    }

    private static async Task<ConfigurationsResponse> GetConfigurationsAsync(HttpClient client, Guid accountId)
    {
        using var response = await client.GetAsync($"/api/accounts/{accountId}/csv-file-configurations");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ConfigurationsResponse>())!;
    }

    private static async Task<HttpResponseMessage> PostReviewAsync(
        HttpClient client,
        Guid accountId,
        string csv,
        string? configurationId,
        string? configurationName,
        string? mapping,
        string? configurationVersion = null)
    {
        using var content = ReviewForm(csv, configurationId, configurationName, mapping, configurationVersion);
        return await PostAsync(client, accountId, content, await GetCsrfTokenAsync(client));
    }

    private static MultipartFormDataContent ReviewForm(
        string? csv,
        string? configurationId,
        string? configurationName,
        string? mapping,
        string? configurationVersion)
    {
        var content = new MultipartFormDataContent();
        if (csv is not null)
        {
            content.Add(new ByteArrayContent(Encoding.UTF8.GetBytes(csv)), "file", "transactions.csv");
        }

        foreach (var (field, value) in new[]
        {
            ("configurationId", configurationId),
            ("configurationVersion", configurationVersion),
            ("configurationName", configurationName),
            ("mapping", mapping),
        })
        {
            if (value is not null)
            {
                content.Add(new StringContent(value), field);
            }
        }

        return content;
    }

    // A new configuration's form with these bytes as its file.
    private static MultipartFormDataContent FileForm(byte[] file)
    {
        var content = ReviewForm(null, null, "Name", Json(Signed()), null);
        content.Add(new ByteArrayContent(file), "file", "transactions.csv");
        return content;
    }

    // A multipart body that ends partway through its file, before the closing boundary.
    private static StringContent CutOffMultipart()
    {
        var content = new StringContent(
            "--cut\r\nContent-Disposition: form-data; name=\"file\"; filename=\"transactions.csv\"\r\n\r\n"
            + "Date,Description");
        content.Headers.ContentType = MediaTypeHeaderValue.Parse("multipart/form-data; boundary=cut");
        return content;
    }

    // Declares a multipart body without the boundary needed to read one.
    private static StringContent WithoutBoundary()
    {
        var content = new StringContent("not a multipart body");
        content.Headers.ContentType = new MediaTypeHeaderValue("multipart/form-data");
        return content;
    }

    // The configuration save measurements made by the action only: the meter is process-wide.
    private static async Task<(string Instrument, string? Outcome)[]> MeasureConfigurationSavesAsync(
        Func<Task> action)
    {
        var measuring = new AsyncLocal<bool>();
        var measured = new ConcurrentQueue<(string Instrument, string? Outcome)>();
        using var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, meterListener) =>
        {
            if (instrument.Meter.Name == ImportMetrics.MeterName
                && (instrument.Name.StartsWith("clutch.import.configuration_create.", StringComparison.Ordinal)
                    || instrument.Name.StartsWith("clutch.import.configuration_update.", StringComparison.Ordinal)))
            {
                meterListener.EnableMeasurementEvents(instrument);
            }
        };
        listener.SetMeasurementEventCallback<long>((instrument, _, tags, _) =>
        {
            if (measuring.Value)
            {
                measured.Enqueue((instrument.Name, tags[0].Value as string));
            }
        });
        listener.SetMeasurementEventCallback<double>((instrument, _, tags, _) =>
        {
            if (measuring.Value)
            {
                measured.Enqueue((instrument.Name, tags[0].Value as string));
            }
        });
        listener.Start();
        measuring.Value = true;
        await action();
        return measured.OrderBy(item => item.Instrument, StringComparer.Ordinal).ToArray();
    }

    // One duration and one outcome count, in instrument name order.
    private static (string Instrument, string? Outcome)[] Measurements(string operation, string outcome) =>
    [
        ($"clutch.import.{operation}.duration", outcome),
        ($"clutch.import.{operation}.outcomes", outcome),
    ];

    private static async Task<HttpResponseMessage> PostAsync(
        HttpClient client,
        Guid accountId,
        HttpContent content,
        string token)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"/api/accounts/{accountId}/import-reviews")
        {
            Content = content,
        };
        request.Headers.Add("X-CSRF-TOKEN", token);
        return await client.SendAsync(request);
    }

    /// <summary>A changed configuration: new, copied from a system one, or an update with its version.</summary>
    private static Task<HttpResponseMessage> SaveAsync(
        HttpClient client,
        Guid accountId,
        string csv,
        string name,
        ImportMapping mapping,
        Guid? changedFrom = null,
        int? version = null) =>
        PostReviewAsync(
            client, accountId, csv, changedFrom?.ToString(), name, Json(mapping),
            version?.ToString(System.Globalization.CultureInfo.InvariantCulture));

    private static CsvFileConfigurationSelection Change(
        Guid? changedFrom,
        string? version,
        string name,
        ImportMapping mapping) =>
        new(changedFrom?.ToString(), name, Json(mapping), version);

    private static async Task<ImportReviewResponse> CreateReviewAsync(
        AppDbContext db,
        string ownerUserId,
        Guid accountId,
        CsvFileConfigurationSelection selection)
    {
        var bytes = Encoding.UTF8.GetBytes(SignedCsv);
        await using var file = new MemoryStream(bytes);
        return await CsvFileConfigurationSeed.ReviewService(db, new AllowImportAttempts())
            .CreateAsync(ownerUserId, accountId, file, bytes.Length, selection, CancellationToken.None);
    }

    private async Task<ImportReviewResponse> CreateReviewDirectlyAsync(
        IInterceptor interceptor,
        string ownerUserId,
        Guid accountId,
        CsvFileConfigurationSelection selection)
    {
        await using var db = CreateDbContext(interceptor);
        return await CreateReviewAsync(db, ownerUserId, accountId, selection);
    }

    // A configuration with a known name, saved directly so no audit row or attempt is used.
    private async Task<Guid> SeedNamedAsync(HttpClient client, Guid accountId, string name)
    {
        var configurationId = await CsvFileConfigurationSeed.ForAccountAsync(fixture, accountId, Signed());
        await ExecuteSqlAsync(db => db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE CsvFileConfigurations SET Name = {name}, NameKey = {NameKey.For(name)} WHERE Id = {configurationId}"));
        return configurationId;
    }

    // A review as the previous version staged it: only the name of a configuration to create.
    private async Task<Guid> StageBeforeDeploymentAsync(
        HttpClient client,
        Guid accountId,
        string name,
        string csv)
    {
        var seeded = await CsvFileConfigurationSeed.ForAccountAsync(fixture, accountId, Signed());
        using var response = await ReviewSavedAsync(client, accountId, seeded, csv);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var review = (await response.Content.ReadFromJsonAsync<ReviewResponse>())!;
        await ExecuteSqlAsync(db => db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE ImportReviews SET CsvFileConfigurationId = NULL, NewCsvFileConfigurationName = {name} WHERE Id = {review.Id}"));
        await ExecuteSqlAsync(db => db.Database.ExecuteSqlInterpolatedAsync(
            $"DELETE FROM CsvFileConfigurations WHERE Id = {seeded}"));
        return review.Id;
    }

    private async Task InsertConfigurationAsync(string ownerUserId, string name)
    {
        await using var db = CreateDbContext();
        db.CsvFileConfigurations.Add(CsvFileConfiguration.CreateUserConfiguration(
            ownerUserId,
            name,
            ImportMappingSerializer.CurrentSchemaVersion,
            ImportMappingSerializer.Serialize(Signed()),
            DateTimeOffset.UtcNow));
        await db.SaveChangesAsync();
    }

    private async Task<CsvFileConfiguration> StoredAsync(Guid configurationId) =>
        await CountAsync(db => db.CsvFileConfigurations
            .AsNoTracking()
            .SingleAsync(configuration => configuration.Id == configurationId));

    private Task<Guid?> ReviewConfigurationAsync(Guid reviewId) =>
        CountAsync(db => db.ImportReviews
            .Where(review => review.Id == reviewId)
            .Select(review => review.CsvFileConfigurationId)
            .SingleAsync());

    private Task<int> CountAuditsAsync(string ownerUserId, string eventCode) =>
        CountAsync(db => db.Audits.CountAsync(
            audit => audit.ActingUserId == ownerUserId && audit.EventCode == eventCode));

    private async Task AssertNothingSavedAsync(Guid accountId)
    {
        Assert.Equal(0, await CountUserConfigurationsAsync(accountId));
        await AssertNoImportAsync(accountId);
    }

    private static Task<HttpResponseMessage> ReviewSavedAsync(
        HttpClient client,
        Guid accountId,
        Guid configurationId,
        string csv) =>
        PostReviewAsync(client, accountId, csv, configurationId.ToString(), null, null);

    private static Task<HttpResponseMessage> ReviewNewAsync(
        HttpClient client,
        Guid accountId,
        string name,
        string csv,
        ImportMapping? mapping = null) =>
        PostReviewAsync(client, accountId, csv, null, name, Json(mapping ?? Signed()));

    private static Task<HttpResponseMessage> ConfirmAsync(HttpClient client, Guid reviewId) =>
        SendAsync(
            client,
            HttpMethod.Post,
            $"/api/import-reviews/{reviewId}/confirm",
            new { confirmPossibleDuplicates = false });

    private static async Task ConfirmReviewedAsync(HttpClient client, HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var review = (await response.Content.ReadFromJsonAsync<ReviewResponse>())!;
        using var confirmation = await ConfirmAsync(client, review.Id);
        Assert.Equal(HttpStatusCode.OK, confirmation.StatusCode);
    }

    private static async Task ImportSavedAsync(
        HttpClient client,
        Guid accountId,
        Guid configurationId,
        string date)
    {
        using var response = await ReviewSavedAsync(client, accountId, configurationId, Csv(date));
        await ConfirmReviewedAsync(client, response);
    }

    private static async Task ImportNewAsync(
        HttpClient client,
        Guid accountId,
        string name,
        ImportMapping? mapping = null,
        string date = "2025-01-15")
    {
        using var response = await ReviewNewAsync(client, accountId, name, Csv(date), mapping);
        await ConfirmReviewedAsync(client, response);
    }

    private static Task<HttpResponseMessage> DeleteConfigurationAsync(HttpClient client, Guid configurationId) =>
        SendAsync(client, HttpMethod.Delete, $"/api/csv-file-configurations/{configurationId}");

    private static async Task<HttpResponseMessage> SendAsync(
        HttpClient client,
        HttpMethod method,
        string path,
        object? content = null,
        string? token = null)
    {
        using var request = new HttpRequestMessage(method, path)
        {
            Content = content is null ? null : JsonContent.Create(content),
        };
        request.Headers.Add("X-CSRF-TOKEN", token ?? await GetCsrfTokenAsync(client));
        return await client.SendAsync(request);
    }

    private static async Task<string> GetCsrfTokenAsync(HttpClient client)
    {
        using var response = await client.GetAsync("/api/security/csrf-token");
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<CsrfTokenResponse>())!.RequestToken;
    }

    private static async Task<IReadOnlyDictionary<string, string[]>> AssertProblemAsync(
        HttpResponseMessage response,
        HttpStatusCode status,
        string? code,
        string? field)
    {
        Assert.Equal(status, response.StatusCode);
        var problem = (await response.Content.ReadFromJsonAsync<ProblemResponse>())!;
        Assert.NotNull(problem.Errors);
        if (code is not null)
        {
            Assert.Equal([code], problem.Errors["code"]);
        }

        if (field is not null)
        {
            Assert.NotEmpty(problem.Errors[field]);
        }

        return problem.Errors;
    }

    private async Task ExecuteSqlAsync(Func<AppDbContext, Task<int>> action)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        Assert.Equal(1, await action(scope.ServiceProvider.GetRequiredService<AppDbContext>()));
    }

    private async Task<T> CountAsync<T>(Func<AppDbContext, Task<T>> query)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    private async Task<string> GetOwnerUserIdAsync(Guid accountId) =>
        await CountAsync(db => db.Accounts
            .Where(account => account.Id == accountId)
            .Select(account => account.OwnerUserId)
            .SingleAsync()) ?? throw new InvalidOperationException("The account must have an owner.");

    private async Task<int> CountUserConfigurationsAsync(Guid accountId)
    {
        var ownerUserId = await GetOwnerUserIdAsync(accountId);
        return await CountAsync(db => db.CsvFileConfigurations.CountAsync(
            configuration => configuration.OwnerUserId == ownerUserId));
    }

    private async Task AssertNotSavedAsync(Guid accountId, string name)
    {
        var ownerUserId = await GetOwnerUserIdAsync(accountId);
        Assert.Equal(0, await CountAsync(db => db.CsvFileConfigurations.CountAsync(
            configuration => configuration.OwnerUserId == ownerUserId && configuration.Name == name)));
    }

    private Task<Guid?> ActiveImportAsync(Guid accountId) =>
        CountAsync(db => db.Accounts
            .Where(account => account.Id == accountId)
            .Select(account => account.ActiveImportId)
            .SingleAsync());

    private async Task AssertNoImportAsync(Guid accountId)
    {
        Assert.Null(await ActiveImportAsync(accountId));
        Assert.Equal(0, await CountAsync(db => db.ImportReviews.CountAsync(
            review => review.AccountId == accountId)));
        Assert.Equal(0, await CountAsync(db => db.Transactions.CountAsync(
            transaction => transaction.AccountId == accountId)));
    }

    private sealed class AllowImportAttempts : IImportAttemptLimiter
    {
        public Task<bool> TryConsumeAsync(
            string userId,
            int maxAttemptsPerUserPerMinute,
            CancellationToken cancellationToken) =>
            Task.FromResult(true);
    }

    private sealed class FailWriteInterceptor(string write) : DbCommandInterceptor
    {
        public bool Triggered { get; private set; }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            Fail(command.CommandText);
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }

        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            Fail(command.CommandText);
            return base.NonQueryExecutingAsync(command, eventData, result, cancellationToken);
        }

        private void Fail(string commandText)
        {
            // Only the first matching write fails, so failure cleanup can still record itself.
            if (!Triggered && commandText.Contains(write, StringComparison.Ordinal))
            {
                Triggered = true;
                throw new DbUpdateException("Simulated persistence failure.");
            }
        }
    }

    private sealed class LostCommitException() : Exception("Simulated lost commit acknowledgement.");

    // The first transaction commits, but the caller is told it failed.
    private sealed class LoseFirstCommitAcknowledgementInterceptor : DbTransactionInterceptor
    {
        public bool Triggered { get; private set; }

        public override Task TransactionCommittedAsync(
            DbTransaction transaction,
            TransactionEndEventData eventData,
            CancellationToken cancellationToken = default)
        {
            if (Triggered)
            {
                return Task.CompletedTask;
            }

            Triggered = true;
            throw new LostCommitException();
        }
    }

    private sealed class RetryLostCommitStrategy(ExecutionStrategyDependencies dependencies)
        : ExecutionStrategy(dependencies, 1, TimeSpan.Zero)
    {
        protected override bool ShouldRetryOn(Exception exception) => exception is LostCommitException;
    }

    // Runs another connection's work just before the first matching write, to force a race.
    private sealed class BeforeWriteInterceptor(string write, Func<Task> interference) : DbCommandInterceptor
    {
        public bool Triggered { get; private set; }

        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            await InterfereAsync(command.CommandText);
            return await base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }

        public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            await InterfereAsync(command.CommandText);
            return await base.NonQueryExecutingAsync(command, eventData, result, cancellationToken);
        }

        private async Task InterfereAsync(string commandText)
        {
            if (!Triggered && commandText.Contains(write, StringComparison.Ordinal))
            {
                Triggered = true;
                await interference();
            }
        }
    }

    private sealed class CapturingCommandInterceptor : DbCommandInterceptor
    {
        public List<string> Commands { get; } = [];

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            Commands.Add(command.CommandText);
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }
    }

    private sealed record CsrfTokenResponse(string RequestToken);

    private sealed record AccountResponse(Guid Id);

    private sealed record ReviewResponse(Guid Id, Guid ConfigurationId, ReviewRow[] Rows);

    private sealed record ReviewRow(string Direction);

    private sealed record ConfigurationsResponse(Guid? RememberedConfigurationId, ConfigurationResponse[] Configurations);

    private sealed record ConfigurationResponse(
        Guid Id,
        string Name,
        bool IsSystem,
        int Version,
        ImportMapping? Mapping);

    private sealed record ProblemResponse(Dictionary<string, string[]>? Errors);
}
