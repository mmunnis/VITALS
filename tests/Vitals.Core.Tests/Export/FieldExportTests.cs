using Vitals.Core.Export;
using Vitals.Core.Fields;
using Vitals.Core.Tests.Support;

namespace Vitals.Core.Tests.Export;

/// <summary>Each field type's Export (sub-project 3 spec 6): empty, normal and edge values.</summary>
public class FieldExportTests
{
    private static readonly DateOnly Today = new(2026, 10, 3);

    private static ExportContext Context(bool sensitive = false) => ExportContext.For(Today, sensitive);

    private static IReadOnlyList<ExportBlock> Export(string type, string? json, string? settings = null, ExportContext? context = null) =>
        F.Registry.Get(type).Export(json is null ? null : F.J(json), F.Def(type, settings, label: "Field"), context ?? Context());

    /// <summary>The single row a scalar value exports to, as its label and plain text.</summary>
    private static (string Label, string Text) Row(IReadOnlyList<ExportBlock> blocks)
    {
        var row = Assert.Single(Assert.IsType<KeyValueBlock>(Assert.Single(blocks)).Rows);
        return (row.Label, ExportValues.PlainText(Assert.IsType<ParagraphBlock>(Assert.Single(row.Value)).Inlines));
    }

    [Theory]
    [InlineData("text")]
    [InlineData("number")]
    [InlineData("date")]
    [InlineData("checkbox")]
    [InlineData("url")]
    [InlineData("ipAddress")]
    [InlineData("hostName")]
    [InlineData("richText")]
    [InlineData("contact")]
    [InlineData("server")]
    [InlineData("secret")]
    [InlineData("certificate")]
    [InlineData("attachment")]
    [InlineData("recordLink")]
    [InlineData("externalReference")]
    [InlineData("list")]
    [InlineData("table")]
    public void No_value_exports_nothing(string type)
    {
        var settings = type switch
        {
            "list" => """{"itemType":"text"}""",
            "table" => """{"columns":[{"key":"a","label":"A","type":"text"}]}""",
            _ => null,
        };

        Assert.Empty(Export(type, null, settings, Context(sensitive: true)));
    }

    [Fact]
    public void Text_keeps_its_line_breaks_and_numbers_read_with_separators()
    {
        var lines = Assert.IsType<ParagraphBlock>(Assert.Single(Assert.IsType<KeyValueBlock>(Assert.Single(Export("text", "\"Tier 2\\nthen the account manager\""))).Rows[0].Value)).Inlines;

        Assert.Equal([new TextRun("Tier 2"), LineBreak.Instance, new TextRun("then the account manager")], lines);
        Assert.Equal(("Field", "2,100"), Row(Export("number", "2100")));
        Assert.Equal(("Field", "12.5"), Row(Export("number", "12.5")));
    }

    [Fact]
    public void Dates_checkboxes_and_hosts_read_as_people_write_them()
    {
        Assert.Equal(("Field", "Jun 30, 2027"), Row(Export("date", "\"2027-06-30\"")));
        Assert.Equal(("Field", "Yes"), Row(Export("checkbox", "true")));
        Assert.Equal(("Field", "No"), Row(Export("checkbox", "false")));
        Assert.Empty(Export("date", "\"30/06/2027\""));
        var host = Assert.IsType<ParagraphBlock>(Assert.IsType<KeyValueBlock>(Assert.Single(Export("hostName", "\"hrapp-p01.corp.riverton.example\""))).Rows[0].Value[0]).Inlines;
        Assert.Equal([new TextRun("hrapp-p01.corp.riverton.example", TextStyle.Mono)], host);
    }

    [Fact]
    public void A_link_shows_its_label_then_its_address_and_only_web_and_mail_addresses_become_links()
    {
        var inlines = ExportValues.InlinesOf(Export("url", """{"url":"https://harbor.riverton.example/saml/acs","label":"Assertion consumer service"}"""));

        Assert.Equal(new TextRun("Assertion consumer service"), inlines[0]);
        Assert.Equal(new LinkRun("https://harbor.riverton.example/saml/acs", "https://harbor.riverton.example/saml/acs", TextStyle.Mono), inlines[2]);
        Assert.Equal([new TextRun("javascript:alert(1)", TextStyle.Mono)], ExportValues.InlinesOf(Export("url", """{"url":"javascript:alert(1)"}""")));
    }

