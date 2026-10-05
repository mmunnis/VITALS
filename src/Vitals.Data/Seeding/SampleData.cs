using System.Text.Json.Nodes;
using Vitals.Core.Fields;
using Vitals.Core.Records;
using Vitals.Data.Records;

namespace Vitals.Data.Seeding;

/// <summary>
/// The sample content's dates. The content brief (<c>docs/design-samples/content-brief.md</c>) is written as if today
/// were Saturday, October 3, 2026; every sample date keeps its distance from that day, counted from the real today, so
/// "expires in 6 days" and "122 days overdue" stay true whenever the sample data is added (spec 7).
/// </summary>
public sealed class SampleDates(DateOnly today)
{
    public static readonly DateOnly BriefToday = new(2026, 10, 3);

    public DateOnly Today { get; } = today;

    /// <summary>The date that is as far from today as <paramref name="briefDate"/> is from the brief's today.</summary>
    public DateOnly Shift(DateOnly briefDate) => Today.AddDays(briefDate.DayNumber - BriefToday.DayNumber);

    public DateOnly Shift(int year, int month, int day) => Shift(new DateOnly(year, month, day));

    /// <summary>A moment on a shifted date, in UTC.</summary>
    public DateTime At(int year, int month, int day, int hour) => Shift(year, month, day).ToDateTime(new TimeOnly(hour, 0), DateTimeKind.Utc);

    public string Iso(int year, int month, int day) => Shift(year, month, day).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
}

/// <summary>A sample knowledge entry with the number, author and date the brief gives it.</summary>
public sealed record SampleKnowledgeEntry(
    long Number,
    string Title,
    string? Symptoms,
    string? Cause,
    string Solution,
    IReadOnlyList<string> Tags,
    string Author,
    DateTime CreatedAt);

/// <summary>
/// The sample systems of spec 7, from the content brief: Harbor HR with its three components, six knowledge entries,
/// certificates, secrets and a field added to it only; Permit Portal with a stale review; Keystone Access with a
/// certificate about to expire; and the stub systems the links point at.
/// </summary>
public static class SampleData
{
    /// <summary>svc_harbor_sftp on the Payroll export feed: the one sample secret with a stored value.</summary>
    public static readonly Guid SftpSecretId = Guid.Parse("5eed0000-0000-7000-8000-0000000000a1");

    /// <summary>Obviously fake (spec 7).</summary>
    public const string SftpSecretValue = "not-a-real-password (VITALS sample data)";

    public const string ArchitectureFileName = "harbor-architecture.png";

    public const string HarborHr = "Harbor HR";
    public const string PermitPortal = "Permit Portal";
    public const string KeystoneAccess = "Keystone Access";
    public const string RivertonErp = "Riverton ERP";
    public const string ActiveDirectory = "Active Directory";
    public const string PeopleTrack = "PeopleTrack";
    public const string PayrollExportFeed = "Payroll export feed";
    public const string NightlyRosterSync = "Nightly roster sync";
    public const string SamlSignInConnector = "SAML sign-in connector";
    public const string ManagementConsole = "Management console";

    /// <summary>The PNG attached to Harbor HR, embedded in this assembly.</summary>
    public static Stream OpenArchitectureDiagram() =>
        typeof(SampleData).Assembly.GetManifestResourceStream("Vitals.Data.Seeding.harbor-architecture.png")
        ?? throw new InvalidOperationException("The sample architecture diagram is missing from the Vitals.Data assembly.");

