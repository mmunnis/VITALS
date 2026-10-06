using Vitals.Data.Entities;

namespace Vitals.Data.Seeding;

/// <summary>
/// The templates of spec 4.2 (reference data version 1) and of sub-project 2 spec 3a (version 2: Database server and
/// Database), with fixed ids so a seeded template is recognised whatever an administrator does to it. Each has a
/// Certificates and secrets section. The two system templates re-declare the core field
/// <c>supportContacts</c> to make it required; a re-declared core field keeps its core type and section (Phase 1).
/// </summary>
public static class SeededTemplates
{
    public static readonly Guid VendedSystemId = Guid.Parse("5eed0000-0000-7000-8000-000000000001");
    public static readonly Guid DevelopedSystemId = Guid.Parse("5eed0000-0000-7000-8000-000000000002");
    public static readonly Guid InterfaceId = Guid.Parse("5eed0000-0000-7000-8000-000000000003");
    public static readonly Guid IntegrationId = Guid.Parse("5eed0000-0000-7000-8000-000000000004");
    public static readonly Guid ScheduledJobId = Guid.Parse("5eed0000-0000-7000-8000-000000000005");
    public static readonly Guid DatabaseServerId = Guid.Parse("5eed0000-0000-7000-8000-000000000006");
    public static readonly Guid DatabaseId = Guid.Parse("5eed0000-0000-7000-8000-000000000007");

    public static SeedTemplate VendedSystem { get; } = new(
        VendedSystemId,
        "Vended System",
        TemplateAppliesTo.System,
        "A system a vendor builds and supports: vendor, contract and license details.",
        """
        {
          "sections": [
            { "key": "vendor", "title": "Vendor", "order": 40 },
            { "key": "license", "title": "License and contract", "order": 50 },
            { "key": "certificatesAndSecrets", "title": "Certificates and secrets", "order": 60 }
          ],
          "fields": [
            { "key": "serviceNowCi", "section": "overview", "label": "ServiceNow CI", "type": "externalReference", "settings": { "source": "ServiceNow CI" }, "help": "Configuration item ID and name, entered by hand.", "order": 5, "pinned": true },
            { "key": "supportContacts", "section": "supportContacts", "label": "Support contacts", "type": "list", "help": "Who to call, inside and outside the county.", "required": true, "order": 10 },
            { "key": "vendorName", "section": "vendor", "label": "Vendor name", "type": "text", "order": 10 },
            { "key": "supportPortal", "section": "vendor", "label": "Support portal", "type": "url", "order": 20 },
            { "key": "contractNumber", "section": "vendor", "label": "Contract number", "type": "text", "order": 30 },
            { "key": "renewalDate", "section": "vendor", "label": "Renewal date", "type": "date", "settings": { "watch": true }, "help": "Shown on the dashboard and in reminders as it gets close.", "order": 40 },
            { "key": "escalationNotes", "section": "vendor", "label": "Escalation notes", "type": "text", "settings": { "multiline": true }, "order": 50 },
            { "key": "licenseCount", "section": "license", "label": "License count", "type": "number", "settings": { "min": 0 }, "order": 10 },
            { "key": "licenseModel", "section": "license", "label": "License model", "type": "text", "help": "For example named users, concurrent users or an annual subscription.", "order": 20 },
            { "key": "licenseNotes", "section": "license", "label": "Notes", "type": "text", "settings": { "multiline": true }, "order": 30 },
            { "key": "certificates", "section": "certificatesAndSecrets", "label": "Certificates", "type": "list", "settings": { "itemType": "certificate" }, "order": 10 },
            { "key": "secrets", "section": "certificatesAndSecrets", "label": "Secrets", "type": "list", "settings": { "itemType": "secret" }, "order": 20 }
          ]
        }
        """);

    public static SeedTemplate DevelopedSystem { get; } = new(
        DevelopedSystemId,
        "Developed System",
        TemplateAppliesTo.System,
        "A system the county builds and runs: repositories, build and deployment.",
        """
        {
          "sections": [
            { "key": "development", "title": "Development", "order": 40 },
            { "key": "certificatesAndSecrets", "title": "Certificates and secrets", "order": 60 }
          ],
          "fields": [
            { "key": "serviceNowCi", "section": "overview", "label": "ServiceNow CI", "type": "externalReference", "settings": { "source": "ServiceNow CI" }, "help": "Configuration item ID and name, entered by hand.", "order": 5, "pinned": true },
            { "key": "supportContacts", "section": "supportContacts", "label": "Support contacts", "type": "list", "help": "Who to call, inside and outside the county.", "required": true, "order": 10 },
            { "key": "repositories", "section": "development", "label": "Repositories", "type": "list", "settings": { "itemType": "url" }, "order": 10 },
            { "key": "buildAndDeploy", "section": "development", "label": "Build and deploy", "type": "richText", "help": "How a change gets from a commit to production.", "order": 20 },
            { "key": "certificates", "section": "certificatesAndSecrets", "label": "Certificates", "type": "list", "settings": { "itemType": "certificate" }, "order": 10 },
            { "key": "secrets", "section": "certificatesAndSecrets", "label": "Secrets", "type": "list", "settings": { "itemType": "secret" }, "order": 20 }
          ]
        }
        """);

