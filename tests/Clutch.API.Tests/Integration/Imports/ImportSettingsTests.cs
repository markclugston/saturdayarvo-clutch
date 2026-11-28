using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Clutch.API.Application.Imports;
using Clutch.API.Domain.Imports;
using Clutch.API.Infrastructure.Imports;
using Clutch.API.Infrastructure.Persistence;
using Clutch.API.Tests.Integration.Accounts;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace Clutch.API.Tests.Integration.Imports;

[Collection(SqlServerCollection.Name)]
public sealed class ImportSettingsTests(SqlServerFixture fixture)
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

        var response = await GetSettingsAsync(client, accountId);

        Assert.Null(response.RememberedSettingId);
        var bankwest = Assert.Single(response.Settings, setting => setting.Id == BankwestId);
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
                NumberFormat: "dot-decimal-comma-grouping",
                BalanceColumn: 7),
            bankwest.Mapping);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Settings_list_system_first_then_own_names_ignoring_case_and_no_other_users()
    {
        using var owner = await CreateSignedInClientAsync();
        using var other = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(owner, "Listing");
        var otherAccountId = await CreateAccountAsync(other, "Other listing");
        await ImportNewAsync(owner, accountId, "gamma");
        await ImportNewAsync(owner, accountId, "Alpha", date: "2025-02-01");
        await ImportNewAsync(owner, accountId, "beta", date: "2025-03-01");
        await ImportNewAsync(other, otherAccountId, "Private");

        var response = await GetSettingsAsync(owner, accountId);

        Assert.Equal(
            ["Bankwest", "Alpha", "beta", "gamma"],
            response.Settings.Select(setting => setting.Name));
        Assert.Equal([true, false, false, false], response.Settings.Select(setting => setting.IsSystem));
        Assert.Equal(
            ["Bankwest", "Private"],
            (await GetSettingsAsync(other, otherAccountId)).Settings.Select(setting => setting.Name));

        using var foreignAccount = await other.GetAsync($"/api/accounts/{accountId}/import-settings");
        Assert.Equal(HttpStatusCode.NotFound, foreignAccount.StatusCode);
        using var anonymous = CreateClient();
        using var unauthenticated = await anonymous.GetAsync($"/api/accounts/{accountId}/import-settings");
        Assert.Equal(HttpStatusCode.Unauthorized, unauthenticated.StatusCode);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task An_unreadable_setting_is_listed_without_values_and_cannot_be_reviewed()
    {
        using var client = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(client, "Unreadable");
        var settingId = await ImportSettingSeed.ForAccountAsync(fixture, accountId, Signed());
        await ExecuteSqlAsync(db => db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE ImportSettings SET SchemaVersion = {2} WHERE Id = {settingId}"));

        var listed = Assert.Single(
            (await GetSettingsAsync(client, accountId)).Settings,
            setting => setting.Id == settingId);
        Assert.Null(listed.Mapping);

        using var response = await ReviewSavedAsync(client, accountId, settingId, SignedCsv);
        await AssertProblemAsync(response, HttpStatusCode.Conflict, "ImportSettingUnreadable", "settingId");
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

        await ImportSettingSeed.SettingService(db)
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
        string? settingId,
        string? settingName,
        string? mapping)
    {
        using var client = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(client, "Selection");

        using var response = await PostReviewAsync(
            client, accountId, SignedCsv, settingId, settingName, mapping);

        await AssertProblemAsync(response, HttpStatusCode.BadRequest, null, "settingId");
        await AssertNoImportAsync(accountId);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Missing_and_other_users_settings_are_equally_unavailable()
    {
        using var owner = await CreateSignedInClientAsync();
        using var other = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(owner, "Mine");
        var otherAccountId = await CreateAccountAsync(other, "Theirs");
        var theirs = await ImportSettingSeed.ForAccountAsync(fixture, otherAccountId, Signed());

        foreach (var settingId in new[] { theirs, Guid.NewGuid() })
        {
            using var response = await ReviewSavedAsync(owner, accountId, settingId, SignedCsv);
            await AssertProblemAsync(
                response, HttpStatusCode.Conflict, "ImportSettingUnavailable", "settingId");
        }

        await AssertNoImportAsync(accountId);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_saved_setting_that_does_not_fit_the_file_or_currency_reports_its_fields()
    {
        using var client = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(client, "Does not fit");

        using var narrow = await ReviewSavedAsync(client, accountId, BankwestId, SignedCsv);
        var errors = await AssertProblemAsync(
            narrow, HttpStatusCode.BadRequest, null, "incomingAmountColumn");
        Assert.Contains("outgoingAmountColumn", errors.Keys);
        Assert.Contains("balanceColumn", errors.Keys);

        var unsupported = await ImportSettingSeed.ForAccountAsync(
            fixture, accountId, Signed() with { NumberFormat = "unsupported-format" });
        using var wrongFormat = await ReviewSavedAsync(client, accountId, unsupported, SignedCsv);
        await AssertProblemAsync(wrongFormat, HttpStatusCode.BadRequest, null, "numberFormat");
        await AssertNoImportAsync(accountId);
    }

    // Confirm with a saved setting

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_Bankwest_file_imports_by_selecting_one_setting_which_is_then_remembered()
    {
        using var client = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(client, "Bankwest account");

        using var response = await ReviewSavedAsync(client, accountId, BankwestId, BankwestCsv);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var review = (await response.Content.ReadFromJsonAsync<ReviewResponse>())!;
        Assert.Equal(["Outgoing", "Incoming"], review.Rows.Select(row => row.Direction));
        Assert.Null((await GetSettingsAsync(client, accountId)).RememberedSettingId);

        using var confirmation = await ConfirmAsync(client, review.Id);

        Assert.Equal(HttpStatusCode.OK, confirmation.StatusCode);
        using var body = JsonDocument.Parse(await confirmation.Content.ReadAsStringAsync());
        Assert.Equal(2, body.RootElement.GetProperty("importedCount").GetInt32());
        Assert.False(body.RootElement.TryGetProperty("settingsSaved", out _));
        Assert.Equal(BankwestId, (await GetSettingsAsync(client, accountId)).RememberedSettingId);
        // Another sign-in sees the same remembered setting.
        Assert.Equal(1, await CountAsync(db => db.Accounts.CountAsync(
            account => account.Id == accountId && account.ImportSettingId == BankwestId)));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task The_last_successful_import_decides_the_remembered_setting()
    {
        using var client = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(client, "Changing");
        var first = await ImportSettingSeed.ForAccountAsync(fixture, accountId, Signed());
        var second = await ImportSettingSeed.ForAccountAsync(fixture, accountId, Signed());
        await ImportSavedAsync(client, accountId, first, "2025-01-15");
        Assert.Equal(first, (await GetSettingsAsync(client, accountId)).RememberedSettingId);

        using var cancelled = await ReviewSavedAsync(client, accountId, second, Csv("2025-01-16"));
        var review = (await cancelled.Content.ReadFromJsonAsync<ReviewResponse>())!;
        using var cancellation = await SendAsync(
            client, HttpMethod.Delete, $"/api/import-reviews/{review.Id}");
        Assert.Equal(HttpStatusCode.NoContent, cancellation.StatusCode);
        using var rejected = await ReviewSavedAsync(client, accountId, second, "Date\nbad");
        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
        Assert.Equal(first, (await GetSettingsAsync(client, accountId)).RememberedSettingId);

        await ImportSavedAsync(client, accountId, second, "2025-01-17");
        Assert.Equal(second, (await GetSettingsAsync(client, accountId)).RememberedSettingId);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_setting_deleted_after_review_still_imports_and_is_not_remembered()
    {
        using var client = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(client, "Deleted after review");
        var remembered = await ImportSettingSeed.ForAccountAsync(fixture, accountId, Signed());
        await ImportSavedAsync(client, accountId, remembered, "2025-01-15");
        var settingId = await ImportSettingSeed.ForAccountAsync(fixture, accountId, Signed());
        using var response = await ReviewSavedAsync(client, accountId, settingId, Csv("2025-01-16"));
        var review = (await response.Content.ReadFromJsonAsync<ReviewResponse>())!;
        using var deletion = await DeleteSettingAsync(client, settingId);
        Assert.Equal(HttpStatusCode.NoContent, deletion.StatusCode);

        using var confirmation = await ConfirmAsync(client, review.Id);

        Assert.Equal(HttpStatusCode.OK, confirmation.StatusCode);
        Assert.Null((await GetSettingsAsync(client, accountId)).RememberedSettingId);
        Assert.Equal(2, await CountAsync(db => db.Transactions.CountAsync(
            transaction => transaction.AccountId == accountId)));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Concurrent_deletion_and_confirmation_never_deadlock_or_remember_a_deleted_setting()
    {
        for (var day = 1; day <= 5; day++)
        {
            // A new user each time keeps within the per-user import attempt limit.
            using var client = await CreateSignedInClientAsync();
            var accountId = await CreateAccountAsync(client, $"Delete race {day}");
            var settingId = await ImportSettingSeed.ForAccountAsync(fixture, accountId, Signed());
            await ImportSavedAsync(client, accountId, settingId, $"2025-01-0{day}");
            using var response = await ReviewSavedAsync(
                client, accountId, settingId, Csv($"2025-02-0{day}"));
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            var review = (await response.Content.ReadFromJsonAsync<ReviewResponse>())!;
            var token = await GetCsrfTokenAsync(client);

            var results = await Task.WhenAll(
                SendAsync(client, HttpMethod.Post, $"/api/import-reviews/{review.Id}/confirm",
                    new { confirmPossibleDuplicates = false }, token),
                SendAsync(client, HttpMethod.Delete, $"/api/import-settings/{settingId}", null, token));

            Assert.Equal(HttpStatusCode.OK, results[0].StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, results[1].StatusCode);
            Assert.Null((await GetSettingsAsync(client, accountId)).RememberedSettingId);
            foreach (var result in results)
            {
                result.Dispose();
            }
        }
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_review_staged_without_a_setting_source_cannot_be_confirmed()
    {
        using var client = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(client, "Staged before upgrade");
        using var response = await ReviewNewAsync(client, accountId, "Old review", SignedCsv);
        var review = (await response.Content.ReadFromJsonAsync<ReviewResponse>())!;
        await ExecuteSqlAsync(db => db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE ImportReviews SET NewImportSettingName = NULL WHERE Id = {review.Id}"));

        using var confirmation = await ConfirmAsync(client, review.Id);

        await AssertProblemAsync(confirmation, HttpStatusCode.Conflict, "ImportChanged", null);
        await AssertNoImportAsync(accountId);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Cancelling_a_ready_review_deletes_its_pending_settings()
    {
        using var client = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(client, "Cancellation account");
        using var response = await ReviewNewAsync(client, accountId, "  Pending  ", SignedCsv);
        var review = (await response.Content.ReadFromJsonAsync<ReviewResponse>())!;
        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var stored = await db.ImportReviews.AsNoTracking().SingleAsync(item => item.Id == review.Id);
            Assert.Equal("Pending", stored.NewImportSettingName);
            Assert.Null(stored.ImportSettingId);
            Assert.Equal(Signed(), ImportMappingSettingsSerializer.Deserialize(
                stored.SchemaVersion!.Value, stored.MappingJson!));
        }

        using var cancellation = await SendAsync(
            client, HttpMethod.Delete, $"/api/import-reviews/{review.Id}");

        Assert.Equal(HttpStatusCode.NoContent, cancellation.StatusCode);
        await AssertNoImportAsync(accountId);
        await AssertNotSavedAsync(accountId, "Pending");
    }

    // New settings

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task New_settings_are_saved_audited_remembered_and_usable_on_every_account()
    {
        using var client = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(client, "First");
        var secondAccountId = await CreateAccountAsync(client, "Second");
        var ownerUserId = await GetOwnerUserIdAsync(accountId);

        await ImportNewAsync(client, accountId, "  My Bank  ");

        var response = await GetSettingsAsync(client, accountId);
        var saved = Assert.Single(response.Settings, setting => !setting.IsSystem);
        Assert.Equal("My Bank", saved.Name);
        Assert.Equal(Signed(), saved.Mapping);
        Assert.Equal(saved.Id, response.RememberedSettingId);
        var second = await GetSettingsAsync(client, secondAccountId);
        Assert.Null(second.RememberedSettingId);
        Assert.Contains(second.Settings, setting => setting.Id == saved.Id);
        await ImportSavedAsync(client, secondAccountId, saved.Id, "2025-01-15");

        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var audit = await db.Audits.SingleAsync(item =>
            item.EventCode == "ImportSettingCreated" && item.ActingUserId == ownerUserId);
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
            (await GetSettingsAsync(client, accountId)).Settings, setting => !setting.IsSystem);
        var changed = Signed() with { IncomingSign = IncomingSign.Negative };

        await ImportNewAsync(client, accountId, "Changed", changed, "2025-02-01");

        var response = await GetSettingsAsync(client, accountId);
        Assert.Equal(Signed(), response.Settings.Single(setting => setting.Id == original.Id).Mapping);
        var added = response.Settings.Single(setting => setting.Name == "Changed");
        Assert.Equal(changed, added.Mapping);
        Assert.Equal(added.Id, response.RememberedSettingId);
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

        var firstSetting = Assert.Single(
            (await GetSettingsAsync(first, firstAccount)).Settings, setting => !setting.IsSystem);
        var secondSetting = Assert.Single(
            (await GetSettingsAsync(second, secondAccount)).Settings, setting => !setting.IsSystem);
        Assert.NotEqual(firstSetting.Id, secondSetting.Id);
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
            response, HttpStatusCode.Conflict, "ImportSettingNameTaken", "settingName");
        Assert.Null(await ActiveImportAsync(accountId));
        Assert.Equal(1, await CountUserSettingsAsync(accountId));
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

        await AssertProblemAsync(response, HttpStatusCode.BadRequest, null, "settingName");
        await AssertNoImportAsync(accountId);
        Assert.Equal(0, await CountUserSettingsAsync(accountId));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Every_failing_new_setting_field_is_reported_together()
    {
        using var client = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(client, "Fields");

        using var response = await PostReviewAsync(
            client,
            accountId,
            SignedCsv,
            null,
            "bankwest",
            """{"descriptionColumn":1,"dateFormat":"nope","amountMode":"Signed","signedAmountColumn":1,"numberFormat":"unsupported-format"}""");

        var errors = await AssertProblemAsync(response, HttpStatusCode.BadRequest, null, "settingName");
        Assert.Superset(
            new HashSet<string> { "dateColumn", "dateFormat", "incomingSign", "numberFormat", "signedAmountColumn" },
            errors.Keys.ToHashSet());
        await AssertNoImportAsync(accountId);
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
    public async Task A_name_taken_between_review_and_confirm_saves_nothing_and_ends_the_review()
    {
        using var client = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(client, "Slow");
        var fastAccountId = await CreateAccountAsync(client, "Fast");
        using var response = await ReviewNewAsync(client, accountId, "Contested", SignedCsv);
        var review = (await response.Content.ReadFromJsonAsync<ReviewResponse>())!;
        await ImportNewAsync(client, fastAccountId, "contested");

        using var confirmation = await ConfirmAsync(client, review.Id);

        await AssertProblemAsync(
            confirmation, HttpStatusCode.Conflict, "ImportSettingNameTaken", "settingName");
        await AssertNoImportAsync(accountId);
        Assert.Null((await GetSettingsAsync(client, accountId)).RememberedSettingId);
        Assert.Equal(1, await CountUserSettingsAsync(accountId));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Concurrent_confirmations_of_one_new_name_save_it_once()
    {
        for (var attempt = 0; attempt < 3; attempt++)
        {
            using var client = await CreateSignedInClientAsync();
            var first = await CreateAccountAsync(client, $"Race first {attempt}");
            var second = await CreateAccountAsync(client, $"Race second {attempt}");
            var name = $"Race {attempt}";
            using var firstResponse = await ReviewNewAsync(client, first, name, SignedCsv);
            using var secondResponse = await ReviewNewAsync(client, second, name, SignedCsv);
            var firstReview = (await firstResponse.Content.ReadFromJsonAsync<ReviewResponse>())!;
            var secondReview = (await secondResponse.Content.ReadFromJsonAsync<ReviewResponse>())!;

            var results = await Task.WhenAll(
                ConfirmAsync(client, firstReview.Id),
                ConfirmAsync(client, secondReview.Id));

            Assert.Single(results, result => result.StatusCode == HttpStatusCode.OK);
            var loser = Assert.Single(results, result => result.StatusCode == HttpStatusCode.Conflict);
            await AssertProblemAsync(
                loser, HttpStatusCode.Conflict, "ImportSettingNameTaken", "settingName");
            Assert.Equal(1, await CountUserSettingsAsync(first));
            foreach (var result in results)
            {
                result.Dispose();
            }
        }
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_failed_confirmation_saves_no_setting_and_keeps_the_remembered_one()
    {
        using var client = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(client, "Failure account");
        await ImportNewAsync(client, accountId, "Kept");
        var kept = (await GetSettingsAsync(client, accountId)).RememberedSettingId;
        using var response = await ReviewNewAsync(client, accountId, "Rolled back", Csv("2025-01-16"));
        var review = (await response.Content.ReadFromJsonAsync<ReviewResponse>())!;
        var ownerUserId = await GetOwnerUserIdAsync(accountId);
        var interceptor = new FailWriteInterceptor("INTO [Transactions]");
        await using var db = CreateDbContext(interceptor);

        await Assert.ThrowsAnyAsync<Exception>(() => ImportSettingSeed
            .ConfirmService(db, new AllowImportAttempts())
            .ConfirmAsync(ownerUserId, review.Id, false, CancellationToken.None));

        Assert.True(interceptor.Triggered);
        Assert.Equal(kept, (await GetSettingsAsync(client, accountId)).RememberedSettingId);
        await AssertNotSavedAsync(accountId, "Rolled back");
        Assert.Equal(1, await CountAsync(context => context.Transactions.CountAsync(
            transaction => transaction.AccountId == accountId)));
        Assert.Equal(1, await CountAsync(context => context.Audits.CountAsync(
            audit => audit.EventCode == "ImportSettingCreated" && audit.ActingUserId == ownerUserId)));
        Assert.Null(await ActiveImportAsync(accountId));
    }

    // Delete

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Deleting_a_setting_blanks_only_the_accounts_remembering_it_and_is_audited()
    {
        using var client = await CreateSignedInClientAsync();
        var first = await CreateAccountAsync(client, "Remembers first");
        var second = await CreateAccountAsync(client, "Remembers second");
        var unaffected = await CreateAccountAsync(client, "Remembers other");
        await ImportNewAsync(client, first, "Doomed");
        var doomed = (await GetSettingsAsync(client, first)).RememberedSettingId!.Value;
        await ImportSavedAsync(client, second, doomed, "2025-01-15");
        await ImportNewAsync(client, unaffected, "Survivor");
        var survivor = (await GetSettingsAsync(client, unaffected)).RememberedSettingId;
        var ownerUserId = await GetOwnerUserIdAsync(first);

        using var response = await DeleteSettingAsync(client, doomed);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        foreach (var accountId in new[] { first, second })
        {
            var settings = await GetSettingsAsync(client, accountId);
            Assert.Null(settings.RememberedSettingId);
            Assert.DoesNotContain(settings.Settings, setting => setting.Id == doomed);
            Assert.Equal(1, await CountAsync(db => db.Transactions.CountAsync(
                transaction => transaction.AccountId == accountId)));
        }

        Assert.Equal(survivor, (await GetSettingsAsync(client, unaffected)).RememberedSettingId);
        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var audit = await db.Audits.SingleAsync(item =>
                item.EventCode == "ImportSettingDeleted" && item.ActingUserId == ownerUserId);
            Assert.Contains(doomed.ToString(), audit.Description, StringComparison.Ordinal);
            Assert.Contains("Doomed", audit.Description, StringComparison.Ordinal);
        }

        using var again = await DeleteSettingAsync(client, doomed);
        await AssertProblemAsync(again, HttpStatusCode.NotFound, "ImportSettingUnavailable", null);
        using var reuse = await ReviewSavedAsync(client, first, doomed, Csv("2025-02-01"));
        await AssertProblemAsync(
            reuse, HttpStatusCode.Conflict, "ImportSettingUnavailable", "settingId");
        await ImportNewAsync(client, first, "Doomed", date: "2025-03-01");
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_deleted_settings_name_can_be_entered_again_in_any_case_and_spacing()
    {
        using var client = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(client, "Reused name");
        await ImportNewAsync(client, accountId, "My Bank");
        var deleted = (await GetSettingsAsync(client, accountId)).RememberedSettingId!.Value;
        using var deletion = await DeleteSettingAsync(client, deleted);
        Assert.Equal(HttpStatusCode.NoContent, deletion.StatusCode);

        await ImportNewAsync(client, accountId, "  MY BANK  ", date: "2025-02-01");

        var response = await GetSettingsAsync(client, accountId);
        var saved = Assert.Single(response.Settings, setting => !setting.IsSystem);
        Assert.NotEqual(deleted, saved.Id);
        Assert.Equal("MY BANK", saved.Name);
        Assert.Equal(Signed(), saved.Mapping);
        Assert.Equal(saved.Id, response.RememberedSettingId);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task System_and_other_users_settings_cannot_be_deleted()
    {
        using var owner = await CreateSignedInClientAsync();
        using var other = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(owner, "Owner");
        var otherAccountId = await CreateAccountAsync(other, "Intruder");
        var settingId = await ImportSettingSeed.ForAccountAsync(fixture, accountId, Signed());
        await ImportSavedAsync(owner, accountId, settingId, "2025-01-15");

        using var system = await DeleteSettingAsync(owner, BankwestId);
        await AssertProblemAsync(system, HttpStatusCode.Forbidden, "SystemImportSetting", null);
        using var foreign = await DeleteSettingAsync(other, settingId);
        await AssertProblemAsync(foreign, HttpStatusCode.NotFound, "ImportSettingUnavailable", null);
        using var missing = await DeleteSettingAsync(other, Guid.NewGuid());
        await AssertProblemAsync(missing, HttpStatusCode.NotFound, "ImportSettingUnavailable", null);

        Assert.Contains(
            (await GetSettingsAsync(other, otherAccountId)).Settings,
            setting => setting.Id == BankwestId);
        Assert.Equal(settingId, (await GetSettingsAsync(owner, accountId)).RememberedSettingId);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Deletion_requires_sign_in_and_an_anti_forgery_token()
    {
        using var client = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(client, "Forgery");
        var settingId = await ImportSettingSeed.ForAccountAsync(fixture, accountId, Signed());

        using var forged = await client.DeleteAsync($"/api/import-settings/{settingId}");
        Assert.Equal(HttpStatusCode.BadRequest, forged.StatusCode);
        using var anonymous = CreateClient();
        using var unauthenticated = await SendAsync(
            anonymous, HttpMethod.Delete, $"/api/import-settings/{settingId}");
        Assert.Equal(HttpStatusCode.Unauthorized, unauthenticated.StatusCode);

        Assert.Equal(1, await CountUserSettingsAsync(accountId));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_failed_deletion_changes_nothing()
    {
        using var client = await CreateSignedInClientAsync();
        var accountId = await CreateAccountAsync(client, "Failed deletion");
        var settingId = await ImportSettingSeed.ForAccountAsync(fixture, accountId, Signed());
        await ImportSavedAsync(client, accountId, settingId, "2025-01-15");
        var ownerUserId = await GetOwnerUserIdAsync(accountId);
        var interceptor = new FailWriteInterceptor("INTO [Audit]");
        await using var db = CreateDbContext(interceptor);

        await Assert.ThrowsAnyAsync<Exception>(() => ImportSettingSeed.SettingService(db)
            .DeleteAsync(ownerUserId, settingId, CancellationToken.None));

        Assert.True(interceptor.Triggered);
        Assert.Equal(settingId, (await GetSettingsAsync(client, accountId)).RememberedSettingId);
        Assert.Equal(0, await CountAsync(context => context.Audits.CountAsync(
            audit => audit.EventCode == "ImportSettingDeleted" && audit.ActingUserId == ownerUserId)));
    }

    private static ImportMapping Signed() =>
        new(
            0,
            1,
            "yyyy-MM-dd",
            ImportAmountMode.Signed,
            SignedAmountColumn: 2,
            IncomingSign: IncomingSign.Positive,
            NumberFormat: "dot-decimal-comma-grouping");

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
        return client;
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

    private static async Task<SettingsResponse> GetSettingsAsync(HttpClient client, Guid accountId)
    {
        using var response = await client.GetAsync($"/api/accounts/{accountId}/import-settings");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<SettingsResponse>())!;
    }

    private static async Task<HttpResponseMessage> PostReviewAsync(
        HttpClient client,
        Guid accountId,
        string csv,
        string? settingId,
        string? settingName,
        string? mapping)
    {
        using var content = new MultipartFormDataContent();
        content.Add(new ByteArrayContent(Encoding.UTF8.GetBytes(csv)), "file", "transactions.csv");
        foreach (var (field, value) in new[]
        {
            ("settingId", settingId), ("settingName", settingName), ("mapping", mapping),
        })
        {
            if (value is not null)
            {
                content.Add(new StringContent(value), field);
            }
        }

        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"/api/accounts/{accountId}/import-reviews")
        {
            Content = content,
        };
        request.Headers.Add("X-CSRF-TOKEN", await GetCsrfTokenAsync(client));
        return await client.SendAsync(request);
    }

    private static Task<HttpResponseMessage> ReviewSavedAsync(
        HttpClient client,
        Guid accountId,
        Guid settingId,
        string csv) =>
        PostReviewAsync(client, accountId, csv, settingId.ToString(), null, null);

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
        Guid settingId,
        string date)
    {
        using var response = await ReviewSavedAsync(client, accountId, settingId, Csv(date));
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

    private static Task<HttpResponseMessage> DeleteSettingAsync(HttpClient client, Guid settingId) =>
        SendAsync(client, HttpMethod.Delete, $"/api/import-settings/{settingId}");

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

    private async Task<int> CountUserSettingsAsync(Guid accountId)
    {
        var ownerUserId = await GetOwnerUserIdAsync(accountId);
        return await CountAsync(db => db.ImportSettings.CountAsync(
            setting => setting.OwnerUserId == ownerUserId));
    }

    private async Task AssertNotSavedAsync(Guid accountId, string name)
    {
        var ownerUserId = await GetOwnerUserIdAsync(accountId);
        Assert.Equal(0, await CountAsync(db => db.ImportSettings.CountAsync(
            setting => setting.OwnerUserId == ownerUserId && setting.Name == name)));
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

    private sealed record ReviewResponse(Guid Id, ReviewRow[] Rows);

    private sealed record ReviewRow(string Direction);

    private sealed record SettingsResponse(Guid? RememberedSettingId, SettingResponse[] Settings);

    private sealed record SettingResponse(Guid Id, string Name, bool IsSystem, ImportMapping? Mapping);

    private sealed record ProblemResponse(Dictionary<string, string[]>? Errors);
}
