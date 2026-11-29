using System.Reflection;
using Clutch.API.Domain.Imports;

namespace Clutch.API.Tests.Unit.Imports;

public sealed class CsvFileConfigurationTests
{
    private const string Json = """{"dateColumn":0}""";
    private const string ChangedJson = """{"dateColumn":1}""";

    [Fact]
    public void User_configuration_is_owned_and_stores_a_trimmed_name()
    {
        var createdAt = DateTimeOffset.UtcNow;

        var configuration = CsvFileConfiguration.CreateUserConfiguration("owner", "  My Bank  ", 1, Json, createdAt);

        Assert.NotEqual(Guid.Empty, configuration.Id);
        Assert.Equal("owner", configuration.OwnerUserId);
        Assert.False(configuration.IsSystem);
        Assert.Equal("My Bank", configuration.Name);
        Assert.Equal(1, configuration.SchemaVersion);
        Assert.Equal(Json, configuration.MappingJson);
        Assert.Equal(createdAt, configuration.CreatedAtUtc);
        Assert.Equal(1, configuration.Version);
    }

    [Fact]
    public void System_configuration_has_no_owner()
    {
        var id = Guid.NewGuid();

        var configuration = CsvFileConfiguration.CreateSystemConfiguration(id, "Shared", 1, Json, DateTimeOffset.UtcNow);

        Assert.Equal(id, configuration.Id);
        Assert.Null(configuration.OwnerUserId);
        Assert.True(configuration.IsSystem);
        Assert.Equal(1, configuration.Version);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void User_configuration_requires_an_owner(string ownerUserId) =>
        Assert.Throws<ArgumentException>(
            () => CsvFileConfiguration.CreateUserConfiguration(ownerUserId, "Name", 1, Json, DateTimeOffset.UtcNow));

    [Theory]
    [InlineData(" ", 1, Json)]
    [InlineData("Card 4111111111111111", 1, Json)]
    [InlineData("Name", 0, Json)]
    [InlineData("Name", 1, " ")]
    public void Invalid_configurations_cannot_be_created(string name, int schemaVersion, string json) =>
        Assert.Throws<ArgumentException>(
            () => CsvFileConfiguration.CreateUserConfiguration("owner", name, schemaVersion, json, DateTimeOffset.UtcNow));

    [Fact]
    public void Updating_a_user_configuration_changes_its_name_and_values_and_counts_the_version()
    {
        var createdAt = DateTimeOffset.UtcNow;
        var configuration = CsvFileConfiguration.CreateUserConfiguration("owner", "My Bank", 1, Json, createdAt);
        var id = configuration.Id;

        configuration.Update("  My Credit Card  ", 2, ChangedJson);

        Assert.Equal("My Credit Card", configuration.Name);
        Assert.Equal(2, configuration.SchemaVersion);
        Assert.Equal(ChangedJson, configuration.MappingJson);
        Assert.Equal(2, configuration.Version);
        Assert.Equal(id, configuration.Id);
        Assert.Equal("owner", configuration.OwnerUserId);
        Assert.Equal(createdAt, configuration.CreatedAtUtc);

        configuration.Update("My Credit Card", 2, Json);

        Assert.Equal(3, configuration.Version);
    }

    [Theory]
    [InlineData(" ", 1, ChangedJson)]
    [InlineData("Card 4111111111111111", 1, ChangedJson)]
    [InlineData("Name", 0, ChangedJson)]
    [InlineData("Name", 1, " ")]
    public void An_invalid_update_changes_nothing(string name, int schemaVersion, string json)
    {
        var configuration = CsvFileConfiguration.CreateUserConfiguration(
            "owner", "My Bank", 1, Json, DateTimeOffset.UtcNow);

        Assert.Throws<ArgumentException>(() => configuration.Update(name, schemaVersion, json));

        Assert.Equal("My Bank", configuration.Name);
        Assert.Equal(Json, configuration.MappingJson);
        Assert.Equal(1, configuration.Version);
    }

    [Fact]
    public void A_system_configuration_cannot_be_updated()
    {
        var configuration = CsvFileConfiguration.CreateSystemConfiguration(
            Guid.NewGuid(), "Shared", 1, Json, DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() => configuration.Update("Mine", 1, ChangedJson));

        Assert.Equal("Shared", configuration.Name);
        Assert.Equal(Json, configuration.MappingJson);
        Assert.Equal(1, configuration.Version);
    }

    [Fact]
    public void A_configuration_changes_only_through_update()
    {
        var type = typeof(CsvFileConfiguration);

        Assert.All(
            type.GetProperties(BindingFlags.Instance | BindingFlags.Public),
            property => Assert.False(property.SetMethod?.IsPublic ?? false, property.Name));
        Assert.Equal(
            ["Update"],
            type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
                .Where(method => !method.IsSpecialName)
                .Select(method => method.Name));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void A_blank_name_is_required(string? name) =>
        Assert.Equal("Enter a configuration name.", CsvFileConfigurationName.Validate(name));

    [Fact]
    public void A_name_is_limited_to_one_hundred_characters_after_trimming()
    {
        Assert.Null(CsvFileConfigurationName.Validate($"  {new string('a', 100)}  "));
        Assert.Equal(
            "Use 100 characters or fewer.",
            CsvFileConfigurationName.Validate(new string('a', 101)));
    }

    [Theory]
    [InlineData("Account number 12345678")]
    [InlineData("BSB 062-000 12345678")]
    [InlineData("4111 1111 1111 1111")]
    [InlineData("Card no 5500-0000-0000-0004")]
    public void A_name_cannot_hold_a_financial_identifier(string name) =>
        Assert.Equal("Do not include account or card numbers.", CsvFileConfigurationName.Validate(name));

    [Theory]
    [InlineData("Bankwest")]
    [InlineData("Everyday account 2026")]
    public void An_ordinary_name_is_valid(string name) =>
        Assert.Null(CsvFileConfigurationName.Validate(name));

    [Fact]
    public void The_duplicate_name_message_names_the_configuration() =>
        Assert.Equal(
            "A configuration with this name already exists. Enter a different name.",
            CsvFileConfigurationName.DuplicateMessage);
}