    [Fact]
    public void Secrets_and_certificates_export_nothing_unless_sensitive_fields_are_included()
    {
        const string Secret = """{"id":"5eed0000-0000-7000-8000-0000000000a1","name":"svc_harbor_sftp","location":"kv/apps/harbor/sftp","expiresOn":"2026-10-31","hasStoredValue":true}""";
        const string Certificate = """{"subject":"harbor.riverton.example","issuer":"Sectigo RSA OV","expiresOn":"2026-10-15"}""";

        Assert.Empty(Export("secret", Secret));
        Assert.Empty(Export("certificate", Certificate));
        Assert.Empty(Export("list", $"[{Secret}]", """{"itemType":"secret"}"""));

        var secret = Assert.IsType<CardBlock>(Assert.Single(Export("secret", Secret, context: Context(sensitive: true))));
        Assert.Equal((CardKind.Secret, "svc_harbor_sftp", new ExpiryTag(ExpirySeverity.Warning, 28)), (secret.Kind, secret.Title, secret.Tag));
        Assert.Equal(["Location", "Expires", "Value"], secret.Rows.Select(r => r.Label));
        Assert.Equal("28 days after this export", secret.Rows[1].Note);
        Assert.Equal("Value stored in VITALS", Assert.IsType<ValueSlotBlock>(Assert.Single(secret.Rows[2].Value)).Text);

        var certificate = Assert.IsType<CardBlock>(Assert.Single(Export("certificate", Certificate, context: Context(sensitive: true))));
        Assert.Equal((CardKind.Certificate, "harbor.riverton.example", ExpirySeverity.Warning, 12), (certificate.Kind, certificate.Title, certificate.Tag!.Severity, certificate.Tag.Days));
    }

    [Fact]
    public void A_secret_without_a_stored_value_says_so_and_never_carries_a_value()
    {
        var card = Assert.IsType<CardBlock>(Assert.Single(Export("secret", """{"name":"api","value":"hunter2"}""", context: Context(sensitive: true))));

        Assert.Equal("No value stored", Assert.IsType<ValueSlotBlock>(card.Rows.Single(r => r.Label == "Value").Value[0]).Text);
        Assert.DoesNotContain("hunter2", string.Join(" ", card.Rows.SelectMany(r => r.Value).OfType<ParagraphBlock>().Select(p => ExportValues.PlainText(p.Inlines))), StringComparison.Ordinal);
    }

    [Fact]
    public void Servers_are_a_table_grouped_by_environment_with_the_templates_columns_that_have_values()
    {
        var table = Assert.IsType<TableBlock>(Assert.Single(Export(
            "list",
            """
            [
              { "host": "hrapp-p01.corp.riverton.example", "ips": ["10.20.4.11"], "role": "App", "environment": "Production", "url": "https://harbor.riverton.example" },
              { "host": "hrapp-p02.corp.riverton.example", "ips": ["10.20.4.12"], "role": "Sync", "environment": "Production" },
              { "host": "hrapp-d01.corp.riverton.example", "environment": "Development" }
            ]
            """,
            """{"itemType":"server"}""")));

        Assert.Equal(["Host", "IP", "Role", "URL"], table.Columns.Select(c => c.Header));
        Assert.Equal(new ExportGroupRow("Production", "2 servers"), table.Rows[0]);
        Assert.Equal(new ExportGroupRow("Development", "1 server"), table.Rows[3]);
        var first = Assert.IsType<ExportDataRow>(table.Rows[1]);
        Assert.Equal(new LinkRun("https://harbor.riverton.example/", "harbor.riverton.example"), Assert.Single(first.Cells[3]));
        Assert.Equal(new TextRun("None", TextStyle.Muted), Assert.Single(Assert.IsType<ExportDataRow>(table.Rows[2]).Cells[3]));
    }

    [Fact]
    public void A_template_that_chooses_server_columns_gets_those_columns()
    {
        var table = Assert.IsType<TableBlock>(Assert.Single(Export(
            "list",
            """[{ "host": "sqlclus01-n1.corp.riverton.example", "aliases": ["hrsql-p02.corp.riverton.example"], "platform": "virtual", "ips": ["10.0.0.1"], "environment": "Production" }]""",
            """{"itemType":"server","itemSettings":{"columns":["host","aliases","platform","environment"]}}""")));

        Assert.Equal(["Host", "DNS aliases", "Platform"], table.Columns.Select(c => c.Header));
        Assert.Equal(new TextRun("Virtual"), Assert.Single(Assert.IsType<ExportDataRow>(table.Rows[1]).Cells[2]));
    }