    public static RecordInput HarborHrInput(SampleDates dates) => System(
        HarborHr,
        "Cloud HR and payroll platform used by all 1,900 county employees for time entry, pay, and benefits.",
        SeededTemplates.VendedSystemId,
        "Vended",
        "A",
        ("Dana Whitfield", "dana.whitfield@riverton.example"),
        ["HRIS", "Harbor", "the HR system"],
        $$"""
        {
          "serviceNowCi": { "externalId": "CI0004127", "name": "Harbor HR Production" },
          "longDescription": "<p>Northwind hosts the application. Riverton runs the SAML sign-in connector, the nightly roster sync from the ERP, and the payroll export feed to the bank.</p><p>Most outages that are “ours” involve one of these three components. Vendor-side outages are posted at status.northwind.example.</p>",
          "environments": [
            { "host": "hrapp-p01.corp.riverton.example", "ips": ["10.20.4.11"], "role": "App / SAML connector", "environment": "Production", "url": "https://harbor.riverton.example" },
            { "host": "hrapp-p02.corp.riverton.example", "ips": ["10.20.4.12"], "role": "App / roster sync", "environment": "Production" },
            { "host": "hrsql-p01.corp.riverton.example", "ips": ["10.20.6.30"], "role": "Database (export staging)", "environment": "Production" },
            { "host": "hrapp-i01.corp.riverton.example", "ips": ["10.30.4.11"], "role": "All roles", "environment": "Integration", "url": "https://harbor-int.riverton.example" },
            { "host": "hrapp-d01.corp.riverton.example", "ips": ["10.40.4.11"], "role": "All roles", "environment": "Development" }
          ],
          "supportContacts": [
            { "name": "Dana Whitfield", "role": "System owner", "phone": "x4412", "email": "dana.whitfield@riverton.example", "isInternal": true },
            { "name": "HRIS Team", "role": "Primary support (team)", "phone": "x4400", "email": "hris@riverton.example", "isInternal": true },
            { "name": "Priya Raman", "role": "Payroll lead (business)", "phone": "x4471", "email": "priya.raman@riverton.example", "isInternal": true },
            { "name": "Northwind Support Desk", "role": "Vendor support", "phone": "1-800-555-0142", "directoryUrl": "https://support.northwind.example", "isInternal": false }
          ],
          "vendorName": "Northwind Cloud Systems",
          "supportPortal": { "url": "https://support.northwind.example", "label": "support.northwind.example" },
          "contractNumber": "NW-22-0193",
          "renewalDate": "{{dates.Iso(2027, 6, 30)}}",
          "escalationNotes": "Tier 2 through the support portal, then the account manager, Chris Delgado.",
          "licenseCount": 2100,
          "licenseModel": "Named users, annual subscription",
          "certificates": [
            {
              "subject": "harbor.riverton.example",
              "issuer": "Sectigo RSA OV",
              "thumbprint": "9F:3A:61:0B:7E:44:D2:19:8C:5A:E3:27:B0:6F:91:D4:3E:88:2A:C1",
              "expiresOn": "{{dates.Iso(2026, 10, 15)}}",
              "installedOn": "vip-harbor-443",
              "renewalNotes": "Request through the PKI form. The F5 team installs it on the virtual server vip-harbor-443."
            }
          ],
          "secrets": [
            { "name": "Northwind API client secret", "usedBy": "Nightly roster sync", "location": "kv/apps/harbor/northwind-api", "owner": "Dana Whitfield", "expiresOn": "{{dates.Iso(2027, 2, 14)}}" }
          ],
          "maintenanceWindow": "Sundays 02:00–04:00 Central (vendor-managed)"
        }
        """,
        extraSections: [new SectionDefinition { Key = "operations", Title = "Operations", Order = 90 }],
        extraFields: [new FieldDefinition { Key = "maintenanceWindow", Section = "operations", Label = "Maintenance window", Type = "text", Order = 10 }]);

