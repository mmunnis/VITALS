using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Data.Entities;
using Vitals.Data.Tests.Support;
using Vitals.Data.Users;

namespace Vitals.Data.Tests.Users;

public sealed class UserPreferencesServiceTests : IDisposable
{
    private readonly TestDatabase _database = new();
    private readonly Guid _userId;

    public UserPreferencesServiceTests()
    {
        using var db = _database.CreateContext();
        var user = IdentityModelTests.User("mmunnis", "Michael Munnis");
        db.Users.Add(user);
        db.SaveChanges();
        _userId = user.Id;
    }

    public void Dispose() => _database.Dispose();

    [Fact]
    public async Task A_user_without_preferences_gets_the_defaults()
    {
        await using var db = _database.CreateContext();

        var preferences = await new UserPreferencesService(db).GetAsync(_userId);

        Assert.Equal("""{"theme":"system","pageSizes":{}}""", preferences.ToJsonString());
    }

    [Fact]
    public async Task Preferences_round_trip_and_unknown_keys_are_kept()
    {
        var sent = """{"theme":"dark","pageSizes":{"systems":50,"knowledge":10},"sidebar":{"collapsed":true},"recent":["KB-0031"]}""";
        await using (var db = _database.CreateContext())
        {
            var result = await new UserPreferencesService(db).UpdateAsync(_userId, Object(sent));
            Assert.True(result.IsOk);
            Assert.Equal(sent, result.Value.ToJsonString());
        }

        await using var read = _database.CreateContext();
        Assert.Equal(sent, (await new UserPreferencesService(read).GetAsync(_userId)).ToJsonString());
        Assert.Equal(sent, (await read.UserPreferences.SingleAsync()).Json);
    }

    [Fact]
    public async Task An_update_replaces_what_was_stored()
    {
        await using (var db = _database.CreateContext())
        {
            Assert.True((await new UserPreferencesService(db).UpdateAsync(_userId, Object("""{"theme":"dark","pageSizes":{"systems":50}}"""))).IsOk);
        }

        await using (var db = _database.CreateContext())
        {
            Assert.True((await new UserPreferencesService(db).UpdateAsync(_userId, Object("""{"density":"compact"}"""))).IsOk);
        }

        await using var read = _database.CreateContext();
        Assert.Equal("""{"density":"compact","theme":"system","pageSizes":{}}""", (await new UserPreferencesService(read).GetAsync(_userId)).ToJsonString());
        Assert.Equal(1, await read.UserPreferences.CountAsync());
    }

    [Theory]
    [InlineData("\"blue\"")]
    [InlineData("\"Dark\"")]
    [InlineData("1")]
    [InlineData("true")]
    public async Task The_theme_is_system_light_or_dark(string theme)
    {
        await using var db = _database.CreateContext();

        var result = await new UserPreferencesService(db).UpdateAsync(_userId, Object($$"""{"theme":{{theme}}}"""));

        Assert.Equal(new FieldError("theme", "Choose system, light or dark."), Assert.Single(result.Errors));
        Assert.Empty(await db.UserPreferences.ToListAsync());
    }

    [Theory]
    [InlineData("0")]
    [InlineData("201")]
    [InlineData("25.5")]
    [InlineData("\"25\"")]
    [InlineData("null")]
    public async Task Page_sizes_are_whole_numbers_from_1_to_200(string size)
    {
        await using var db = _database.CreateContext();

        var result = await new UserPreferencesService(db).UpdateAsync(_userId, Object($$$"""{"pageSizes":{"systems":25,"knowledge":{{{size}}}}}"""));

        Assert.Equal(new FieldError("pageSizes.knowledge", "Use a page size from 1 to 200."), Assert.Single(result.Errors));
    }

    [Fact]
    public async Task Page_sizes_must_be_an_object()
    {
        await using var db = _database.CreateContext();

        var result = await new UserPreferencesService(db).UpdateAsync(_userId, Object("""{"theme":"sepia","pageSizes":[25]}"""));

        Assert.Equal(
            [
                new FieldError("theme", "Choose system, light or dark."),
                new FieldError("pageSizes", "Page sizes must be an object that maps a list to its page size."),
            ],
            result.Errors);
    }