    public static SeedTemplate Interface { get; } = new(
        InterfaceId,
        "Interface",
        TemplateAppliesTo.Component,
        "A feed or file transfer between two systems.",
        """
        {
          "sections": [
            { "key": "interface", "title": "Interface", "order": 40 },
            { "key": "certificatesAndSecrets", "title": "Certificates and secrets", "order": 60 }
          ],
          "fields": [
            { "key": "direction", "section": "interface", "label": "Direction", "type": "text", "help": "Inbound, outbound or both.", "order": 10 },
            { "key": "protocol", "section": "interface", "label": "Protocol", "type": "text", "help": "For example SFTP, HTTPS or a message queue.", "order": 20 },
            { "key": "endpointHost", "section": "interface", "label": "Endpoint host", "type": "hostName", "order": 30 },
            { "key": "schedule", "section": "interface", "label": "Schedule", "type": "text", "order": 40 },
            { "key": "transferSettings", "section": "interface", "label": "Transfer settings", "type": "richText", "order": 50 },
            { "key": "certificates", "section": "certificatesAndSecrets", "label": "Certificates", "type": "list", "settings": { "itemType": "certificate" }, "order": 10 },
            { "key": "secrets", "section": "certificatesAndSecrets", "label": "Secrets", "type": "list", "settings": { "itemType": "secret" }, "order": 20 }
          ]
        }
        """);

    public static SeedTemplate Integration { get; } = new(
        IntegrationId,
        "Integration",
        TemplateAppliesTo.Component,
        "A connection to another product, such as single sign-on or an API.",
        """
        {
          "sections": [
            { "key": "integration", "title": "Integration", "order": 40 },
            { "key": "certificatesAndSecrets", "title": "Certificates and secrets", "order": 60 }
          ],
          "fields": [
            { "key": "integratedProduct", "section": "integration", "label": "Integrated product", "type": "text", "order": 10 },
            { "key": "protocol", "section": "integration", "label": "Protocol", "type": "text", "help": "For example SAML, OIDC or REST.", "order": 20 },
            { "key": "endpointUrl", "section": "integration", "label": "Endpoint URL", "type": "url", "order": 30 },
            { "key": "configurationNotes", "section": "integration", "label": "Configuration notes", "type": "richText", "order": 40 },
            { "key": "certificates", "section": "certificatesAndSecrets", "label": "Certificates", "type": "list", "settings": { "itemType": "certificate" }, "order": 10 },
            { "key": "secrets", "section": "certificatesAndSecrets", "label": "Secrets", "type": "list", "settings": { "itemType": "secret" }, "order": 20 }
          ]
        }
        """);

    public static SeedTemplate ScheduledJob { get; } = new(
        ScheduledJobId,
        "Scheduled Job",
        TemplateAppliesTo.Component,
        "A job that runs on a schedule: where, when, as whom, and what to do when it fails.",
        """
        {
          "sections": [
            { "key": "job", "title": "Job", "order": 40 },
            { "key": "certificatesAndSecrets", "title": "Certificates and secrets", "order": 60 }
          ],
          "fields": [
            { "key": "schedule", "section": "job", "label": "Schedule", "type": "text", "order": 10 },
            { "key": "host", "section": "job", "label": "Host", "type": "hostName", "order": 20 },
            { "key": "runAccount", "section": "job", "label": "Run account", "type": "text", "order": 30 },
            { "key": "failureHandling", "section": "job", "label": "Failure handling", "type": "richText", "order": 40 },
            { "key": "certificates", "section": "certificatesAndSecrets", "label": "Certificates", "type": "list", "settings": { "itemType": "certificate" }, "order": 10 },
            { "key": "secrets", "section": "certificatesAndSecrets", "label": "Secrets", "type": "list", "settings": { "itemType": "secret" }, "order": 20 }
          ]
        }
        """);