    public static RecordInput PayrollExportFeedInput(SampleDates dates) => Component(
        PayrollExportFeed,
        "Sends the payroll file from Harbor HR to the bank every night.",
        SeededTemplates.InterfaceId,
        "Developed",
        $$"""
        {
          "longDescription": "<p>Exports the closed payroll from the staging database and sends it to the bank over SFTP. The bank expects the file by 03:00.</p>",
          "environments": [
            { "host": "hrsql-p01.corp.riverton.example", "ips": ["10.20.6.30"], "role": "Export staging", "environment": "Production" }
          ],
          "direction": "Outbound",
          "protocol": "SFTP",
          "endpointHost": "sftp.northwind.example",
          "schedule": "Nightly at 01:30",
          "transferSettings": "<p>Transfer method: SFTP to sftp.northwind.example, 30 s timeout.</p><p>The outbound firewall rule RIV-HR-SFTP on fw-edge-02 allows port 22.</p>",
          "secrets": [
            { "id": "{{SftpSecretId}}", "name": "svc_harbor_sftp", "usedBy": "Payroll export feed", "location": "kv/apps/harbor/sftp", "owner": "Dana Whitfield", "expiresOn": "{{dates.Iso(2026, 10, 31)}}" }
          ]
        }
        """);

    public static RecordInput NightlyRosterSyncInput() => Component(
        NightlyRosterSync,
        "Copies new hires, transfers and leavers from the ERP into Harbor HR every night.",
        SeededTemplates.ScheduledJobId,
        "Developed",
        """
        {
          "longDescription": "<p>Reads employee records from Riverton ERP and sends the changes to Harbor HR through the Northwind API.</p>",
          "schedule": "Nightly at 23:00",
          "host": "hrapp-p02.corp.riverton.example",
          "runAccount": "svc_harbor_roster",
          "failureHandling": "<p>The job emails the HRIS Team when it fails. Re-run it from the job console once the ERP is reachable; it picks up every change since the last good run.</p>"
        }
        """);

    public static RecordInput SamlSignInConnectorInput() => Component(
        SamlSignInConnector,
        "Signs county staff in to Harbor HR with their network accounts.",
        SeededTemplates.IntegrationId,
        "Vended",
        """
        {
          "longDescription": "<p>Northwind's SAML connector, installed on hrapp-p01. It trusts the county's sign-in service and passes the user on to Harbor HR.</p>",
          "integratedProduct": "Riverton sign-in (Active Directory)",
          "protocol": "SAML",
          "endpointUrl": { "url": "https://harbor.riverton.example/saml/acs", "label": "Assertion consumer service" },
          "configurationNotes": "<p>The connector rejects sign-ins when the server clock is more than 2 seconds off. See KB-0027.</p>"
        }
        """);

    public static RecordInput PermitPortalInput() => System(
        PermitPortal,
        "Online building permits, fees and inspection scheduling for residents and contractors.",
        SeededTemplates.DevelopedSystemId,
        "Developed",
        "A",
        ("Jordan Castillo", "jordan.castillo@riverton.example"),
        ["Permits", "ePermits"],
        """
        {
          "longDescription": "<p>Riverton's own application for permit applications, fees and inspections.</p><p>Uploaded plans and photos go to an SFTP drop for permit attachments, which the imaging system collects every hour.</p>",
          "environments": [
            { "host": "permit-p01.corp.riverton.example", "ips": ["10.20.8.21"], "role": "App", "environment": "Production", "url": "https://permits.riverton.example" },
            { "host": "permit-d01.corp.riverton.example", "ips": ["10.40.8.21"], "role": "All roles", "environment": "Development" }
          ],
          "supportContacts": [
            { "name": "Jordan Castillo", "role": "System owner", "phone": "x4518", "email": "jordan.castillo@riverton.example", "isInternal": true },
            { "name": "Applications Team", "role": "Primary support (team)", "phone": "x4500", "email": "apps@riverton.example", "isInternal": true }
          ],
          "repositories": [
            { "url": "https://git.riverton.example/apps/permit-portal", "label": "permit-portal" }
          ],
          "buildAndDeploy": "<p>Every merge to main builds and deploys to Development. A release tag deploys to Production once its change ticket is approved.</p>"
        }
        """);