    [Fact]
    public async Task Preferences_are_limited_in_size()
    {
        await using var db = _database.CreateContext();
        var preferences = new JsonObject { ["notes"] = new string('x', UserPreferencesService.MaxJsonLength) };

        var result = await new UserPreferencesService(db).UpdateAsync(_userId, preferences);

        Assert.Equal(new FieldError("preferences", "Preferences are limited to 16,000 characters of JSON."), Assert.Single(result.Errors));
    }

    [Fact]
    public async Task An_unknown_user_is_not_found()
    {
        await using var db = _database.CreateContext();

        var result = await new UserPreferencesService(db).UpdateAsync(Guid.CreateVersion7(), Object("""{"theme":"dark"}"""));

        Assert.Equal(OperationStatus.NotFound, result.Status);
        Assert.Equal("This user does not exist.", result.Message);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("[1,2]")]
    [InlineData("""{"theme":"sepia","pageSizes":{"systems":500,"knowledge":10},"sidebar":true}""")]
    public async Task Unreadable_or_invalid_stored_values_fall_back_to_the_defaults(string stored)
    {
        await using (var db = _database.CreateContext())
        {
            db.UserPreferences.Add(new UserPreferencesEntity { UserId = _userId, Json = stored });
            await db.SaveChangesAsync();
        }

        await using var read = _database.CreateContext();
        var preferences = await new UserPreferencesService(read).GetAsync(_userId);

        Assert.Equal("system", preferences["theme"]!.GetValue<string>());
        Assert.Null(preferences["pageSizes"]!["systems"]);
    }

    [Fact]
    public async Task A_key_that_appears_twice_is_invalid_not_an_error()
    {
        await using var db = _database.CreateContext();

        var result = await new UserPreferencesService(db).UpdateAsync(_userId, Object("""{"theme":"dark","theme":"light"}"""));

        Assert.Equal(new FieldError("preferences", "Each preference can appear only once."), Assert.Single(result.Errors));
        Assert.Empty(await db.UserPreferences.ToListAsync());
    }

    [Theory]
    [InlineData("""{"pageSizes":{"systems":1,"systems":2}}""")]
    [InlineData("""{"sidebar":{"a":{"b":1,"b":2}}}""")]
    [InlineData("""{"recent":[{"id":1,"id":2}]}""")]
    public async Task A_key_that_appears_twice_at_any_depth_is_invalid(string json)
    {
        await using var db = _database.CreateContext();

        var result = await new UserPreferencesService(db).UpdateAsync(_userId, Object(json));

        Assert.Equal(new FieldError("preferences", "Each preference can appear only once."), Assert.Single(result.Errors));
        Assert.Empty(await db.UserPreferences.ToListAsync());
    }

    [Theory]
    [InlineData("""{"theme":"dark","theme":"light"}""")]
    [InlineData("""{"theme":"dark","pageSizes":{"systems":1,"systems":2}}""")]
    [InlineData("""{"sidebar":{"b":1,"b":2}}""")]
    public async Task A_stored_row_with_a_repeated_key_reads_as_the_defaults(string stored)
    {
        await using (var db = _database.CreateContext())
        {
            db.UserPreferences.Add(new UserPreferencesEntity { UserId = _userId, Json = stored });
            await db.SaveChangesAsync();
        }

        await using var read = _database.CreateContext();
        var preferences = await new UserPreferencesService(read).GetAsync(_userId);

        Assert.Equal("""{"theme":"system","pageSizes":{}}""", preferences.ToJsonString());
    }

    [Fact]
    public async Task Text_with_accents_is_stored_as_it_is_written()
    {
        await using (var db = _database.CreateContext())
        {
            Assert.True((await new UserPreferencesService(db).UpdateAsync(_userId, Object("""{"note":"café <b> & 日本"}"""))).IsOk);
        }

        await using var read = _database.CreateContext();
        Assert.Equal("""{"note":"café <b> & 日本"}""", (await read.UserPreferences.SingleAsync()).Json);
    }

    private static JsonObject Object(string json) => JsonNode.Parse(json)!.AsObject();
}
