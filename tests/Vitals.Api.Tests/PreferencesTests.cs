using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Data;
using Vitals.Data.Entities;
using Vitals.Api.Auth;
using Vitals.Api.Tests.Support;

namespace Vitals.Api.Tests;

public class PreferencesTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Fact]
    public async Task A_new_user_gets_the_default_preferences()
    {
        var session = await ReaderAsync();

        var preferences = await session.Client.GetStringAsync("/api/v1/me/preferences");

        Assert.Equal("""{"theme":"system","pageSizes":{}}""", preferences);
    }

    [Fact]
    public async Task Preferences_round_trip_with_unknown_keys_kept()
    {
        var session = await ReaderAsync();
        const string sent = """{"theme":"dark","pageSizes":{"systems":50},"sidebar":{"collapsed":true}}""";

        var put = await session.Client.PutAsync("/api/v1/me/preferences", Json(sent));

        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        Assert.Equal(sent, await put.Content.ReadAsStringAsync());
        Assert.Equal(sent, await session.Client.GetStringAsync("/api/v1/me/preferences"));
    }

    [Fact]
    public async Task Each_user_has_their_own_preferences()
    {
        var first = await ReaderAsync();
        var second = await ReaderAsync();

        await first.Client.PutAsync("/api/v1/me/preferences", Json("""{"theme":"light"}"""));

        Assert.Equal("""{"theme":"system","pageSizes":{}}""", await second.Client.GetStringAsync("/api/v1/me/preferences"));
    }

    [Fact]
    public async Task Invalid_preferences_are_a_validation_problem_keyed_by_path()
    {
        var session = await ReaderAsync();

        var response = await session.Client.PutAsync("/api/v1/me/preferences", Json("""{"theme":"blue","pageSizes":{"systems":500}}"""));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Equal(["Choose system, light or dark."], problem!.Errors["theme"]);
        Assert.Equal(["Use a page size from 1 to 200."], problem.Errors["pageSizes.systems"]);
        Assert.Equal("""{"theme":"system","pageSizes":{}}""", await session.Client.GetStringAsync("/api/v1/me/preferences"));
    }

    [Fact]
    public async Task A_key_sent_twice_is_a_validation_problem_not_a_server_error()
    {
        var session = await ReaderAsync();

        var response = await session.Client.PutAsync("/api/v1/me/preferences", Json("""{"theme":"dark","theme":"light"}"""));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Equal(["Each preference can appear only once."], problem!.Errors["preferences"]);
    }

    [Fact]
    public async Task A_key_sent_twice_inside_page_sizes_is_a_validation_problem()
    {
        var session = await ReaderAsync();

        var response = await session.Client.PutAsync("/api/v1/me/preferences", Json("""{"pageSizes":{"a":1,"a":2}}"""));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Equal(["Each preference can appear only once."], problem!.Errors["preferences"]);
    }

    [Fact]
    public async Task A_stored_row_with_a_repeated_key_reads_as_the_defaults()
    {
        var user = await factory.CreateUserAsync(FactoryExtensions.NewUserName("dupes"), Roles.Reader);
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<VitalsDbContext>();
            db.UserPreferences.Add(new UserPreferencesEntity { UserId = user.Id, Json = """{"pageSizes":{"a":1,"a":2}}""" });
            await db.SaveChangesAsync();
        }

        var session = await ApiSession.SignInAsync(factory, user.UserName!, VitalsApiFactory.UserPassword);
        var response = await session.Client.GetAsync("/api/v1/me/preferences");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("""{"theme":"system","pageSizes":{}}""", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Saving_preferences_needs_the_antiforgery_token()
    {
        var session = await ReaderAsync();
        session.SendXsrfHeader = false;

        var response = await session.Client.PutAsync("/api/v1/me/preferences", Json("""{"theme":"dark"}"""));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Concurrent_reads_and_saves_all_succeed()
    {
        var sessions = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => ReaderAsync()));

        var responses = await Task.WhenAll(sessions.SelectMany(session => Enumerable.Range(0, 5).Select(i => Task.Run(() => i % 2 == 0
            ? session.Client.PutAsJsonAsync("/api/v1/me/preferences", new { theme = "dark", pageSizes = new { systems = 10 + i } })
            : session.Client.GetAsync("/api/v1/me/preferences")))));

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
    }

    private async Task<ApiSession> ReaderAsync()
    {
        var user = await factory.CreateUserAsync(FactoryExtensions.NewUserName("reader"), Roles.Reader);
        return await ApiSession.SignInAsync(factory, user.UserName!, VitalsApiFactory.UserPassword);
    }

    private static StringContent Json(string json) => new(json, Encoding.UTF8, "application/json");
}