    public static RecordInput KeystoneAccessInput() => System(
        KeystoneAccess,
        "Badge and door access control for county buildings.",
        SeededTemplates.VendedSystemId,
        "Vended",
        "A",
        ("Ana Okafor", "ana.okafor@riverton.example"),
        ["Badges", "Door access"],
        """
        {
          "longDescription": "<p>Controls badge readers and door locks in every county building. Badge changes made in the console reach the doors within a minute.</p>",
          "environments": [
            { "host": "keystone-app-p01.corp.riverton.example", "ips": ["10.20.12.5"], "role": "App and database", "environment": "Production" }
          ],
          "supportContacts": [
            { "name": "Ana Okafor", "role": "System owner", "phone": "x4630", "email": "ana.okafor@riverton.example", "isInternal": true }
          ],
          "vendorName": "Keystone Security"
        }
        """);

    public static RecordInput ManagementConsoleInput(SampleDates dates) => Component(
        ManagementConsole,
        "The web console security staff use to manage badges and doors.",
        SeededTemplates.IntegrationId,
        "Vended",
        $$"""
        {
          "integratedProduct": "Keystone management console",
          "protocol": "HTTPS",
          "endpointUrl": { "url": "https://keystone-mgmt.corp.riverton.example", "label": "Management console" },
          "supportContacts": [
            { "name": "Ana Okafor", "role": "System owner", "phone": "x4630", "email": "ana.okafor@riverton.example", "isInternal": true }
          ],
          "certificates": [
            {
              "subject": "keystone-mgmt.corp.riverton.example",
              "issuer": "Riverton Internal CA",
              "expiresOn": "{{dates.Iso(2026, 10, 9)}}",
              "installedOn": "keystone-mgmt.corp.riverton.example",
              "renewalNotes": "Issued by the internal CA. Ana Okafor installs it from the console's settings page."
            }
          ]
        }
        """);

    /// <summary>The systems the sample links point at (spec 7): Vended, class C, a short description only.</summary>
    public static RecordInput StubInput(string name, string shortDescription) =>
        System(name, shortDescription, SeededTemplates.VendedSystemId, "Vended", "C", null, [], "{}");

    public static IReadOnlyList<(string Name, string ShortDescription)> Stubs { get; } =
    [
        (RivertonErp, "The county's finance and HR system of record."),
        (ActiveDirectory, "Directory and sign-in for county staff accounts."),
        (PeopleTrack, "The HR system before Harbor HR. Retired in 2022."),
    ];

