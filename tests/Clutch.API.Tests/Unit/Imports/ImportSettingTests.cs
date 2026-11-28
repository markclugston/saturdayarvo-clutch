using System.Reflection;
using Clutch.API.Domain.Imports;

namespace Clutch.API.Tests.Unit.Imports;

public sealed class ImportSettingTests
{
    private const string Json = """{"dateColumn":0}""";

    [Fact]
    public void User_setting_is_owned_and_stores_a_trimmed_name()
    {
        var createdAt = DateTimeOffset.UtcNow;

        var setting = ImportSetting.CreateUserSetting("owner", "  My Bank  ", 1, Json, createdAt);

        Assert.NotEqual(Guid.Empty, setting.Id);
        Assert.Equal("owner", setting.OwnerUserId);
        Assert.False(setting.IsSystem);
        Assert.Equal("My Bank", setting.Name);
        Assert.Equal(1, setting.SchemaVersion);
        Assert.Equal(Json, setting.SettingsJson);
        Assert.Equal(createdAt, setting.CreatedAtUtc);
    }

    [Fact]
    public void System_setting_has_no_owner()
    {
        var id = Guid.NewGuid();

        var setting = ImportSetting.CreateSystemSetting(id, "Shared", 1, Json, DateTimeOffset.UtcNow);

        Assert.Equal(id, setting.Id);
        Assert.Null(setting.OwnerUserId);
        Assert.True(setting.IsSystem);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void User_setting_requires_an_owner(string ownerUserId) =>
        Assert.Throws<ArgumentException>(
            () => ImportSetting.CreateUserSetting(ownerUserId, "Name", 1, Json, DateTimeOffset.UtcNow));

    [Theory]
    [InlineData(" ", 1, Json)]
    [InlineData("Card 4111111111111111", 1, Json)]
    [InlineData("Name", 0, Json)]
    [InlineData("Name", 1, " ")]
    public void Invalid_settings_cannot_be_created(string name, int schemaVersion, string json) =>
        Assert.Throws<ArgumentException>(
            () => ImportSetting.CreateUserSetting("owner", name, schemaVersion, json, DateTimeOffset.UtcNow));

    [Fact]
    public void A_setting_cannot_be_changed_after_creation()
    {
        var type = typeof(ImportSetting);

        Assert.All(
            type.GetProperties(BindingFlags.Instance | BindingFlags.Public),
            property => Assert.False(property.SetMethod?.IsPublic ?? false, property.Name));
        Assert.DoesNotContain(
            type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly),
            method => !method.IsSpecialName);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void A_blank_name_is_required(string? name) =>
        Assert.Equal("Enter a setting name.", ImportSettingName.Validate(name));

    [Fact]
    public void A_name_is_limited_to_one_hundred_characters_after_trimming()
    {
        Assert.Null(ImportSettingName.Validate($"  {new string('a', 100)}  "));
        Assert.Equal(
            "Use 100 characters or fewer.",
            ImportSettingName.Validate(new string('a', 101)));
    }

    [Theory]
    [InlineData("Account number 12345678")]
    [InlineData("BSB 062-000 12345678")]
    [InlineData("4111 1111 1111 1111")]
    [InlineData("Card no 5500-0000-0000-0004")]
    public void A_name_cannot_hold_a_financial_identifier(string name) =>
        Assert.Equal("Do not include account or card numbers.", ImportSettingName.Validate(name));

    [Theory]
    [InlineData("Bankwest")]
    [InlineData("Everyday account 2026")]
    public void An_ordinary_name_is_valid(string name) =>
        Assert.Null(ImportSettingName.Validate(name));
}
