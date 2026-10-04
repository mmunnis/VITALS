using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Vitals.Api.Auth;
using Vitals.Api.Tests.Support;
using Vitals.Data;

namespace Vitals.Api.Tests;

public class SecretEndpointsTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    private const string Value = "Northwind-API-7f3a9c";

    [Fact]
    public async Task An_editor_stores_a_value_reads_that_it_is_stored_and_reveals_it()
    {
        var (editor, system, apiKey, _) = await SystemWithSecretsAsync();

        var set = await editor.Client.PutAsJsonAsync(Url(system, "apiKey", apiKey), new { value = Value });

        Assert.Equal(HttpStatusCode.NoContent, set.StatusCode);
        var read = (await editor.Client.GetFromJsonAsync<JsonObject>($"/api/v1/systems/{system.Id()}"))!;
        Assert.True(read["values"]!["apiKey"]!["hasStoredValue"]!.GetValue<bool>());
        Assert.False(read["values"]!["secrets"]![0]!["hasStoredValue"]!.GetValue<bool>());
        Assert.Equal(system.Stamp(), read.Stamp());
        var reveal = await editor.Client.PostAsync($"{Url(system, "apiKey", apiKey)}/reveal", content: null);
        Assert.Equal(HttpStatusCode.OK, reveal.StatusCode);
        Assert.Equal(Value, (await reveal.JsonAsync())["value"]!.GetValue<string>());
        Assert.True(reveal.Headers.CacheControl!.NoStore);
    }

    [Fact]
    public async Task A_list_item_holds_a_value_and_clearing_it_removes_the_value()
    {
        var (editor, system, _, sftp) = await SystemWithSecretsAsync();
        await editor.Client.PutAsJsonAsync(Url(system, "secrets", sftp), new { value = Value });

        var cleared = await editor.Client.DeleteAsync(Url(system, "secrets", sftp));

        Assert.Equal(HttpStatusCode.NoContent, cleared.StatusCode);
        var read = (await editor.Client.GetFromJsonAsync<JsonObject>($"/api/v1/systems/{system.Id()}"))!;
        Assert.False(read["values"]!["secrets"]![0]!["hasStoredValue"]!.GetValue<bool>());
        Assert.Equal(
            "No value is stored for this secret.",
            await (await editor.Client.PostAsync($"{Url(system, "secrets", sftp)}/reveal", content: null)).ProblemTitleAsync(HttpStatusCode.NotFound));
    }

    [Fact]
    public async Task A_secret_that_is_not_in_the_saved_record_is_not_found()
    {
        var (editor, system, apiKey, _) = await SystemWithSecretsAsync();
        const string missing = "This secret is not in the saved record. Save the record first, then set its value.";

        Assert.Equal(missing, await (await editor.Client.PutAsJsonAsync(Url(system, "apiKey", Guid.NewGuid()), new { value = Value })).ProblemTitleAsync(HttpStatusCode.NotFound));
        Assert.Equal(missing, await (await editor.Client.PutAsJsonAsync(Url(system, "vendorName", apiKey), new { value = Value })).ProblemTitleAsync(HttpStatusCode.NotFound));
        Assert.Equal(missing, await (await editor.Client.DeleteAsync(Url(system, "apiKey", Guid.NewGuid()))).ProblemTitleAsync(HttpStatusCode.NotFound));
        Assert.Equal(
            "This system or component does not exist.",
            await (await editor.Client.PostAsync($"/api/v1/records/{Guid.NewGuid()}/secrets/apiKey/{apiKey}/reveal", content: null)).ProblemTitleAsync(HttpStatusCode.NotFound));
    }

    [Fact]
    public async Task An_empty_or_missing_value_is_a_validation_problem()
    {
        var (editor, system, apiKey, _) = await SystemWithSecretsAsync();

        var errors = await (await editor.Client.PutAsJsonAsync(Url(system, "apiKey", apiKey), new { value = "" })).ErrorsAsync();
        var missing = await editor.Client.PutAsJsonAsync(Url(system, "apiKey", apiKey), new { });

        Assert.Equal(["Enter the secret's value. To remove it, clear it instead."], errors["value"]);
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
    }

    [Fact]
    public async Task Readers_can_do_nothing_with_values_and_editors_need_the_antiforgery_token()
    {
        var (editor, system, apiKey, _) = await SystemWithSecretsAsync();
        await editor.Client.PutAsJsonAsync(Url(system, "apiKey", apiKey), new { value = Value });
        var reader = await ApiSession.WithRoleAsync(factory, Roles.Reader);

        Assert.Equal(HttpStatusCode.Forbidden, (await reader.Client.PostAsync($"{Url(system, "apiKey", apiKey)}/reveal", content: null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reader.Client.PutAsJsonAsync(Url(system, "apiKey", apiKey), new { value = "x" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reader.Client.DeleteAsync(Url(system, "apiKey", apiKey))).StatusCode);
        editor.SendXsrfHeader = false;
        Assert.Equal(AntiforgeryMiddleware.Title, await (await editor.Client.PostAsync($"{Url(system, "apiKey", apiKey)}/reveal", content: null)).ProblemTitleAsync(HttpStatusCode.BadRequest));
    }

    [Fact]
    public async Task Administrators_can_reveal()
    {
        var (editor, system, apiKey, _) = await SystemWithSecretsAsync();
        await editor.Client.PutAsJsonAsync(Url(system, "apiKey", apiKey), new { value = Value });
        var admin = await ApiSession.AdminAsync(factory);

        var reveal = await admin.Client.PostAsync($"{Url(system, "apiKey", apiKey)}/reveal", content: null);

        Assert.Equal(Value, (await reveal.JsonAsync())["value"]!.GetValue<string>());
    }

    [Fact]
    public async Task Archived_records_refuse_changes_but_values_can_still_be_revealed()
    {
        var (editor, system, apiKey, _) = await SystemWithSecretsAsync();
        await editor.Client.PutAsJsonAsync(Url(system, "apiKey", apiKey), new { value = Value });
        await editor.Client.DeleteAsync($"/api/v1/systems/{system.Id()}");
        const string archived = "This record is archived. Restore it before changing its secrets.";

        Assert.Equal(archived, await (await editor.Client.PutAsJsonAsync(Url(system, "apiKey", apiKey), new { value = "x" })).ProblemTitleAsync(HttpStatusCode.Conflict));
        Assert.Equal(archived, await (await editor.Client.DeleteAsync(Url(system, "apiKey", apiKey))).ProblemTitleAsync(HttpStatusCode.Conflict));
        Assert.Equal(HttpStatusCode.OK, (await editor.Client.PostAsync($"{Url(system, "apiKey", apiKey)}/reveal", content: null)).StatusCode);
    }

    [Theory]
    [InlineData("a key that is no longer configured")]
    [InlineData("a changed tag")]
    public async Task A_value_that_cannot_be_read_is_a_409_and_is_not_revealed(string damage)
    {
        var (editor, system, apiKey, _) = await SystemWithSecretsAsync();
        await editor.Client.PutAsJsonAsync(Url(system, "apiKey", apiKey), new { value = Value });
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<VitalsDbContext>();
            var row = await db.SecretValues.SingleAsync(s => s.RecordId == system.Id());
            if (damage == "a changed tag")
            {
                row.Tag = [.. row.Tag.Select((b, i) => i == 0 ? (byte)(b ^ 0x01) : b)];
            }
            else
            {
                row.KeyId = "retired";
            }

            await db.SaveChangesAsync();
        }

        var reveal = await editor.Client.PostAsync($"{Url(system, "apiKey", apiKey)}/reveal", content: null);

        Assert.Equal(
            "This value cannot be read with the keys the server has. An administrator can find the reason in the server's log.",
            await reveal.ProblemTitleAsync(HttpStatusCode.Conflict));
        Assert.DoesNotContain(Value, await reveal.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        var admin = await ApiSession.AdminAsync(factory);
        var events = (await admin.Client.GetFromJsonAsync<JsonObject>($"/api/v1/audit?pageSize=200&recordId={system.Id()}&action=reveal"))!;
        Assert.Empty(events["items"]!.AsArray());
    }

    [Fact]
    public async Task A_save_ignores_has_stored_value_and_removing_a_secret_deletes_its_value()
    {
        var (editor, system, _, sftp) = await SystemWithSecretsAsync();
        await editor.Client.PutAsJsonAsync(Url(system, "secrets", sftp), new { value = Value });
        var read = (await editor.Client.GetFromJsonAsync<JsonObject>($"/api/v1/systems/{system.Id()}"))!;
        var update = RecordApi.UpdateOf(read);
        update["values"]!["apiKey"]!["hasStoredValue"] = true;
        update["values"]!["secrets"] = new JsonArray();

        var saved = await (await editor.Client.PutAsJsonAsync($"/api/v1/systems/{system.Id()}", update)).JsonAsync();

        Assert.False(saved["values"]!["apiKey"]!["hasStoredValue"]!.GetValue<bool>());
        Assert.Null(saved["values"]!["secrets"]);
        var restored = RecordApi.UpdateOf(saved);
        restored["values"]!["secrets"] = new JsonArray(new JsonObject { ["id"] = sftp, ["name"] = "svc_harbor_sftp" });
        var again = await (await editor.Client.PutAsJsonAsync($"/api/v1/systems/{system.Id()}", restored)).JsonAsync();
        Assert.False(again["values"]!["secrets"]![0]!["hasStoredValue"]!.GetValue<bool>());
        Assert.Equal(
            "No value is stored for this secret.",
            await (await editor.Client.PostAsync($"{Url(system, "secrets", sftp)}/reveal", content: null)).ProblemTitleAsync(HttpStatusCode.NotFound));
    }

    [Fact]
    public async Task The_value_never_appears_in_record_reads_or_in_the_logs()
    {
        var logs = new LogCollector();
        // Every category at every level, so request, EF and app logging would all show a leak.
        var traced = factory.WithWebHostBuilder(builder => builder.ConfigureLogging(logging => logging.AddProvider(logs).AddFilter<LogCollector>(null, LogLevel.Trace)));
        var (editor, system, apiKey, _) = await SystemWithSecretsAsync(traced);

        await editor.Client.PutAsJsonAsync(Url(system, "apiKey", apiKey), new { value = Value });
        var revealed = await (await editor.Client.PostAsync($"{Url(system, "apiKey", apiKey)}/reveal", content: null)).JsonAsync();
        var read = await editor.Client.GetStringAsync($"/api/v1/systems/{system.Id()}");

        Assert.Equal(Value, revealed["value"]!.GetValue<string>());
        Assert.DoesNotContain(Value, read, StringComparison.Ordinal);
        Assert.Contains(logs.Entries, e => e.Category.StartsWith("Microsoft.EntityFrameworkCore.Database.Command", StringComparison.Ordinal));
        Assert.Contains(logs.Entries, e => e.Category.StartsWith("Microsoft.AspNetCore.Hosting", StringComparison.Ordinal) && e.Level == LogLevel.Information);
        Assert.DoesNotContain(logs.Entries, e => e.Message.Contains(Value, StringComparison.Ordinal) || (e.Exception?.ToString().Contains(Value, StringComparison.Ordinal) ?? false));
    }

    private static string Url(JsonObject system, string fieldKey, Guid valueId) => $"/api/v1/records/{system.Id()}/secrets/{fieldKey}/{valueId}";

    /// <summary>A system with two record-only secret fields: a single secret (apiKey) and a list of secrets (secrets).</summary>
    private async Task<(ApiSession Editor, JsonObject System, Guid ApiKey, Guid Sftp)> SystemWithSecretsAsync(WebApplicationFactory<Program>? host = null)
    {
        host ??= factory;
        var templates = await host.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(host, Roles.Editor);
        var (apiKey, sftp) = (Guid.CreateVersion7(), Guid.CreateVersion7());
        var request = RecordApi.NewSystem(templates.System);
        request["values"] = new JsonObject
        {
            ["apiKey"] = new JsonObject { ["id"] = apiKey, ["name"] = "Northwind API key" },
            ["secrets"] = new JsonArray(new JsonObject { ["id"] = sftp, ["name"] = "svc_harbor_sftp" }),
        };
        request["extraFields"] = new JsonArray(
            new JsonObject { ["key"] = "apiKey", ["section"] = "vendor", ["label"] = "API key", ["type"] = "secret" },
            new JsonObject { ["key"] = "secrets", ["section"] = "vendor", ["label"] = "Secrets", ["type"] = "list", ["settings"] = new JsonObject { ["itemType"] = "secret" } });
        var created = await editor.Client.PostAsJsonAsync("/api/v1/systems", request);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        return (editor, await created.JsonAsync(), apiKey, sftp);
    }
}
