using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc;

namespace Vitals.Api.Tests.Support;

/// <summary>Requests and readers the record tests share. Bodies are plain JSON, as a client sends them.</summary>
public static class RecordApi
{
    /// <summary>A name no other test uses (system names are unique among active systems).</summary>
    public static string UniqueName(string prefix) => $"{prefix} {Guid.NewGuid():N}"[..(prefix.Length + 9)];

    public static JsonObject NewSystem(Guid templateId, string? name = null) => new()
    {
        ["name"] = name ?? UniqueName("System"),
        ["typeCode"] = "Vended",
        ["classCode"] = "A",
        ["templateId"] = templateId,
    };

    public static async Task<JsonObject> CreateSystemAsync(this ApiSession session, Guid templateId, string? name = null)
    {
        var response = await session.Client.PostAsJsonAsync("/api/v1/systems", NewSystem(templateId, name));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.JsonAsync();
    }

    /// <summary>What a client sends back to save a record it read: the write model's members, with the stamp it read.</summary>
    public static JsonObject UpdateOf(JsonObject record)
    {
        string[] members = record["kind"]!.GetValue<string>() == "system"
            ? ["name", "shortDescription", "aliases", "typeCode", "classCode", "ownerName", "ownerEmail", "values", "extraSections", "extraFields", "concurrencyStamp"]
            : ["name", "shortDescription", "aliases", "typeCode", "ownerName", "ownerEmail", "values", "extraSections", "extraFields", "concurrencyStamp"];
        var update = new JsonObject();
        foreach (var member in members)
        {
            update[member] = record[member]?.DeepClone();
        }

        return update;
    }

    /// <summary>A body sent exactly as written, for JSON a <see cref="JsonObject"/> cannot hold (a repeated key).</summary>
    public static StringContent RawJson(string json) => new(json, Encoding.UTF8, "application/json");

    public static Guid Id(this JsonNode node) => node["id"]!.GetValue<Guid>();

    public static Guid Stamp(this JsonNode node) => node["concurrencyStamp"]!.GetValue<Guid>();

    public static async Task<JsonObject> JsonAsync(this HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonObject>())!;

    public static async Task<JsonArray> JsonArrayAsync(this HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonArray>())!;

    /// <summary>The errors of a 400 validation problem, keyed by path.</summary>
    public static async Task<IDictionary<string, string[]>> ErrorsAsync(this HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ValidationProblemDetails>())!.Errors;
    }

    /// <summary>A problem response with the expected status, as JSON (title, status and any extensions).</summary>
    public static async Task<JsonObject> ProblemAsync(this HttpResponseMessage response, HttpStatusCode status)
    {
        Assert.Equal(status, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonObject>())!;
    }

    /// <summary>The title of a problem response with the expected status.</summary>
    public static async Task<string> ProblemTitleAsync(this HttpResponseMessage response, HttpStatusCode status)
    {
        Assert.Equal(status, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ProblemDetails>())!.Title!;
    }
}
