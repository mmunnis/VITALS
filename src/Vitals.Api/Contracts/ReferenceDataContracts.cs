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
/// <param name="OrganizationName">The organization's name, shown on the sign-in page, the dashboard and every record's plate; null when there is none.</param>
/// <param name="PublicAddress">The address people use to reach VITALS (https://host, nothing after it): every link in an email starts with it.</param>
/// <param name="PublicAddressConfigured">The server's configuration sets the public address, so a save leaves it as it is.</param>
/// <param name="SignInRetentionDays">How many days sign-in activity is kept in the audit log (30 to 3,650).</param>
/// <param name="Version">Send it back when updating.</param>
public sealed record SettingsResponse(int DefaultReviewCycleDays, IReadOnlyList<int> ExpiryReminderWindows, string? OrganizationName, string? PublicAddress, bool PublicAddressConfigured, int SignInRetentionDays, long Version)
{
    public static SettingsResponse From(SettingsSnapshot snapshot) =>
        new(
            snapshot.Values.DefaultReviewCycleDays,
            snapshot.Values.ExpiryReminderWindows,
            snapshot.Values.OrganizationName,
            snapshot.Values.PublicAddress,
            snapshot.PublicAddressConfigured,
            snapshot.Values.SignInRetentionDays,
            snapshot.Version);
}

/// <summary>Every setting, with the version the administrator read. Errors are keyed by these property names.</summary>
public sealed record UpdateSettingsRequest
{
    public required int DefaultReviewCycleDays { get; init; }

    public required IReadOnlyList<int> ExpiryReminderWindows { get; init; }

    /// <summary>One line of at most 80 characters; null or empty for none.</summary>
    public required string? OrganizationName { get; init; }

    /// <summary>
    /// http or https and a host (and a port), nothing after it: VITALS answers at the root of its address. Null or empty
    /// for none, which reminders can't be on without. Ignored when the configuration sets it.
    /// </summary>
    public required string? PublicAddress { get; init; }

    /// <summary>"Keep sign-in activity for", in days: 30 to 3,650. Left out, it stays as it is.</summary>
    public int? SignInRetentionDays { get; init; }

    public required long ExpectedVersion { get; init; }

    /// <param name="keptDays">The days sign-in activity is kept for now, kept when the request leaves them out.</param>
    public AppSettingsValues ToValues(int keptDays) => new(DefaultReviewCycleDays, ExpiryReminderWindows, OrganizationName, PublicAddress, SignInRetentionDays ?? keptDays);
}

/// <param name="Name">The organization's name, or null when Settings has none.</param>
public sealed record OrganizationResponse(string? Name);
