using Vitals.Data.Entities;

namespace Vitals.Data.Seeding;

/// <summary>
/// The five templates of spec 4.2, with fixed ids so a seeded template is recognised whatever an administrator does
/// to it. Each has a Certificates and secrets section. The two system templates re-declare the core field
/// <c>supportContacts</c> to make it required; a re-declared core field keeps its core type and section (Phase 1).
/// </summary>
public static class SeededTemplates
{
    public static readonly Guid VendedSystemId = Guid.Parse("5eed0000-0000-7000-8000-000000000001");
    public static readonly Guid DevelopedSystemId = Guid.Parse("5eed0000-0000-7000-8000-000000000002");
    public static readonly Guid InterfaceId = Guid.Parse("5eed0000-0000-7000-8000-000000000003");
    public static readonly Guid IntegrationId = Guid.Parse("5eed0000-0000-7000-8000-000000000004");
    public static readonly Guid ScheduledJobId = Guid.Parse("5eed0000-0000-7000-8000-000000000005");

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
}
