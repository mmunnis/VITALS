using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Vitals.Api.Contracts;
using Vitals.Data;
using Vitals.Data.Audit;
using Vitals.Data.Entities;

namespace Vitals.Api.Audit;

/// <summary>
/// The Audit log as CSV (the audit history spec, 3.2 and 4; choice 10): every event the filters match, newest first, one
/// row per changed field (one per event for sign-in activity and other actions), with when (UTC), who, area, action,
/// what, field, old and new. Secrets stay redacted, as the log holds them. A cell that starts with <c>=</c>, <c>+</c>,
/// <c>-</c>, <c>@</c>, a tab or a carriage return gets a leading apostrophe, so a spreadsheet shows it rather than runs it.
/// It streams, with no row limit; the download is logged as an Export once its last row is written, so a download that
/// broke off isn't.
/// </summary>
public sealed partial class AuditCsv(VitalsDbContext db, AuditNames names, ICurrentUser user, TimeProvider clock)
{
    public const string ContentType = "text/csv; charset=utf-8";

    /// <summary>How many events are read and named at a time.</summary>
    public const int Batch = 500;

    public static readonly string[] Columns = ["When", "Who", "Area", "Action", "What", "Field", "Old", "New"];

    private static readonly char[] Formula = ['=', '+', '-', '@', '\t', '\r'];

    /// <summary>Plain words for the properties events record, where the key alone doesn't say it.</summary>
    private static readonly Dictionary<string, string> Properties = new(StringComparer.Ordinal)
    {
        ["shortDescription"] = "Description",
        ["aliases"] = "Also known as",
        ["typeCode"] = "Type",
        ["classCode"] = "Class",
        ["ownerName"] = "Owner",
        ["ownerEmail"] = "Owner’s email",
        ["parentComponentId"] = "Part of",
        ["nextReviewDue"] = "Next review due",
        ["lastReviewedAt"] = "Last reviewed",
        ["isArchived"] = "Archived",
        ["templateVersion"] = "Template version",
        ["displayName"] = "Name",
        ["userName"] = "User name",
        ["isActive"] = "Active",
        ["lockoutEnd"] = "Locked out until",
        ["with"] = "Method",
        ["ip"] = "IP address",
        ["userAgent"] = "Browser",
        ["fileName"] = "File name",
        ["linkTypeCode"] = "Link type",
        ["toRecordId"] = "To",
        ["fromRecordId"] = "From",
        ["extraFields"] = "Fields added to this record",
        ["extraSections"] = "Sections added to this record",
    };

    /// <summary>The file's name: the day it was made.</summary>
    public string FileName => $"vitals-audit-{DateOnly.FromDateTime(clock.GetLocalNow().DateTime):yyyy-MM-dd}.csv";

    /// <summary>Writes the CSV of the events <paramref name="filter"/> matches to <paramref name="response"/>, then logs the download.</summary>
    public async Task WriteAsync(HttpResponse response, AuditLogFilter filter, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(response);
        ArgumentNullException.ThrowIfNull(filter);
        var fileName = FileName;
        var until = clock.GetUtcNow().UtcDateTime;
        var events = (await filter.ApplyAsync(db.AuditEvents.AsNoTracking(), db, cancellationToken)).Where(e => e.At <= until);
        response.ContentType = ContentType;
        response.Headers.ContentDisposition = $"attachment; filename=\"{fileName}\"";
        response.Headers.CacheControl = "no-store";

        var rows = 0;
        await using (var writer = new StreamWriter(response.Body, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true), leaveOpen: true))
        {
            await WriteRowAsync(writer, Columns);
            for (var skip = 0; ; skip += Batch)
            {
                var batch = await events.OrderByDescending(e => e.At).ThenByDescending(e => e.Id).Skip(skip).Take(Batch).ToListAsync(cancellationToken);
                if (batch.Count == 0)
                {
                    break;
                }

                var named = await names.ReadAsync(batch, batch.Select(e => e.UserId), cancellationToken);
                foreach (var e in batch)
                {
                    foreach (var row in Rows(e, named.Event(e)))
                    {
                        await WriteRowAsync(writer, row);
                        rows++;
                    }
                }

                await writer.FlushAsync(cancellationToken);
            }
        }

        await response.Body.FlushAsync(cancellationToken);