    /// <summary>
    /// A database server or cluster (sub-project 2 spec 3a): a system of the Infrastructure type. "Clustered" and the
    /// generic host name are pinned to the header; its DNS aliases and its servers' (host, DNS aliases, platform and
    /// environment) are host names the record picker finds it by. Its databases are components on the Database template.
    /// </summary>
    public static SeedTemplate DatabaseServer { get; } = new(
        DatabaseServerId,
        "Database server",
        TemplateAppliesTo.System,
        "A database server or cluster that other systems share: its generic host name, DNS aliases, engine and instances. Each database is a component.",
        """
        {
          "sections": [
            { "key": "overview", "title": "Overview", "order": 10 },
            { "key": "databaseServer", "title": "Database server", "order": 15 },
            { "key": "certificatesAndSecrets", "title": "Certificates and secrets", "order": 60 }
          ],
          "fields": [
            { "key": "clustered", "section": "databaseServer", "label": "Clustered", "type": "checkbox", "help": "Its databases move between nodes behind a generic host name.", "order": 10, "pinned": true },
            { "key": "genericHostName", "section": "databaseServer", "label": "Generic host name", "type": "hostName", "help": "The name applications connect to. Shown in the header; the record picker finds this server by it.", "order": 20, "pinned": true },
            { "key": "dnsAliases", "section": "databaseServer", "label": "DNS aliases", "type": "list", "settings": { "itemType": "hostName" }, "help": "Names that point at the server or cluster as a whole. Each is checked as a host name, and the record picker finds this server by any of them.", "order": 30 },
            { "key": "engine", "section": "databaseServer", "label": "Engine and version", "type": "text", "help": "For example “SQL Server 2022” or “PostgreSQL 16”.", "order": 40 },
            { "key": "instances", "section": "databaseServer", "label": "Instances", "type": "table", "settings": { "columns": [
              { "key": "instance", "label": "Instance", "type": "text" },
              { "key": "port", "label": "Port", "type": "text" }
            ] }, "order": 50 },
            { "key": "environments", "section": "environments", "label": "Servers", "type": "list", "settings": { "itemType": "server", "itemSettings": { "columns": ["host", "aliases", "platform", "environment"] } }, "help": "The servers behind it.", "order": 10 },
            { "key": "supportContacts", "section": "supportContacts", "label": "Support contacts", "type": "list", "help": "Who to call, inside and outside the county.", "required": true, "order": 10 },
            { "key": "certificates", "section": "certificatesAndSecrets", "label": "Certificates", "type": "list", "settings": { "itemType": "certificate" }, "order": 10 },
            { "key": "secrets", "section": "certificatesAndSecrets", "label": "Secrets", "type": "list", "settings": { "itemType": "secret" }, "order": 20 }
          ]
        }
        """);

    /// <summary>
    /// One database on a database server (sub-project 2 spec 3a), a component, so a server holds any number. Systems
    /// that use it link to it ("Depends on"); its page and its server's gather those links.
    /// </summary>
    public static SeedTemplate Database { get; } = new(
        DatabaseId,
        "Database",
        TemplateAppliesTo.Component,
        "One database on a database server: its name, purpose, data owner, backups and how to restore it.",
        """
        {
          "sections": [
            { "key": "database", "title": "Database", "order": 40 },
            { "key": "restore", "title": "Restore procedure", "order": 50 },
            { "key": "certificatesAndSecrets", "title": "Certificates and secrets", "order": 60 }
          ],
          "fields": [
            { "key": "databaseName", "section": "database", "label": "Database name", "type": "text", "help": "As the server knows it, for example HarborPayroll.", "order": 10, "pinned": true },
            { "key": "instance", "section": "database", "label": "Instance", "type": "text", "help": "The server's instance that holds it, for example MSSQLSERVER.", "order": 15 },
            { "key": "dataOwner", "section": "database", "label": "Data owner", "type": "contact", "help": "Who decides what the data is for and who may see it.", "order": 20, "pinned": true },
            { "key": "purpose", "section": "database", "label": "Purpose", "type": "text", "settings": { "multiline": true }, "order": 30 },
            { "key": "backupSchedule", "section": "database", "label": "Backup schedule", "type": "text", "order": 40 },
            { "key": "retention", "section": "database", "label": "Retention", "type": "text", "order": 50 },
            { "key": "maintenanceWindow", "section": "database", "label": "Maintenance window", "type": "text", "order": 60 },
            { "key": "restoreProcedure", "section": "restore", "label": "Restore procedure", "type": "richText", "help": "The steps, in order, and who to tell first.", "order": 10 },
            { "key": "certificates", "section": "certificatesAndSecrets", "label": "Certificates", "type": "list", "settings": { "itemType": "certificate" }, "order": 10 },
            { "key": "secrets", "section": "certificatesAndSecrets", "label": "Secrets", "type": "list", "settings": { "itemType": "secret" }, "order": 20 }
          ]
        }
        """);
}
