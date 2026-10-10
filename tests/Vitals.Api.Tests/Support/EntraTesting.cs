using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Data.Entities;

namespace Vitals.Api.Tests.Support;

/// <summary>Signing in with the fake Microsoft (<see cref="FakeEntra"/>), as a browser does it.</summary>
public static class EntraTesting
{
    public const string AllowedGroup = "3f2a9c1e-7b44-4d0e-9a51-8c6e2f17b3d0";

    /// <summary>A host (with a database of its own) that reaches the fake Microsoft instead of Entra.</summary>
    public static WebApplicationFactory<Program> WithEntra(this WebApplicationFactory<Program> factory, FakeEntra entra, params (string Key, string? Value)[] settings) =>
        factory.With([.. FakeEntra.Configuration, .. settings]).WithWebHostBuilder(builder => builder.ConfigureTestServices(entra.InstallIn));

    /// <summary>Saves the Sign-in settings for the fake's tenant and app, as an Administrator does on the Sign-in page.</summary>
    public static async Task<JsonObject> UseMicrosoftAsync(this ApiSession admin, string mode = "hybrid", params string[] allowedGroups)
    {
        var current = (await admin.Client.GetFromJsonAsync<JsonObject>("/api/v1/settings/sign-in"))!;
        var body = new JsonObject
        {
            ["mode"] = mode,
            ["tenantId"] = FakeEntra.TenantId,
            ["tenantName"] = "Riverton County",
            ["clientId"] = FakeEntra.ClientId,
            ["clientSecret"] = current["clientSecret"]!["set"]!.GetValue<bool>() ? null : FakeEntra.ClientSecret,
            ["allowedGroups"] = new JsonArray([.. allowedGroups.Select(g => (JsonNode)new JsonObject { ["id"] = g })]),
            ["expectedVersion"] = current["version"]!.GetValue<long>(),
        };
        var response = await admin.Client.PutAsJsonAsync("/api/v1/settings/sign-in", body);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<JsonObject>())!;
    }

    /// <summary>
    /// A Microsoft sign-in from start to finish: VITALS sends the browser to Microsoft, <paramref name="who"/> signs in
    /// there, and Microsoft sends it back (to <paramref name="callback"/>, another server behind the same load balancer,
    /// when given). The answer is VITALS's last redirect: where the browser goes next.
    /// </summary>
    public static async Task<HttpResponseMessage> MicrosoftSignInAsync(this ApiSession browser, FakeEntra entra, FakeIdentity who, string returnUrl = "/", ApiSession? callback = null, string? prompt = null)
    {
        var start = await browser.StartMicrosoftAsync(returnUrl, prompt);
        Assert.Equal(HttpStatusCode.Redirect, start.StatusCode);
        var back = entra.SignIn(start.Headers.Location!, who);
        var to = callback ?? browser;
        if (callback is not null)
        {
            callback.Cookies.Add(browser.Cookies.GetAllCookies());
        }

        return await to.Client.GetAsync(back.PathAndQuery);
    }

    public static Task<HttpResponseMessage> StartMicrosoftAsync(this ApiSession browser, string returnUrl = "/", string? prompt = null) =>
        browser.Client.GetAsync($"/api/v1/auth/microsoft?returnUrl={Uri.EscapeDataString(returnUrl)}{(prompt is null ? string.Empty : $"&prompt={prompt}")}");

    /// <summary>An account with an email, made straight through Identity.</summary>
    public static async Task<VitalsUser> CreateUserWithEmailAsync(this WebApplicationFactory<Program> factory, string email, string role, bool active = true)
    {
        var user = await factory.CreateUserAsync(FactoryExtensions.NewUserName("ms"), role);
        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<VitalsUser>>();
        var stored = (await users.FindByIdAsync(user.Id.ToString()))!;
        stored.Email = email;
        stored.IsActive = active;
        Assert.True((await users.UpdateAsync(stored)).Succeeded);
        return stored;
    }
}
