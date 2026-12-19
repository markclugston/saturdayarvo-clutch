using Clutch.API.Domain.Accounts;
using Clutch.API.Domain.Assets;
using Clutch.API.Domain.Audit;
using Clutch.API.Domain.Budget;
using Clutch.API.Domain.Categorisation;
using Clutch.API.Domain.Categories;
using Clutch.API.Domain.Imports;
using Clutch.API.Domain.Mortgages;
using Clutch.API.Domain.Preferences;
using Clutch.API.Domain.Transactions;
using Clutch.API.Infrastructure.Identity;
using Clutch.API.Infrastructure.Persistence.Entities;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Clutch.API.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityDbContext<ApplicationUser>(options)
{
    private const string KeyCollation = "Latin1_General_100_BIN2";

    public DbSet<Account> Accounts => Set<Account>();

    public DbSet<AvailableBalance> AccountAvailableBalances => Set<AvailableBalance>();

    public DbSet<CategoryNode> CategoryNodes => Set<CategoryNode>();

    public DbSet<CategoryBudget> CategoryBudgets => Set<CategoryBudget>();

    public DbSet<TransactionNote> TransactionNotes => Set<TransactionNote>();

    public DbSet<ImportLimitSettings> ImportLimitSettings => Set<ImportLimitSettings>();

    public DbSet<CsvFileConfiguration> CsvFileConfigurations => Set<CsvFileConfiguration>();

    public DbSet<ImportRateWindow> ImportRateWindows => Set<ImportRateWindow>();

    public DbSet<Transaction> Transactions => Set<Transaction>();

    public DbSet<Audit> Audits => Set<Audit>();

    public DbSet<ImportReview> ImportReviews => Set<ImportReview>();

    public DbSet<ImportReviewRow> ImportReviewRows => Set<ImportReviewRow>();

    public DbSet<UserThemePreference> UserThemePreferences => Set<UserThemePreference>();

    public DbSet<UserNavigationPreference> UserNavigationPreferences => Set<UserNavigationPreference>();

    public DbSet<UserLoanPayoffTimelinePreference> UserLoanPayoffTimelinePreferences =>
        Set<UserLoanPayoffTimelinePreference>();

    public DbSet<InterestRateChange> MortgageInterestRateChanges => Set<InterestRateChange>();

    public DbSet<Asset> Assets => Set<Asset>();

    public DbSet<AssetValuation> AssetValuations => Set<AssetValuation>();

    public DbSet<AssetEdit> AssetEdits => Set<AssetEdit>();

    public DbSet<CategorisationState> CategorisationStates => Set<CategorisationState>();

    public DbSet<CategorisationWorkItem> CategorisationWorkItems => Set<CategorisationWorkItem>();

    public DbSet<CategorisationRelearn> CategorisationRelearns => Set<CategorisationRelearn>();

    public DbSet<CategorisationModel> CategorisationModels => Set<CategorisationModel>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<Asset>(entity =>
        {
            entity.ToTable("Assets");
            entity.HasKey(asset => asset.Id);
            entity.Property(asset => asset.Id).ValueGeneratedNever();
            entity.Property(asset => asset.OwnerUserId)
                .HasMaxLength(450)
                .IsRequired();
            entity.Property(asset => asset.Name)
                .HasMaxLength(Asset.MaximumNameLength)
                .IsRequired();
            entity.Property(asset => asset.NameKey)
                .HasMaxLength(Asset.MaximumNameLength)
                .UseCollation("Latin1_General_100_BIN2")
                .IsRequired();
            entity.Property(asset => asset.Description)
                .HasMaxLength(Asset.MaximumDescriptionLength);
            entity.Property(asset => asset.CreatedAtUtc)
                .HasColumnType("datetimeoffset");
            // Not a foreign key, mirroring Accounts.ActiveImportId.
            entity.Property(asset => asset.ActiveEditId);
            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(asset => asset.OwnerUserId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(asset => new { asset.OwnerUserId, asset.CreatedAtUtc, asset.Id })
                .HasDatabaseName("IX_Assets_OwnerUserId_CreatedAtUtc");
            entity.HasIndex(asset => new { asset.OwnerUserId, asset.NameKey })
                .IsUnique();
            entity.HasMany(asset => asset.Valuations)
                .WithOne()
                .HasForeignKey(valuation => valuation.AssetId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.Navigation(asset => asset.Valuations)
                .UsePropertyAccessMode(PropertyAccessMode.Field);
            entity.HasMany(asset => asset.IncomeAccounts)
                .WithOne()
                .HasForeignKey(entry => entry.AssetId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.Navigation(asset => asset.IncomeAccounts)
                .UsePropertyAccessMode(PropertyAccessMode.Field);
            entity.HasMany(asset => asset.ExpenseAccounts)
                .WithOne()
                .HasForeignKey(entry => entry.AssetId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.Navigation(asset => asset.ExpenseAccounts)
                .UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        builder.Entity<AssetIncomeAccount>(entity =>
        {
            entity.ToTable("AssetIncomeAccounts");
            entity.HasKey(entry => entry.Id);
            entity.Property(entry => entry.Id).ValueGeneratedNever();
            // Each link table has one key to Accounts, so account delete cascades
            // (specs/056-asset-multiple-accounts/research.md R1).
            entity.HasOne<Account>()
                .WithMany()
                .HasForeignKey(entry => entry.AccountId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(entry => new { entry.AssetId, entry.AccountId })
                .IsUnique();
            entity.HasIndex(entry => new { entry.AssetId, entry.Position })
                .IsUnique();
            entity.HasMany(entry => entry.Descriptions)
                .WithOne()
                .HasForeignKey(description => description.AssetIncomeAccountId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.Navigation(entry => entry.Descriptions)
                .UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        builder.Entity<AssetIncomeAccountDescription>(entity =>
        {
            entity.ToTable("AssetIncomeAccountDescriptions");
            entity.HasKey(description => description.Id);
            entity.Property(description => description.Id).ValueGeneratedNever();
            entity.Property(description => description.Description)
                .HasMaxLength(Asset.MaximumAccountDescriptionLength)
                .IsRequired();
            entity.Property(description => description.DescriptionKey)
                .HasMaxLength(Asset.MaximumAccountDescriptionLength)
                .UseCollation("Latin1_General_100_BIN2")
                .IsRequired();
            entity.HasIndex(description => new { description.AssetIncomeAccountId, description.DescriptionKey })
                .IsUnique();
            entity.HasIndex(description => new { description.AssetIncomeAccountId, description.Position })
                .IsUnique();
        });

        builder.Entity<AssetExpenseAccount>(entity =>
        {
            entity.ToTable("AssetExpenseAccounts");
            entity.HasKey(entry => entry.Id);
            entity.Property(entry => entry.Id).ValueGeneratedNever();
            entity.HasOne<Account>()
                .WithMany()
                .HasForeignKey(entry => entry.AccountId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(entry => new { entry.AssetId, entry.AccountId })
                .IsUnique();
            entity.HasIndex(entry => new { entry.AssetId, entry.Position })
                .IsUnique();
            entity.HasMany(entry => entry.Descriptions)
                .WithOne()
                .HasForeignKey(description => description.AssetExpenseAccountId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.Navigation(entry => entry.Descriptions)
                .UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        builder.Entity<AssetExpenseAccountDescription>(entity =>
        {
            entity.ToTable("AssetExpenseAccountDescriptions");
            entity.HasKey(description => description.Id);
            entity.Property(description => description.Id).ValueGeneratedNever();
            entity.Property(description => description.Description)
                .HasMaxLength(Asset.MaximumAccountDescriptionLength)
                .IsRequired();
            entity.Property(description => description.DescriptionKey)
                .HasMaxLength(Asset.MaximumAccountDescriptionLength)
                .UseCollation("Latin1_General_100_BIN2")
                .IsRequired();
            entity.HasIndex(description => new { description.AssetExpenseAccountId, description.DescriptionKey })
                .IsUnique();
            entity.HasIndex(description => new { description.AssetExpenseAccountId, description.Position })
                .IsUnique();
        });

        builder.Entity<AssetValuation>(entity =>
        {
            entity.ToTable("AssetValuations");
            entity.HasKey(valuation => valuation.Id);
            entity.Property(valuation => valuation.Id).ValueGeneratedNever();
            entity.Property(valuation => valuation.Value)
                .HasColumnType("decimal(18,2)");
            entity.Property(valuation => valuation.ValuationDate)
                .HasColumnType("date");
            // Unique dates, and the latest-valuation lookup the list relies on.
            entity.HasIndex(valuation => new { valuation.AssetId, valuation.ValuationDate })
                .IsUnique()
                .IsDescending(false, true)
                .IncludeProperties(valuation => valuation.Value)
                .HasDatabaseName("IX_AssetValuations_AssetId_ValuationDate");
        });

        builder.Entity<AssetEdit>(entity =>
        {
            entity.ToTable("AssetEdits", table => table.HasCheckConstraint(
                "CK_AssetEdits_ValidState",
                "[State] IN ('Active', 'Saved', 'Released', 'Ended', 'Expired')"));
            entity.HasKey(edit => edit.Id);
            entity.Property(edit => edit.Id).ValueGeneratedNever();
            entity.Property(edit => edit.OwnerUserId)
                .HasMaxLength(450)
                .IsRequired();
            entity.Property(edit => edit.State)
                .HasConversion<string>()
                .HasMaxLength(16)
                .IsUnicode(false)
                .IsRequired();
            entity.Property(edit => edit.OpenedAtUtc)
                .HasColumnType("datetimeoffset");
            entity.Property(edit => edit.ExpiresAtUtc)
                .HasColumnType("datetimeoffset");
            entity.Property(edit => edit.EndedByUserId)
                .HasMaxLength(450);
            entity.Property(edit => edit.EndedAtUtc)
                .HasColumnType("datetimeoffset");
            entity.HasIndex(edit => new { edit.AssetId, edit.State });
            entity.HasOne<Asset>()
                .WithMany()
                .HasForeignKey(edit => edit.AssetId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<InterestRateChange>(entity =>
        {
            entity.ToTable("MortgageInterestRateChanges");
            entity.HasKey(change => change.Id);
            entity.Property(change => change.Id).ValueGeneratedNever();
            entity.Property(change => change.NewInterestRate)
                .HasColumnType("decimal(5,2)");
            entity.Property(change => change.EffectiveDate)
                .HasColumnType("date");
            entity.HasOne<Account>()
                .WithMany()
                .HasForeignKey(change => change.AccountId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(change => new { change.AccountId, change.EffectiveDate })
                .IsUnique();
        });

        builder.Entity<Account>(entity =>
        {
            entity.ToTable("Accounts", table =>
            {
                table.HasCheckConstraint(
                    "CK_Accounts_NonBlankDescription",
                    "LEN(LTRIM(RTRIM([Description]))) > 0");
                table.HasCheckConstraint(
                    "CK_Accounts_MortgageDetailsAllOrNone",
                    "([MortgageOpeningBalance] IS NULL AND [MortgageDisbursalDate] IS NULL "
                    + "AND [MortgageDuration] IS NULL AND [MortgagePaymentFrequency] IS NULL) "
                    + "OR ([MortgageOpeningBalance] IS NOT NULL AND [MortgageDisbursalDate] IS NOT NULL "
                    + "AND [MortgageDuration] IS NOT NULL AND [MortgagePaymentFrequency] IS NOT NULL)");
            });
            entity.HasKey(account => account.Id);
            entity.Property(account => account.MortgageOpeningBalance)
                .HasColumnType("decimal(19,2)");
            entity.Property(account => account.MortgageDisbursalDate)
                .HasColumnType("date");
            entity.Property(account => account.MortgagePaymentFrequency)
                .HasConversion<string>()
                .HasMaxLength(20)
                .IsUnicode(false);
            // Not a concurrency token: the mortgage service checks it with a conditional update.
            entity.Property(account => account.MortgageVersion)
                .HasDefaultValue(0);
            entity.Property(account => account.Description)
                .HasMaxLength(AccountDescriptionValidator.MaximumLength)
                .IsRequired();
            entity.Property(account => account.LastSuccessfulImportAtUtc)
                .HasColumnType("datetimeoffset");
            entity.Property(account => account.ActiveImportId);
            entity.HasIndex(account => account.CsvFileConfigurationId);
            // Deleting a configuration blanks every account that remembers it, in the same operation.
            entity.HasOne<CsvFileConfiguration>()
                .WithMany()
                .HasForeignKey(account => account.CsvFileConfigurationId)
                .OnDelete(DeleteBehavior.SetNull);
            entity.Property(account => account.OwnerUserId)
                .HasMaxLength(450);
            entity.HasIndex(account => account.OwnerUserId);
            entity.HasIndex(account => account.ActiveImportId)
                .IsUnique()
                .HasFilter("[ActiveImportId] IS NOT NULL");
            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(account => account.OwnerUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<AvailableBalance>(entity =>
        {
            entity.ToTable("AccountAvailableBalances");
            entity.HasKey(balance => balance.Id);
            entity.Property(balance => balance.Id).ValueGeneratedNever();
            entity.Property(balance => balance.BalanceDate)
                .HasColumnType("date");
            entity.Property(balance => balance.Amount)
                .HasColumnType("decimal(18,2)");
            entity.HasOne<Account>()
                .WithMany()
                .HasForeignKey(balance => balance.AccountId)
                .OnDelete(DeleteBehavior.Restrict);
            // One entry per date, and the newest-first list the account page reads.
            entity.HasIndex(balance => new { balance.AccountId, balance.BalanceDate })
                .IsUnique()
                .IncludeProperties(balance => balance.Amount)
                .HasDatabaseName("IX_AccountAvailableBalances_AccountId_BalanceDate");
        });

        builder.Entity<CategoryNode>(entity =>
        {
            entity.ToTable("CategoryNodes", table =>
                table.HasCheckConstraint(
                    "CK_CategoryNodes_NonBlankName",
                    "LEN(LTRIM(RTRIM([Name]))) > 0"));
            entity.HasKey(node => node.Id);
            entity.Property(node => node.OwnerUserId)
                .HasMaxLength(450)
                .IsRequired();
            entity.Property(node => node.Name)
                .HasMaxLength(CategoryNameValidator.MaximumLength)
                .IsRequired();
            // Compared byte for byte, so storage refuses exactly the names the key makes equal.
            entity.Property(node => node.NameKey)
                .HasMaxLength(CategoryNameValidator.MaximumLength)
                .UseCollation("Latin1_General_100_BIN2")
                .IsRequired();
            entity.Property(node => node.Position);
            entity.Ignore(node => node.IsGroup);
            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(node => node.OwnerUserId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<CategoryNode>()
                .WithMany()
                .HasForeignKey(node => node.ParentId)
                .OnDelete(DeleteBehavior.NoAction);
            entity.HasIndex(node => new { node.OwnerUserId, node.ParentId });
            entity.HasIndex(node => new { node.OwnerUserId, node.ParentId, node.NameKey })
                            .IsUnique()
                            .HasFilter(null);
                        entity.HasIndex(node => new { node.OwnerUserId, node.ParentId, node.Position })
                            .IsUnique()
                            .HasFilter(null);
        });

        builder.Entity<ImportLimitSettings>(entity =>
        {
            entity.ToTable(table =>
            {
                table.HasCheckConstraint("CK_ImportLimitSettings_SingletonId", "[Id] = 1");
                table.HasCheckConstraint(
                    "CK_ImportLimitSettings_PositiveValues",
                    "[MaxFileSizeBytes] > 0 AND [MaxRowsPerImport] > 0 AND [MaxImportAttemptsPerUserPerMinute] > 0");
            });
            entity.HasKey(settings => settings.Id);
            entity.Property(settings => settings.Id).ValueGeneratedNever();
            entity.Property(settings => settings.UpdatedByUserId)
                .HasMaxLength(450)
                .IsRequired();
            entity.Property(settings => settings.UpdatedAtUtc).IsRequired();
        });

        builder.Entity<CsvFileConfiguration>(entity =>
        {
            entity.ToTable("CsvFileConfigurations", table =>
            {
                table.HasCheckConstraint(
                    "CK_CsvFileConfigurations_NonBlankName",
                    "LEN(LTRIM(RTRIM([Name]))) > 0");
                table.HasCheckConstraint(
                    "CK_CsvFileConfigurations_SchemaVersion",
                    "[SchemaVersion] > 0");
            });
            entity.HasKey(configuration => configuration.Id);
            entity.Property(configuration => configuration.Id).ValueGeneratedNever();
            entity.Property(configuration => configuration.OwnerUserId)
                .HasMaxLength(450);
            // The name's collation orders the list; its key is what must be unique.
            entity.Property(configuration => configuration.Name)
                .HasMaxLength(CsvFileConfigurationName.MaximumLength)
                .UseCollation("Latin1_General_100_CI_AS")
                .IsRequired();
            entity.Property(configuration => configuration.NameKey)
                .HasMaxLength(CsvFileConfigurationName.MaximumLength)
                .UseCollation("Latin1_General_100_BIN2")
                .IsRequired();
            entity.Property(configuration => configuration.SchemaVersion).IsRequired();
            entity.Property(configuration => configuration.MappingJson).IsRequired();
            entity.Property(configuration => configuration.CreatedAtUtc)
                .HasColumnType("datetimeoffset")
                .IsRequired();
            entity.Property(configuration => configuration.Version)
                .HasDefaultValue(1)
                .IsConcurrencyToken()
                .ValueGeneratedNever();
            entity.Ignore(configuration => configuration.IsSystem);
            // Unfiltered, so system names (null owner) are unique too.
            entity.HasIndex(configuration => new { configuration.OwnerUserId, configuration.NameKey })
                .IsUnique()
                .HasFilter(null);
            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(configuration => configuration.OwnerUserId)
                .OnDelete(DeleteBehavior.Restrict);
            // A later system configuration must handle users who already use its name.
            entity.HasData(CsvFileConfiguration.CreateSystemConfiguration(
                new Guid("6f0d8c0e-2b1a-4c55-9d53-0a6b4f0b7a11"),
                "Bankwest",
                1,
                """{"dateColumn":2,"descriptionColumn":3,"dateFormat":"dd/MM/yyyy","amountMode":"SeparateIncomingOutgoing","signedAmountColumn":null,"incomingAmountColumn":6,"outgoingAmountColumn":5,"amountColumn":null,"directionColumn":null,"incomingSign":null,"incomingDirectionValue":null,"outgoingDirectionValue":null,"balanceColumn":7}""",
                new DateTimeOffset(2026, 11, 29, 0, 0, 0, TimeSpan.Zero)));
            entity.HasData(CsvFileConfiguration.CreateSystemConfiguration(
                new Guid("b3a1f4d2-7c8e-4a19-9f26-5d0e8b7c2a43"),
                "Macquarie Bank",
                1,
                """{"dateColumn":0,"descriptionColumn":1,"dateFormat":"dd MMM yyyy","amountMode":"SeparateIncomingOutgoing","signedAmountColumn":null,"incomingAmountColumn":8,"outgoingAmountColumn":7,"amountColumn":null,"directionColumn":null,"incomingSign":null,"incomingDirectionValue":null,"outgoingDirectionValue":null,"balanceColumn":9}""",
                new DateTimeOffset(2026, 12, 5, 0, 0, 0, TimeSpan.Zero)));
        });

        builder.Entity<ImportRateWindow>(entity =>
        {
            entity.ToTable(table => table.HasCheckConstraint(
                "CK_ImportRateWindows_PositiveAttemptCount",
                "[AttemptCount] > 0"));
            entity.HasKey(window => new { window.UserId, window.WindowStartedAtUtc });
            entity.Property(window => window.UserId)
                .HasMaxLength(450)
                .IsRequired();
            entity.Property(window => window.WindowStartedAtUtc)
                .HasColumnType("datetimeoffset")
                .IsRequired();
            entity.HasIndex(window => window.WindowStartedAtUtc);
            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(window => window.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<UserThemePreference>(entity =>
        {
            entity.ToTable("UserThemePreferences", table => table.HasCheckConstraint(
                "CK_UserThemePreferences_Mode",
                "[Mode] IN ('Light', 'Dark', 'System')"));
            entity.HasKey(preference => preference.UserId);
            entity.Property(preference => preference.UserId)
                .HasMaxLength(450)
                .IsRequired();
            entity.Property(preference => preference.Mode)
                .HasConversion<string>()
                .HasMaxLength(16)
                .IsUnicode(false)
                .IsRequired();
            entity.Property(preference => preference.UpdatedAtUtc)
                .HasColumnType("datetimeoffset")
                .IsRequired();
            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(preference => preference.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<UserNavigationPreference>(entity =>
        {
            entity.ToTable("UserNavigationPreferences", table => table.HasCheckConstraint(
                "CK_UserNavigationPreferences_State",
                "[State] IN ('Pinned', 'Unpinned')"));
            entity.HasKey(preference => preference.UserId);
            entity.Property(preference => preference.UserId)
                .HasMaxLength(450)
                .IsRequired();
            entity.Property(preference => preference.State)
                .HasConversion<string>()
                .HasMaxLength(16)
                .IsUnicode(false)
                .IsRequired();
            entity.Property(preference => preference.UpdatedAtUtc)
                .HasColumnType("datetimeoffset")
                .IsRequired();
            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(preference => preference.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<UserLoanPayoffTimelinePreference>(entity =>
        {
            entity.ToTable("UserLoanPayoffTimelinePreferences", table =>
            {
                table.HasCheckConstraint(
                    "CK_UserLoanPayoffTimelinePreferences_View",
                    "[View] IN ('Burndown', 'Schedule')");
                table.HasCheckConstraint(
                    "CK_UserLoanPayoffTimelinePreferences_ClientSequence",
                    "[ClientSequence] >= 1");
            });
            entity.HasKey(preference => preference.UserId);
            entity.Property(preference => preference.UserId)
                .HasMaxLength(450)
                .IsRequired();
            entity.Property(preference => preference.View)
                .HasConversion<string>()
                .HasMaxLength(16)
                .IsUnicode(false)
                .IsRequired();
            entity.Property(preference => preference.ClientId)
                .HasColumnType("uniqueidentifier")
                .IsRequired();
            entity.Property(preference => preference.ClientSequence)
                .HasColumnType("bigint")
                .IsRequired();
            entity.Property(preference => preference.UpdatedAtUtc)
                .HasColumnType("datetimeoffset")
                .IsRequired();
            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(preference => preference.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Transaction>(entity =>
        {
            entity.ToTable("Transactions", table =>
            {
                table.HasCheckConstraint(
                    "CK_Transactions_NonNegativeAmount",
                    "[Amount] >= 0");
                table.HasCheckConstraint(
                    "CK_Transactions_ValidDirection",
                    "[Direction] IN ('Incoming', 'Outgoing')");
                table.HasCheckConstraint(
                    "CK_Transactions_NonBlankDescription",
                    "LEN(LTRIM(RTRIM([Description]))) > 0");
                table.HasCheckConstraint(
                    "CK_Transactions_PositiveSequence",
                    "[Sequence] >= 1");
                table.HasCheckConstraint(
                    "CK_Transactions_AllocationSource",
                    "[AllocationSource] IN ('Manual', 'Automatic')");
                // A category delete that has not cleared the source fails here.
                table.HasCheckConstraint(
                    "CK_Transactions_AllocationSourceHasCategory",
                    "[AllocationSource] IS NULL OR [CategoryNodeId] IS NOT NULL");
                table.HasCheckConstraint(
                    "CK_Transactions_AutomaticStage",
                    "([AutomaticStage] IS NULL AND ([AllocationSource] IS NULL OR [AllocationSource] <> 'Automatic')) "
                    + "OR ([AutomaticStage] IS NOT NULL AND [AutomaticStage] IN ('Exact', 'Merchant', 'Ml') AND [AllocationSource] IS NOT NULL "
                    + "AND [AllocationSource] = 'Automatic')");
                table.HasCheckConstraint(
                    "CK_Transactions_AutomaticConfidence",
                    "[AutomaticConfidence] IS NULL OR ([AutomaticConfidence] >= 0 AND [AutomaticConfidence] <= 1 "
                    + "AND [AllocationSource] IS NOT NULL AND [AllocationSource] = 'Automatic')");
            });
            entity.HasKey(transaction => transaction.Id);
            entity.Property(transaction => transaction.AllocationSource)
                .HasConversion<string>()
                .HasMaxLength(16)
                .IsUnicode(false);
            entity.Property(transaction => transaction.AutomaticStage)
                .HasConversion<string>()
                .HasMaxLength(16)
                .IsUnicode(false);
            entity.Property(transaction => transaction.AutomaticConfidence)
                .HasPrecision(5, 4);
            entity.Property(transaction => transaction.AllocationDecidedAtUtc)
                .HasColumnType("datetimeoffset");
            entity.Property(transaction => transaction.AllocationVersion)
                .HasDefaultValue(0);
            // Keys are compared byte for byte, as the pipeline compares them.
            entity.Property(transaction => transaction.DescriptionKey)
                .HasMaxLength(AccountDescriptionValidator.MaximumLength)
                .UseCollation(KeyCollation);
            entity.Property(transaction => transaction.MerchantKey)
                .HasMaxLength(AccountDescriptionValidator.MaximumLength)
                .UseCollation(KeyCollation);
            entity.Property(transaction => transaction.MerchantRulesVersion)
                .HasDefaultValue(0);
            entity.HasIndex(transaction => new
            {
                transaction.AccountId,
                transaction.DescriptionKey,
                transaction.Direction,
            })
                .IncludeProperties(transaction => new
                {
                    transaction.CategoryNodeId,
                    transaction.AllocationSource,
                    transaction.AllocationDecidedAtUtc,
                    transaction.TransactionDate,
                })
                .HasDatabaseName("IX_Transactions_DescriptionKey");
            entity.HasIndex(transaction => new
            {
                transaction.AccountId,
                transaction.MerchantKey,
                transaction.Direction,
            })
                .HasFilter("[MerchantKey] IS NOT NULL")
                .IncludeProperties(transaction => new
                {
                    transaction.CategoryNodeId,
                    transaction.AllocationSource,
                    transaction.AllocationDecidedAtUtc,
                    transaction.TransactionDate,
                    transaction.DescriptionKey,
                })
                .HasDatabaseName("IX_Transactions_MerchantKey");
            entity.HasIndex(transaction => new { transaction.AccountId, transaction.AllocationSource })
                .IncludeProperties(transaction => new
                {
                    transaction.CategoryNodeId,
                    transaction.TransactionDate,
                    transaction.AllocationVersion,
                    transaction.AllocationDecidedAtUtc,
                    transaction.MerchantRulesVersion,
                })
                .HasDatabaseName("IX_Transactions_AllocationSource");
            // The engine's batches: one account's rows, newest first, after a resume point (074).
            entity.HasIndex(transaction => new
            {
                transaction.AccountId,
                transaction.TransactionDate,
                transaction.Id,
            })
                .IsDescending(false, true, true)
                .HasFilter("[DescriptionKey] IS NOT NULL")
                .IncludeProperties(transaction => new
                {
                    transaction.AllocationSource,
                    transaction.AutomaticStage,
                    transaction.CategoryNodeId,
                })
                .HasDatabaseName("IX_Transactions_Batch");
            entity.Property(transaction => transaction.Sequence)
                .IsRequired();
            entity.Property(transaction => transaction.TransactionDate)
                .HasColumnType("date");
            entity.Property(transaction => transaction.Description)
                .HasMaxLength(AccountDescriptionValidator.MaximumLength)
                .IsRequired();
            entity.Property(transaction => transaction.Amount)
                .HasPrecision(19, 4);
            entity.Property(transaction => transaction.Balance)
                .HasPrecision(19, 4);
            entity.Property(transaction => transaction.Direction)
                .HasConversion<string>()
                .HasMaxLength(16)
                .IsUnicode(false)
                .IsRequired();
            entity.Property(transaction => transaction.CreatedAtUtc)
                .HasColumnType("datetimeoffset");
            entity.HasIndex(transaction => new
            {
                transaction.AccountId,
                transaction.TransactionDate,
                transaction.Sequence,
            }).IsUnique();
            entity.HasOne<Account>()
                .WithMany()
                .HasForeignKey(transaction => transaction.AccountId)
                .OnDelete(DeleteBehavior.Restrict);
            // Null is Unallocated: deleting a category leaves its transactions unallocated.
            entity.HasOne<CategoryNode>()
                .WithMany()
                .HasForeignKey(transaction => transaction.CategoryNodeId)
                .OnDelete(DeleteBehavior.SetNull);
            // Category delete finds the subtree's decisions by seek, not across every user (074).
            entity.HasIndex(transaction => transaction.CategoryNodeId)
                .IncludeProperties(transaction => transaction.AllocationSource)
                .HasDatabaseName("IX_Transactions_CategoryNodeId");
        });

        builder.Entity<TransactionNote>(entity =>
        {
            entity.ToTable("TransactionNotes", table => table.HasCheckConstraint(
                "CK_TransactionNotes_TransactionId",
                "([Coverage] = 'Transaction' AND [TransactionId] IS NOT NULL) "
                + "OR ([Coverage] IN ('Description', 'Merchant') AND [TransactionId] IS NULL)"));
            entity.HasKey(note => note.Id);
            entity.Property(note => note.Id).ValueGeneratedNever();
            entity.Property(note => note.OwnerUserId)
                .HasMaxLength(450)
                .IsRequired();
            entity.Property(note => note.Coverage)
                .HasConversion<string>()
                .HasMaxLength(16);
            // Compared byte for byte, as the transaction keys it holds are.
            entity.Property(note => note.Key)
                .HasMaxLength(AccountDescriptionValidator.MaximumLength)
                .UseCollation(KeyCollation)
                .IsRequired();
            entity.Property(note => note.Text)
                .HasMaxLength(TransactionNoteValidator.MaximumLength)
                .IsRequired();
            entity.Property(note => note.Version).IsConcurrencyToken();
            entity.Property(note => note.CreatedAtUtc).HasColumnType("datetimeoffset");
            entity.Property(note => note.UpdatedAtUtc).HasColumnType("datetimeoffset");
            entity.HasIndex(note => new { note.OwnerUserId, note.Coverage, note.Key })
                .IsUnique();
            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(note => note.OwnerUserId)
                .OnDelete(DeleteBehavior.Restrict);
            // Only a This Transaction note goes with its transaction; the others have no link.
            entity.HasOne<Transaction>()
                .WithMany()
                .HasForeignKey(note => note.TransactionId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<CategorisationState>(entity =>
        {
            entity.ToTable("CategorisationStates");
            entity.HasKey(state => state.OwnerUserId);
            entity.Property(state => state.OwnerUserId)
                .HasMaxLength(450);
            entity.Property(state => state.LastSignalChangeAtUtc)
                .HasColumnType("datetimeoffset");
            entity.Property(state => state.Stage3RetryNotBeforeUtc)
                .HasColumnType("datetimeoffset");
            entity.Property(state => state.LastOverdueCompletedAtUtc)
                .HasColumnType("datetimeoffset");
            entity.Property(state => state.RunLeaseExpiresAtUtc)
                .HasColumnType("datetimeoffset");
            entity.Property(state => state.AgeRuleCheckedOn)
                .HasColumnType("date");
            entity.Property(state => state.RunIsRelearn)
                .HasDefaultValue(false);
            entity.Property(state => state.RelearnRevision)
                .HasDefaultValue(0L);
            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(state => state.OwnerUserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<CategorisationWorkItem>(entity =>
        {
            entity.ToTable("CategorisationWorkItems");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.OwnerUserId)
                .HasMaxLength(450)
                .IsRequired();
            entity.Property(item => item.Kind)
                .HasConversion<string>()
                .HasMaxLength(16)
                .IsUnicode(false)
                .IsRequired();
            entity.Property(item => item.Direction)
                .HasConversion<string>()
                .HasMaxLength(16)
                .IsUnicode(false);
            entity.Property(item => item.DescriptionKey)
                .HasMaxLength(AccountDescriptionValidator.MaximumLength)
                .UseCollation(KeyCollation);
            entity.Property(item => item.MerchantKey)
                .HasMaxLength(AccountDescriptionValidator.MaximumLength)
                .UseCollation(KeyCollation);
            entity.Property(item => item.ResumeAfterDate)
                .HasColumnType("date");
            entity.Property(item => item.CreatedAtUtc)
                .HasColumnType("datetimeoffset");
            entity.Property(item => item.RetryNotBeforeUtc)
                .HasColumnType("datetimeoffset");
            entity.HasIndex(item => new { item.OwnerUserId, item.Id });
            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(item => item.OwnerUserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<CategorisationRelearn>(entity =>
        {
            entity.ToTable("CategorisationRelearns", table =>
            {
                table.HasCheckConstraint(
                    "CK_CategorisationRelearns_State",
                    "[State] IN ('Waiting', 'Running', 'Cancelling', 'Completed', 'Cancelled', 'Failed')");
                table.HasCheckConstraint(
                    "CK_CategorisationRelearns_Phase",
                    "[Phase] IS NULL OR [Phase] IN ('Relearning', 'Checking', 'Reallocating')");
            });
            entity.HasKey(relearn => relearn.OwnerUserId);
            entity.Property(relearn => relearn.OwnerUserId)
                .HasMaxLength(450);
            entity.Property(relearn => relearn.State)
                .HasConversion<string>()
                .HasMaxLength(16)
                .IsUnicode(false)
                .IsRequired();
            entity.Property(relearn => relearn.Phase)
                .HasConversion<string>()
                .HasMaxLength(16)
                .IsUnicode(false);
            entity.Property(relearn => relearn.MlSkipped).HasDefaultValue(false);
            entity.Property(relearn => relearn.Done).HasDefaultValue(0);
            entity.Property(relearn => relearn.Total).HasDefaultValue(0);
            entity.Property(relearn => relearn.Skipped).HasDefaultValue(0);
            entity.Property(relearn => relearn.RequestedAtUtc).HasColumnType("datetimeoffset");
            entity.Property(relearn => relearn.StartedAtUtc).HasColumnType("datetimeoffset");
            entity.Property(relearn => relearn.HeartbeatAtUtc).HasColumnType("datetimeoffset");
            entity.Property(relearn => relearn.CancelRequestedAtUtc).HasColumnType("datetimeoffset");
            entity.Property(relearn => relearn.EndedAtUtc).HasColumnType("datetimeoffset");
            entity.Property(relearn => relearn.ResumeAfterDate).HasColumnType("date");
            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(relearn => relearn.OwnerUserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<CategorisationModel>(entity =>
        {
            entity.ToTable("CategorisationModels", table =>
            {
                table.HasCheckConstraint(
                    "CK_CategorisationModels_ApplyThreshold",
                    "[ApplyThreshold] >= 0.90 AND [ApplyThreshold] <= 0.99");
                table.HasCheckConstraint(
                    "CK_CategorisationModels_CrossCheckedPrecision",
                    "[CrossCheckedPrecision] >= 0 AND [CrossCheckedPrecision] <= 1");
            });
            entity.HasKey(model => model.OwnerUserId);
            entity.Property(model => model.OwnerUserId)
                .HasMaxLength(450);
            entity.Property(model => model.Model)
                .IsRequired();
            entity.Property(model => model.TrainedAtUtc)
                .HasColumnType("datetimeoffset");
            entity.Property(model => model.ApplyThreshold)
                .HasPrecision(3, 2);
            entity.Property(model => model.CrossCheckedPrecision)
                .HasPrecision(5, 4);
            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(model => model.OwnerUserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<CategoryBudget>(entity =>
        {
            entity.ToTable("CategoryBudgets", table =>
            {
                table.HasCheckConstraint(
                    "CK_CategoryBudgets_NonNegativeAmount",
                    "[Amount] >= 0");
            });
            entity.HasKey(budget => budget.Id);
            entity.Property(budget => budget.Amount)
                .HasPrecision(19, 4);
            entity.Property(budget => budget.UpdatedAtUtc)
                .HasColumnType("datetimeoffset");
            entity.HasOne<CategoryNode>()
                .WithMany()
                .HasForeignKey(budget => budget.CategoryNodeId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(budget => budget.CategoryNodeId)
                .IsUnique();
        });

        builder.Entity<ImportReview>(entity =>
        {
            entity.ToTable("ImportReviews", table =>
            {
                table.HasCheckConstraint(
                    "CK_ImportReviews_ValidState",
                    "[State] IN ('Ready', 'Processing', 'Confirmed', 'Cancelled', 'Expired')");
                table.HasCheckConstraint(
                    "CK_ImportReviews_Mapping",
                    "([SchemaVersion] IS NULL AND [MappingJson] IS NULL) OR ([SchemaVersion] IS NOT NULL AND [SchemaVersion] > 0 AND [MappingJson] IS NOT NULL)");
                table.HasCheckConstraint(
                    "CK_ImportReviews_CsvFileConfigurationSource",
                    "[CsvFileConfigurationId] IS NULL OR [NewCsvFileConfigurationName] IS NULL");
                table.HasCheckConstraint(
                    "CK_ImportReviews_ProcessingMetadata",
                    "(([State] = 'Processing' AND [ConfirmationAttemptId] IS NOT NULL AND [ProcessingStartedAtUtc] IS NOT NULL AND [EndedByUserId] IS NULL AND [EndedAtUtc] IS NULL) OR ([State] <> 'Processing' AND [ConfirmationAttemptId] IS NULL AND [ProcessingStartedAtUtc] IS NULL))");
                table.HasCheckConstraint(
                    "CK_ImportReviews_EndedMetadata",
                    "(([EndedByUserId] IS NULL AND [EndedAtUtc] IS NULL) OR ([State] = 'Cancelled' AND [EndedByUserId] IS NOT NULL AND LEN(LTRIM(RTRIM([EndedByUserId]))) > 0 AND [EndedAtUtc] IS NOT NULL AND [ConfirmationAttemptId] IS NULL AND [ProcessingStartedAtUtc] IS NULL))");
            });
            entity.Property(review => review.MappingJson);
            // Not a foreign key, so deleting a configuration does not touch reviews that used it.
            entity.Property(review => review.CsvFileConfigurationId);
            entity.Property(review => review.NewCsvFileConfigurationName)
                .HasMaxLength(CsvFileConfigurationName.MaximumLength);
            entity.HasKey(review => review.Id);
            entity.Property(review => review.ActingUserId)
                .HasMaxLength(450)
                .IsRequired();
            entity.Property(review => review.ConfirmationAttemptId);
            entity.Property(review => review.ProcessingStartedAtUtc)
                .HasColumnType("datetimeoffset");
            entity.Property(review => review.EndedByUserId)
                .HasMaxLength(450);
            entity.Property(review => review.EndedAtUtc)
                .HasColumnType("datetimeoffset");
            entity.Property(review => review.State)
                .HasConversion<string>()
                .HasMaxLength(16)
                .IsUnicode(false)
                .IsRequired();
            entity.HasIndex(review => new { review.AccountId, review.State });
            entity.HasIndex(review => review.ExpiresAtUtc);
            entity.HasIndex(review => new { review.ProcessingStartedAtUtc, review.Id })
                .HasFilter("[State] = 'Processing'");
            entity.HasOne<Account>()
                .WithMany()
                .HasForeignKey(review => review.AccountId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasMany(review => review.Rows)
                .WithOne()
                .HasForeignKey(row => row.ReviewId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ImportReviewRow>(entity =>
        {
            entity.ToTable("ImportReviewRows", table =>
            {
                table.HasCheckConstraint(
                    "CK_ImportReviewRows_NonNegativeAmount",
                    "[Amount] >= 0");
                table.HasCheckConstraint(
                    "CK_ImportReviewRows_ValidDirection",
                    "[Direction] IN ('Incoming', 'Outgoing')");
                table.HasCheckConstraint(
                    "CK_ImportReviewRows_NonBlankDescription",
                    "LEN(LTRIM(RTRIM([Description]))) > 0");
            });
            entity.HasKey(row => new { row.ReviewId, row.SourceRowNumber });
            entity.Property(row => row.Description)
                .HasMaxLength(AccountDescriptionValidator.MaximumLength)
                .IsRequired();
            entity.Property(row => row.Amount)
                .HasPrecision(19, 4);
            entity.Property(row => row.Balance)
                .HasPrecision(19, 4);
            entity.Property(row => row.Direction)
                .HasConversion<string>()
                .HasMaxLength(16)
                .IsUnicode(false)
                .IsRequired();
            entity.Property(row => row.TransactionDate)
                .HasColumnType("date");
        });

        builder.Entity<Audit>(entity =>
        {
            entity.ToTable("Audit", table =>
            {
                table.HasCheckConstraint(
                    "CK_Audit_NonBlankEventCode",
                    "LEN(LTRIM(RTRIM([EventCode]))) > 0");
                table.HasCheckConstraint(
                    "CK_Audit_NonBlankDescription",
                    "LEN(LTRIM(RTRIM([Description]))) > 0");
            });
            entity.HasKey(audit => audit.Id);
            entity.Property(audit => audit.ActingUserId)
                .HasMaxLength(450)
                .IsRequired();
            entity.Property(audit => audit.EventCode)
                .HasMaxLength(50)
                .IsUnicode(false)
                .IsRequired();
            entity.Property(audit => audit.Description)
                .IsRequired();
            entity.Property(audit => audit.OccurredAtUtc)
                .HasColumnType("datetimeoffset");
            entity.HasIndex(audit => audit.OccurredAtUtc);
        });
    }
}