        // The download is complete: it goes in the log under Exports, with the filters it used.
        db.AuditEvents.Add(new AuditEventEntity
        {
            At = clock.GetUtcNow().UtcDateTime,
            UserId = user.UserId,
            UserName = string.IsNullOrWhiteSpace(user.DisplayName) ? "Unknown user" : user.DisplayName,
            EntityType = AuditEntityTypes.AuditLog,
            EntityId = "csv",
            Action = AuditAction.Export,
            Changes = new JsonObject
            {
                ["format"] = "csv",
                ["fileName"] = fileName,
                ["rows"] = rows,
                ["filters"] = Filters(filter),
            }.ToJsonString(),
        });
        await db.SaveChangesAsync(CancellationToken.None);
    }

    /// <summary>A cell as a spreadsheet should take it: formulas made harmless, then quoted when it needs to be.</summary>
    public static string Cell(string? value)
    {
        var text = value ?? string.Empty;
        if (text.Length > 0 && Formula.Contains(text[0]))
        {
            text = "'" + text;
        }

        return text.IndexOfAny([',', '"', '\n', '\r']) >= 0 ? $"\"{text.Replace("\"", "\"\"", StringComparison.Ordinal)}\"" : text;
    }

    private static Task WriteRowAsync(StreamWriter writer, IEnumerable<string?> cells) => writer.WriteAsync(string.Join(',', cells.Select(Cell)) + "\r\n");

    /// <summary>An event's rows: one per changed field, or one for an action.</summary>
    private static IEnumerable<string?[]> Rows(AuditEventEntity e, AuditSaveEventResponse described)
    {
        var who = e.UserId is not null ? e.UserName : e.EntityType == AuditEntityTypes.SignIn ? "No account" : "VITALS";
        string?[] Row(string? field, string? old, string? current) =>
            [e.At.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture), who, AuditWords.Area(described.Area), AuditWords.Action(e.Action), described.What, field, old, current];

        var changes = described.Changes;
        var paired = changes.Where(c => c.Value is JsonObject pair && (pair.ContainsKey("old") || pair.ContainsKey("new") || pair.ContainsKey("redacted"))).ToList();
        var rows = new List<string?[]>();
        if (changes["document"] is JsonObject document)
        {
            var labels = described.Fields.ToDictionary(f => f.Key, f => f);
            foreach (var (key, value) in document["values"] as JsonObject ?? [])
            {
                var field = labels.GetValueOrDefault(key);
                var label = field is null ? key : field.Section is { } section ? $"{section} › {field.Label}" : field.Label;
                var rich = field?.Type == "richText";
                rows.Add(Row(label, Text(value?["old"], rich), Text(value?["new"], rich)));
            }

            foreach (var part in new[] { "extraFields", "extraSections" }.Where(document.ContainsKey))
            {
                rows.Add(Row(Properties[part], Text(document[part]?["old"]), Text(document[part]?["new"])));
            }
        }

        if (paired.Count > 0 && paired.Count == changes.Count(c => c.Key != "document"))
        {
            foreach (var (key, value) in paired.Where(p => p.Key != "document"))
            {
                rows.Add(value is JsonObject secret && secret.ContainsKey("redacted")
                    ? Row(Label(key), null, "(not recorded)")
                    : Row(Label(key), Text(value!["old"]), Text(value["new"])));
            }
        }
        else if (changes.Any(c => c.Key != "document"))
        {
            // An action (a sign-in, a reveal, an export, the clean-up): what it recorded, in one row.
            rows.Add(Row(null, null, string.Join("; ", changes.Where(c => c.Key != "document").Select(c => $"{Label(c.Key)}: {Text(c.Value)}"))));
        }

        return rows.Count > 0 ? rows : [Row(null, null, null)];
    }

    /// <summary>A property in words: its own name for it, or its key split into words ("defaultReviewCycleDays": "Default review cycle days").</summary>
    private static string Label(string key)
    {
        if (Properties.TryGetValue(key, out var label))
        {
            return label;
        }

        var words = Words().Replace(key, " $1").ToLowerInvariant();
        return words.Length == 0 ? key : char.ToUpperInvariant(words[0]) + words[1..];
    }

    /// <summary>A value as text: words as they are, rich text without its markup, anything else as JSON.</summary>
    private static string? Text(JsonNode? node, bool rich = false) => node switch
    {
        null => null,
        JsonValue value when value.TryGetValue<string>(out var text) => rich ? WebUtility.HtmlDecode(Tags().Replace(Blocks().Replace(text, "\n"), string.Empty)).Trim() : text,
        JsonValue value => value.ToJsonString(),
        _ => node.ToJsonString(new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }),
    };

    private static JsonObject Filters(AuditLogFilter filter)
    {
        var filters = new JsonObject();
        if (filter.Area is { } area)
        {
            filters["area"] = JsonNamingPolicy.CamelCase.ConvertName(area.ToString());
        }

        if (filter.Actions.Count > 0)
        {
            filters["action"] = new JsonArray([.. filter.Actions.Select(a => (JsonNode)JsonNamingPolicy.CamelCase.ConvertName(a.ToString()))]);
        }

        if (filter.UserId is { } userId)
        {
            filters["userId"] = userId;
        }

        if (filter.Who is { } who)
        {
            filters["who"] = JsonNamingPolicy.CamelCase.ConvertName(who.ToString());
        }

        if (filter.Text is { } text)
        {
            filters["q"] = text;
        }

        if (filter.From is { } from)
        {
            filters["from"] = from;
        }

        if (filter.To is { } to)
        {
            filters["to"] = to;
        }

        return filters;
    }

    [GeneratedRegex("(?<=[a-z])([A-Z])")]
    private static partial Regex Words();

    [GeneratedRegex("<[^>]*>")]
    private static partial Regex Tags();

    [GeneratedRegex("</(p|li|h[1-6]|div|pre|blockquote)>|<br\\s*/?>", RegexOptions.IgnoreCase)]
    private static partial Regex Blocks();
}