    /// <summary>The six knowledge entries of the brief, newest first, with the record each belongs to.</summary>
    public static IReadOnlyList<(string RecordName, SampleKnowledgeEntry Entry)> KnowledgeEntries(SampleDates dates) =>
    [
        (PayrollExportFeed, new SampleKnowledgeEntry(
            31,
            "Payroll export fails with SFTP timeout",
            "<p>The nightly export job logs “Connection timed out (port 22)” and the bank reports a missing file.</p>",
            "<p>A firmware update on fw-edge-02 reset the outbound rule RIV-HR-SFTP.</p>",
            "<p>Re-apply rule RIV-HR-SFTP, then run <code>Test-NetConnection sftp.northwind.example -Port 22</code> and re-run the export from the job console.</p>",
            ["sftp", "firewall"],
            "Marcus Lee",
            dates.At(2026, 9, 12, 15))),
        (SamlSignInConnector, new SampleKnowledgeEntry(
            27,
            "Users stuck in a “Session expired” loop after sign-in",
            "<p>Users sign in, see Harbor HR for a moment, and land back on the sign-in page with “Session expired”.</p>",
            "<p>Clock drift on hrapp-p01.</p>",
            "<p>Run <code>w32tm /resync</code> on hrapp-p01 and confirm the offset is under 2 seconds.</p>",
            ["saml", "sign-in"],
            "Dana Whitfield",
            dates.At(2026, 8, 2, 15))),
        (NightlyRosterSync, new SampleKnowledgeEntry(
            24,
            "Timecards missing for new hires",
            "<p>A new hire can sign in but has no timecard.</p>",
            "<p>The ERP record has a blank cost center, so the sync skips it.</p>",
            "<p>Ask Payroll to fill the cost center; the next sync picks it up.</p>",
            ["roster", "payroll"],
            "Dana Whitfield",
            dates.At(2026, 6, 20, 15))),
        (HarborHr, new SampleKnowledgeEntry(
            19,
            "Benefits page loads blank in Edge",
            "<p>The Benefits page shows an empty frame in Microsoft Edge.</p>",
            "<p>Stale site data after a vendor release.</p>",
            "<p>Clear site data for harbor.riverton.example.</p>",
            ["browser"],
            "Marcus Lee",
            dates.At(2026, 4, 8, 15))),
        (HarborHr, new SampleKnowledgeEntry(
            12,
            "Pay stubs show the prior period",
            null,
            "<p>A vendor cache.</p>",
            "<p>Open a Northwind ticket and reference “cache flush”.</p>",
            ["vendor"],
            "Dana Whitfield",
            dates.At(2026, 1, 15, 15))),
        (HarborHr, new SampleKnowledgeEntry(
            8,
            "Open enrollment cutover checklist",
            null,
            null,
            "<ol><li>Confirm the new plan year with Benefits.</li><li>Freeze benefit changes in Harbor HR at 17:00 on the last day.</li><li>Ask Northwind to run the cutover job.</li><li>Check five employees' elections the next morning.</li></ol>",
            ["checklist"],
            "Dana Whitfield",
            dates.At(2025, 11, 3, 15))),
    ];

    /// <summary>The reviews of the brief: Harbor HR 41 days ago, and Permit Portal 212 days ago (overdue).</summary>
    public static IReadOnlyList<(string RecordName, string ReviewedBy, DateTime ReviewedAt, string Note)> Reviews(SampleDates dates) =>
    [
        (HarborHr, "Dana Whitfield", dates.At(2026, 8, 23, 15), "Annual review with Northwind."),
        (PermitPortal, "Jordan Castillo", dates.At(2026, 3, 5, 15), "Reviewed after the spring release."),
    ];

    /// <summary>From, to, link type and note: Harbor HR depends on Riverton ERP, integrates with Active Directory, and replaced PeopleTrack.</summary>
    public static IReadOnlyList<(string From, string To, string LinkType, string Note)> Links { get; } =
    [
        (HarborHr, RivertonErp, "depends-on", "The nightly roster sync reads employee records from the ERP."),
        (HarborHr, ActiveDirectory, "integrates-with", "Staff sign in through the SAML sign-in connector."),
        (PeopleTrack, HarborHr, "replaced-by", "Retired 2022."),
    ];

    private static RecordInput System(
        string name,
        string shortDescription,
        Guid templateId,
        string typeCode,
        string classCode,
        (string Name, string Email)? owner,
        IReadOnlyList<string> aliases,
        string valuesJson,
        List<SectionDefinition>? extraSections = null,
        List<FieldDefinition>? extraFields = null) => new()
    {
        Name = name,
        ShortDescription = shortDescription,
        Aliases = [.. aliases],
        TypeCode = typeCode,
        ClassCode = classCode,
        OwnerName = owner?.Name,
        OwnerEmail = owner?.Email,
        TemplateId = templateId,
        Document = new RecordDocument
        {
            Values = JsonNode.Parse(valuesJson)!.AsObject(),
            ExtraSections = extraSections ?? [],
            ExtraFields = extraFields ?? [],
        },
    };

    private static RecordInput Component(string name, string shortDescription, Guid templateId, string typeCode, string valuesJson) => new()
    {
        Name = name,
        ShortDescription = shortDescription,
        TypeCode = typeCode,
        TemplateId = templateId,
        Document = new RecordDocument { Values = JsonNode.Parse(valuesJson)!.AsObject() },
    };
}
