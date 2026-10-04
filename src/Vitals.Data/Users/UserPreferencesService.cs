using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Data.Entities;

namespace Vitals.Data.Users;

/// <summary>
/// A user's preferences (spec 4.5): one JSON object per user. The server checks only the keys it knows, theme and
/// pageSizes, and keeps every other key as the client sent it, so the client can add preferences without a server
/// change. An update replaces the whole object. Unreadable stored values fall back to the defaults.
/// </summary>
public sealed class UserPreferencesService(VitalsDbContext db)
{
    public const string ThemeKey = "theme";
    public const string PageSizesKey = "pageSizes";
    public const string DefaultTheme = "system";
    public const int MinPageSize = 1;
    public const int MaxPageSize = 200;

    /// <summary>The longest preferences object accepted, as JSON text.</summary>
    public const int MaxJsonLength = 16_000;

    private static readonly JsonSerializerOptions StorageOptions = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static IReadOnlyList<string> Themes { get; } = ["system", "light", "dark"];

    /// <summary>The stored preferences with the defaults filled in: theme "system" and no page sizes.</summary>
    public async Task<JsonObject> GetAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var json = await db.UserPreferences.AsNoTracking()
            .Where(p => p.UserId == userId)
            .Select(p => p.Json)
            .SingleOrDefaultAsync(cancellationToken);
        return WithDefaults(Parse(json));
    }

    /// <summary>Validates and stores <paramref name="preferences"/>, replacing what was stored. Returns what GET will return.</summary>
    public async Task<OperationResult<JsonObject>> UpdateAsync(Guid userId, JsonObject preferences, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(preferences);

        // A key that appears twice makes its object throw when it is first used, not when it is parsed, so use every
        // object in the tree now.
        try
        {
            Materialize(preferences);
        }
        catch (ArgumentException)
        {
            return OperationResult<JsonObject>.Invalid("preferences", "Each preference can appear only once.");
        }

        var errors = Validate(preferences);

        // The text is storage, not HTML, so é stays one character instead of six.
        var json = preferences.ToJsonString(StorageOptions);
        if (json.Length > MaxJsonLength)
        {
            errors.Add(new FieldError("preferences", $"Preferences are limited to {MaxJsonLength:N0} characters of JSON."));
        }

        if (errors.Count > 0)
        {
            return OperationResult<JsonObject>.Invalid(errors);
        }

        if (!await db.Users.AnyAsync(u => u.Id == userId, cancellationToken))
        {
            return OperationResult<JsonObject>.NotFound("This user does not exist.");
        }

        await SaveAsync(userId, json, cancellationToken);
        return OperationResult<JsonObject>.Ok(WithDefaults(Parse(json)));
    }

    /// <summary>Last write wins: two first saves at the same moment both insert, so the loser updates the winner's row.</summary>
    private async Task SaveAsync(Guid userId, string json, CancellationToken cancellationToken)
    {
        var row = await db.UserPreferences.SingleOrDefaultAsync(p => p.UserId == userId, cancellationToken);
        if (row is not null)
        {
            row.Json = json;
            await db.SaveChangesAsync(cancellationToken);
            return;
        }

        db.UserPreferences.Add(new UserPreferencesEntity { UserId = userId, Json = json });
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
            var existing = await db.UserPreferences.SingleOrDefaultAsync(p => p.UserId == userId, cancellationToken);
            if (existing is null)
            {
                throw;
            }

            existing.Json = json;
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    private static List<FieldError> Validate(JsonObject preferences)
    {
        var errors = new List<FieldError>();
        if (preferences[ThemeKey] is { } theme && !IsTheme(theme))
        {
            errors.Add(new FieldError(ThemeKey, "Choose system, light or dark."));
        }

        switch (preferences[PageSizesKey])
        {
            case null:
                break;
            case JsonObject sizes:
                errors.AddRange(sizes
                    .Where(size => !IsPageSize(size.Value))
                    .Select(size => new FieldError($"{PageSizesKey}.{size.Key}", $"Use a page size from {MinPageSize} to {MaxPageSize}.")));
                break;
            default:
                errors.Add(new FieldError(PageSizesKey, "Page sizes must be an object that maps a list to its page size."));
                break;
        }

        return errors;
    }

    private static bool IsTheme(JsonNode node) =>
        node.GetValueKind() == JsonValueKind.String && Themes.Contains(node.GetValue<string>(), StringComparer.Ordinal);

    private static bool IsPageSize(JsonNode? node) =>
        node is JsonValue value
        && value.GetValueKind() == JsonValueKind.Number
        && value.TryGetValue<int>(out var size)
        && size is >= MinPageSize and <= MaxPageSize;

    /// <summary>Uses every object in the tree, so a repeated key throws an <see cref="ArgumentException"/> here and not later.</summary>
    private static void Materialize(JsonNode? node)
    {
        switch (node)
        {
            case JsonObject obj:
                _ = obj.Count;
                foreach (var property in obj)
                {
                    Materialize(property.Value);
                }

                break;
            case JsonArray array:
                foreach (var item in array)
                {
                    Materialize(item);
                }

                break;
        }
    }

    /// <summary>The stored object, or an empty one (so the defaults apply) when the text is not JSON, not an object or repeats a key.</summary>
    private static JsonObject Parse(string? json)
    {
        if (json is null)
        {
            return [];
        }

        try
        {
            var parsed = JsonNode.Parse(json) as JsonObject;
            Materialize(parsed);
            return parsed ?? [];
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException)
        {
            return [];
        }
    }

    /// <summary>Fills in a missing or unreadable theme or page-size map, and drops page sizes that break the rules.</summary>
    private static JsonObject WithDefaults(JsonObject preferences)
    {
        if (preferences[ThemeKey] is not { } theme || !IsTheme(theme))
        {
            preferences[ThemeKey] = DefaultTheme;
        }

        if (preferences[PageSizesKey] is JsonObject sizes)
        {
            foreach (var key in sizes.Where(size => !IsPageSize(size.Value)).Select(size => size.Key).ToList())
            {
                sizes.Remove(key);
            }
        }
        else
        {
            preferences[PageSizesKey] = new JsonObject();
        }

        return preferences;
    }
}
