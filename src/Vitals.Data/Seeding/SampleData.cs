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
/// certificate about to expire; and the stub systems the links point at. Sub-project 2 spec 3a adds SQLCLUS01, a
/// two-node virtual SQL Server cluster on the Database server template, holding the Payroll database that Harbor HR
/// and its Payroll export feed depend on (the approved sample <c>docs/design-samples/sub-project-2c/database-server.html</c>).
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
    public const string SqlClus01 = "SQLCLUS01";
    public const string PayrollDatabase = "Payroll database";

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

    public static RecordInput SqlClus01Input(SampleDates dates) => System(
        SqlClus01,
        "Two-node SQL Server cluster that holds the county’s application databases: payroll, permits and grants.",
        SeededTemplates.DatabaseServerId,
        "Infrastructure",
        "A",
        ("Nadia Kerr", "nadia.kerr@riverton.example"),
        ["Production SQL cluster"],
        $$"""
        {
          "longDescription": "<p>Applications connect to the generic host name <code>sqlclus01.corp.riverton.example</code> or one of its DNS aliases, never to a node, so a failover doesn’t change their connection strings.</p><p>Patching: one node at a time on the second Sunday of the month, after failing the databases over to the other node.</p>",
          "clustered": true,
          "genericHostName": "sqlclus01.corp.riverton.example",
          "dnsAliases": ["sqlprod.corp.riverton.example", "payroll-db.corp.riverton.example"],
          "engine": "SQL Server 2022 Enterprise, CU 14",
          "instances": [
            { "instance": "MSSQLSERVER", "port": "1433" },
            { "instance": "REPORTING", "port": "14333" }
          ],
          "environments": [
            { "host": "sqlclus01-n1.corp.riverton.example", "aliases": ["hrsql-p02.corp.riverton.example"], "platform": "virtual", "environment": "Production", "notes": "Its name before the 2025 move" },
            { "host": "sqlclus01-n2.corp.riverton.example", "platform": "virtual", "environment": "Production" }
          ],
          "supportContacts": [
            { "name": "DBA Team", "role": "Primary support (team)", "phone": "x4700", "email": "dba@riverton.example", "isInternal": true },
            { "name": "Nadia Kerr", "role": "Database administrator", "phone": "x4721", "email": "nadia.kerr@riverton.example", "isInternal": true },
            { "name": "Server Team", "role": "Virtual hosts and storage", "phone": "x4650", "email": "servers@riverton.example", "isInternal": true }
          ],
          "certificates": [
            {
              "subject": "sqlclus01.corp.riverton.example",
              "issuer": "Riverton Internal CA",
              "thumbprint": "4C:91:0E:7A:22:B8:5F:13:D0:6E:A9:41:7C:2B:88:E5:03:9D:61:F4",
              "expiresOn": "{{dates.Iso(2026, 11, 20)}}",
              "installedOn": "Both nodes (SQL Server TLS)",
              "renewalNotes": "Request from the internal CA. Install on both nodes, then restart SQL Server one node at a time."
            }
          ],
          "secrets": [
            { "name": "svc_sqlbackup", "usedBy": "Nightly backup jobs", "location": "kv/infra/sql/backup", "owner": "Nadia Kerr", "expiresOn": "{{dates.Iso(2027, 1, 29)}}" }
          ]
        }
        """);

    public static RecordInput PayrollDatabaseInput(SampleDates dates) => Component(
        PayrollDatabase,
        "Pay runs, pay history and deductions for Harbor HR.",
        SeededTemplates.DatabaseId,
        "Infrastructure",
        $$"""
        {
          "databaseName": "HarborPayroll",
          "instance": "MSSQLSERVER",
          "dataOwner": { "name": "Priya Raman", "role": "Payroll lead", "phone": "x4471", "email": "priya.raman@riverton.example", "isInternal": true },
          "purpose": "Pay runs, pay history and deductions for Harbor HR. The Payroll export feed reads the closed payroll from it every night.",
          "backupSchedule": "Full nightly at 01:00; log every 15 minutes",
          "retention": "Full backups 35 days, log backups 7 days. Year-end copies 7 years.",
          "maintenanceWindow": "Second Sunday of the month, 02:00–04:00 Central, with SQLCLUS01’s patching",
          "restoreProcedure": "<ol><li>Tell Payroll (Priya Raman, x4471), then pause the Payroll export feed in the job console.</li><li>Restore the last full backup from <code>\\\\bkp01\\sql\\HarborPayroll</code> with <code>NORECOVERY</code>.</li><li>Apply the log backups up to the chosen time; the last one <code>WITH RECOVERY</code>.</li><li>Run <code>DBCC CHECKDB (HarborPayroll)</code>, and check last night’s pay run totals with Payroll.</li><li>Resume the export feed.</li></ol>",
          "secrets": [
            { "name": "sql_harbor_app", "usedBy": "Harbor HR’s database login", "location": "kv/apps/harbor/sql", "owner": "Nadia Kerr", "expiresOn": "{{dates.Iso(2027, 3, 31)}}" }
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

    /// <summary>
    /// The six knowledge entries of the brief, newest first, with the record each belongs to; then the three of the 2c
    /// database sample (on SQLCLUS01 and its Payroll database).
    /// </summary>
    public static IReadOnlyList<(string RecordName, SampleKnowledgeEntry Entry)> KnowledgeEntries(SampleDates dates) =>
    [
        (SqlClus01, new SampleKnowledgeEntry(
            45,
            "Applications lose their connection after a failover",
            "<p>Right after the cluster fails over, some applications report “A network-related error occurred” for about a minute.</p>",
            "<p>They connect to a node’s own name instead of the generic host name, so they follow the old node.</p>",
            "<p>Change the connection string to <code>sqlclus01.corp.riverton.example</code> or one of its DNS aliases, then restart the application.</p>",
            ["failover"],
            "Nadia Kerr",
            dates.At(2026, 9, 21, 15))),
        (PayrollDatabase, new SampleKnowledgeEntry(
            41,
            "Year-end pay run fills the log drive",
            "<p>The year-end pay run stops with “The transaction log for database HarborPayroll is full”.</p>",
            "<p>The year-end run writes far more than a normal night, and the log backups can’t keep up.</p>",
            "<p>Take a log backup at once, then grow the log drive by 20 GB before the next year-end run.</p>",
            ["year-end", "disk"],
            "Nadia Kerr",
            dates.At(2026, 9, 17, 15))),
        (SqlClus01, new SampleKnowledgeEntry(
            39,
            "Backups fail on the node that just became active",
            "<p>The first nightly backup after a failover fails with “Cannot open backup device”.</p>",
            "<p>The backup share’s permissions name each node, and only the old one was added.</p>",
            "<p>Give both nodes’ computer accounts write access to <code>\\\\bkp01\\sql</code>, then run the backup job again.</p>",
            ["backup"],
            "Nadia Kerr",
            dates.At(2026, 9, 15, 15))),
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

    /// <summary>The reviews of the brief: Harbor HR 41 days ago, SQLCLUS01 25 days ago, and Permit Portal 212 days ago (overdue).</summary>
    public static IReadOnlyList<(string RecordName, string ReviewedBy, DateTime ReviewedAt, string Note)> Reviews(SampleDates dates) =>
    [
        (HarborHr, "Dana Whitfield", dates.At(2026, 8, 23, 15), "Annual review with Northwind."),
        (SqlClus01, "Nadia Kerr", dates.At(2026, 9, 8, 15), "Checked both nodes, the backups and the certificate."),
        (PermitPortal, "Jordan Castillo", dates.At(2026, 3, 5, 15), "Reviewed after the spring release."),
    ];

    /// <summary>
    /// From, to, link type and note: Harbor HR depends on Riverton ERP, integrates with Active Directory, and replaced
    /// PeopleTrack; Harbor HR and its Payroll export feed depend on the Payroll database; SQLCLUS01 depends on Active Directory.
    /// </summary>
    public static IReadOnlyList<(string From, string To, string LinkType, string Note)> Links { get; } =
    [
        (HarborHr, RivertonErp, "depends-on", "The nightly roster sync reads employee records from the ERP."),
        (HarborHr, ActiveDirectory, "integrates-with", "Staff sign in through the SAML sign-in connector."),
        (PeopleTrack, HarborHr, "replaced-by", "Retired 2022."),
        (HarborHr, PayrollDatabase, "depends-on", "Pay runs, pay history and deductions live here."),
        (PayrollExportFeed, PayrollDatabase, "depends-on", "Reads the closed payroll every night at 01:30."),
        (SqlClus01, ActiveDirectory, "depends-on", "Service accounts and the failover cluster’s sign-in."),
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
