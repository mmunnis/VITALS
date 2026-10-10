using Vitals.Data.Lookups;

namespace Vitals.Api.Contracts;

/// <param name="Uses">Systems with a type or a class; records whose servers name an environment; links of a link type (with link fields).</param>
/// <param name="Records">The records those are on.</param>
public sealed record LookupUsageValueResponse(string Code, int Uses, int Records);

/// <summary>An active system of a class, and what its next review is reckoned from: its last review, or when it was created.</summary>
public sealed record LookupClassReviewResponse(Guid SystemId, string Name, string ClassCode, DateOnly BasedOn, DateOnly NextReviewDue);

/// <summary>
/// What the Lookups page shows beside a list's values: how much each is used (archived records count), the list's last
/// change, and for system classes the active systems' review facts, with <see cref="Today"/> (UTC), so the page can say
/// which reviews a changed cycle moves and which become overdue.
/// </summary>
public sealed record LookupUsageResponse(string Category, IReadOnlyList<LookupUsageValueResponse> Values, UserChange? LastChange, DateOnly Today, IReadOnlyList<LookupClassReviewResponse> Reviews)
{
    public static LookupUsageResponse From(LookupUsageResult result, DateOnly today) => new(
        result.Category,
        result.Values.Select(v => new LookupUsageValueResponse(v.Code, v.Uses, v.Records)).ToList(),
        result.LastChange is { } change ? new UserChange(change.At, change.ById, change.ByName) : null,
        today,
        result.Reviews.Select(r => new LookupClassReviewResponse(r.SystemId, r.Name, r.ClassCode, r.BasedOn, r.NextReviewDue)).ToList());
}

/// <summary>The last change to an admin page's settings: when, by whom (no id when VITALS made it), and what, in a few words.</summary>
public sealed record OverviewChangeResponse(DateTime At, Guid? ById, string ByName, string What);

/// <summary>An account without an email address: "Only mine" is off for it.</summary>
public sealed record OverviewAccountResponse(Guid Id, string UserName, string DisplayName);

/// <param name="WithoutEmail">The active accounts without an email address.</param>
public sealed record OverviewUsersResponse(int Accounts, int Active, IReadOnlyList<AdministratorResponse> Administrators, IReadOnlyList<OverviewAccountResponse> WithoutEmail, OverviewChangeResponse? LastChange);

/// <param name="NotOffered">Values not offered for new records.</param>
public sealed record OverviewLookupsResponse(int Lists, int Values, int NotOffered, OverviewChangeResponse? LastChange);

/// <param name="Templates">Templates in use (not archived).</param>
/// <param name="RecordsOnOlderVersion">Active records on an older version of their template than its newest.</param>
public sealed record OverviewTemplatesResponse(int Templates, int RecordsOnOlderVersion, OverviewChangeResponse? LastChange);

public sealed record OverviewSettingsResponse(string? OrganizationName, int DefaultReviewCycleDays, string? PublicAddress, OverviewChangeResponse? LastChange);

public sealed record OverviewExportThemeResponse(string Accent, string Paper, OverviewChangeResponse? LastChange);

public sealed record OverviewRemindersResponse(bool Enabled, ReminderStatusResponse Status, OverviewChangeResponse? LastChange);

/// <param name="Active">Active accounts.</param>
/// <param name="Linked">Active accounts linked to Microsoft.</param>
public sealed record OverviewSignInResponse(Vitals.Data.Settings.AuthMode Mode, int Active, int Linked, SignInMomentResponse? LastMicrosoftSignIn, OverviewChangeResponse? LastChange);

/// <summary>
/// The Administration overview (the admin screens spec, 3.1): what each admin page holds, live, and who changed it last,
/// as of <see cref="At"/>.
/// </summary>
public sealed record AdminOverviewResponse(
    OverviewUsersResponse Users,
    OverviewSignInResponse SignIn,
    OverviewLookupsResponse Lookups,
    OverviewTemplatesResponse Templates,
    OverviewSettingsResponse Settings,
    OverviewExportThemeResponse ExportTheme,
    OverviewRemindersResponse Reminders,
    DateTime At);
