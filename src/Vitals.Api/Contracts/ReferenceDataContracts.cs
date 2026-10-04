using Vitals.Core.Fields;
using Vitals.Data.Lookups;
using Vitals.Data.Settings;

namespace Vitals.Api.Contracts;

/// <param name="ReviewCycleDays">SystemClass only: days between reviews of systems of this class.</param>
/// <param name="InverseLabel">LinkType only: the label for the other end of a link ("Required by" for "Depends on").</param>
public sealed record LookupValueResponse(string Code, string Label, int SortOrder, bool IsActive, int? ReviewCycleDays, string? InverseLabel)
{
    public static LookupValueResponse From(LookupValue v) => new(v.Code, v.Label, v.SortOrder, v.IsActive, v.ReviewCycleDays, v.InverseLabel);
}

/// <summary>
/// Every value of a lookup category, active and inactive, by sort order. Forms offer only the active ones; inactive
/// codes stay valid on the records that hold them. Send <see cref="Version"/> back when replacing the category.
/// </summary>
public sealed record LookupListResponse(string Category, IReadOnlyList<LookupValueResponse> Values, long Version)
{
    public static LookupListResponse From(LookupList list) =>
        new(list.Category, list.Values.Select(LookupValueResponse.From).ToList(), list.Version);
}

/// <summary>One value of a category being replaced. Every member is sent, as read (null where it does not apply).</summary>
public sealed record LookupValueRequest
{
    public required string Code { get; init; }

    public required string Label { get; init; }

    public required int SortOrder { get; init; }

    public required bool IsActive { get; init; }

    /// <summary>SystemClass only; null elsewhere.</summary>
    public required int? ReviewCycleDays { get; init; }

    /// <summary>Required for LinkType; null elsewhere.</summary>
    public required string? InverseLabel { get; init; }

    public LookupValue ToValue() => new(Code, Label, SortOrder, IsActive, ReviewCycleDays, InverseLabel);
}

/// <summary>
/// Replaces every value of a category. Start from the list GET returns, which includes inactive values: a code left
/// out is deleted, or refused (409) while in use. A stale version is also a 409, carrying <c>currentVersion</c>. Errors are keyed <c>values[i].code</c> and so on.
/// </summary>
public sealed record ReplaceLookupsRequest
{
    public required IReadOnlyList<LookupValueRequest?> Values { get; init; }

    /// <summary>The version the administrator read.</summary>
    public required long ExpectedVersion { get; init; }

    /// <summary>A save replaces the whole category, so values sent as null are refused rather than read as empty.</summary>
    public IReadOnlyList<FieldError> Problems() =>
        Values is null ? [new FieldError("values", "Send the category's values.")] : [];

    public IReadOnlyList<LookupValue?> ToValues() => Values.Select(v => v?.ToValue()).ToList();
}

/// <param name="DefaultReviewCycleDays">Days between reviews when a system's class has no cycle of its own.</param>
/// <param name="ExpiryReminderWindows">Days before an expiry date that reminders go out, longest first.</param>
/// <param name="Version">Send it back when updating.</param>
public sealed record SettingsResponse(int DefaultReviewCycleDays, IReadOnlyList<int> ExpiryReminderWindows, long Version)
{
    public static SettingsResponse From(SettingsSnapshot snapshot) =>
        new(snapshot.Values.DefaultReviewCycleDays, snapshot.Values.ExpiryReminderWindows, snapshot.Version);
}

/// <summary>Every setting, with the version the administrator read. Errors are keyed by these property names.</summary>
public sealed record UpdateSettingsRequest
{
    public required int DefaultReviewCycleDays { get; init; }

    public required IReadOnlyList<int> ExpiryReminderWindows { get; init; }

    public required long ExpectedVersion { get; init; }

    public AppSettingsValues ToValues() => new(DefaultReviewCycleDays, ExpiryReminderWindows);
}