    [Fact]
    public void Contacts_are_a_table_with_internal_or_external_under_each_name()
    {
        var table = Assert.IsType<TableBlock>(Assert.Single(Export(
            "list",
            """
            [
              { "name": "Dana Whitfield", "role": "System owner", "phone": "x4412", "email": "dana.whitfield@riverton.example", "isInternal": true },
              { "name": "Northwind Support Desk", "role": "Vendor support", "directoryUrl": "https://support.northwind.example" }
            ]
            """,
            """{"itemType":"contact"}""")));

        Assert.Equal(["Name", "Role", "Phone", "Email or portal"], table.Columns.Select(c => c.Header));
        var vendor = Assert.IsType<ExportDataRow>(table.Rows[1]);
        Assert.Equal(new TextRun("External", TextStyle.Muted), vendor.Cells[0][2]);
        Assert.Equal(new LinkRun("https://support.northwind.example/", "support.northwind.example"), Assert.Single(vendor.Cells[3]));
        Assert.Equal(new LinkRun("mailto:dana.whitfield@riverton.example", "dana.whitfield@riverton.example"), Assert.Single(Assert.IsType<ExportDataRow>(table.Rows[0]).Cells[3]));
    }

    [Fact]
    public void Other_lists_read_one_item_a_line_and_tables_keep_their_label_and_columns()
    {
        Assert.Equal(("Field", "sqlprod.corp.riverton.example payroll-db.corp.riverton.example"), Row(Export("list", """["sqlprod.corp.riverton.example","payroll-db.corp.riverton.example"]""", """{"itemType":"hostName"}""")));

        var row = Assert.Single(Assert.IsType<KeyValueBlock>(Assert.Single(Export(
            "table",
            """[{"id":"5eed0000-0000-7000-8000-0000000000b1","instance":"MSSQLSERVER","port":"1433"}]""",
            """{"columns":[{"key":"instance","label":"Instance","type":"text"},{"key":"port","label":"Port","type":"text"}]}"""))).Rows);
        Assert.Equal("Field", row.Label);
        var table = Assert.IsType<TableBlock>(Assert.Single(row.Value));
        Assert.Equal(["Instance", "Port"], table.Columns.Select(c => c.Header));
        Assert.Equal([[new TextRun("MSSQLSERVER")], [new TextRun("1433")]], Assert.IsType<ExportDataRow>(Assert.Single(table.Rows)).Cells);
    }

    [Fact]
    public void Links_attachments_and_external_references_name_what_they_point_at()
    {
        var erp = Guid.CreateVersion7();
        var file = Guid.CreateVersion7();
        var context = new ExportContext
        {
            Today = Today,
            RecordNames = new Dictionary<Guid, string> { [erp] = "Riverton ERP" },
            LinkTypeLabels = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["depends-on"] = "Depends on" },
            Attachments = new Dictionary<Guid, ExportAttachment> { [file] = new(file, "harbor-dr-runbook.pdf", "application/pdf", 1200, "ab", new DateTime(2026, 9, 30), "Marcus Lee") },
        };

        Assert.Equal(("Field", "Riverton ERP · Depends on"), Row(Export("recordLink", $$"""{"recordId":"{{erp}}","linkType":"depends-on"}""", context: context)));
        Assert.Equal(("Field", "A record that no longer exists"), Row(Export("recordLink", $$"""{"recordId":"{{Guid.CreateVersion7()}}"}""", context: context)));
        Assert.Equal(("Field", "harbor-dr-runbook.pdf"), Row(Export("attachment", $$"""{"attachmentIds":["{{file}}"]}""", context: context)));
        Assert.Equal(("Field", "CI0004127 Harbor HR Production"), Row(Export("externalReference", """{"externalId":"CI0004127","name":"Harbor HR Production"}""")));
    }

    [Fact]
    public void A_contact_field_reads_name_and_role_then_how_to_reach_them()
    {
        Assert.Equal(("Field", "Priya Raman · Payroll lead x4471 · priya.raman@riverton.example"), Row(Export("contact", """{"name":"Priya Raman","role":"Payroll lead","phone":"x4471","email":"priya.raman@riverton.example"}""")));
    }

    [Fact]
    public void Sensitive_fields_are_secrets_certificates_and_lists_of_them()
    {
        Assert.True(SensitiveFields.Holds(F.Registry.Get("secret"), F.Def("secret")));
        Assert.True(SensitiveFields.Holds(F.Registry.Get("certificate"), F.Def("certificate")));
        Assert.True(SensitiveFields.Holds(F.Registry.Get("list"), F.Def("list", """{"itemType":"certificate"}""")));
        Assert.False(SensitiveFields.Holds(F.Registry.Get("list"), F.Def("list", """{"itemType":"server"}""")));
        Assert.False(SensitiveFields.Holds(F.Registry.Get("text"), F.Def("text")));
    }

    [Fact]
    public void A_value_the_type_cannot_read_is_left_out_rather_than_guessed()
    {
        Assert.Empty(Export("number", "\"many\""));
        Assert.Empty(Export("contact", "\"Dana\""));
    }
}
