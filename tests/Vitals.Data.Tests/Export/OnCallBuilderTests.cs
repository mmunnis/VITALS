using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Vitals.Core;
using Vitals.Core.Export;
using Vitals.Data.Audit;
using Vitals.Data.Entities;
using Vitals.Data.Export;
using Vitals.Data.Seeding;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Export;

/// <summary>The on-call summary built from the sample data with the on-call panel's rules (sub-project 3 spec 3c, 6).</summary>
public sealed class OnCallBuilderTests : IAsyncLifetime
{
    private readonly SeedingHost _host = new();

    public async Task InitializeAsync()
    {
        await _host.RunAsync<ReferenceDataSeeder, ReferenceDataResult>(seeder => seeder.SeedAsync());
        await _host.RunAsync<SampleDataSeeder, bool>(seeder => seeder.SeedAsync());
    }

    public Task DisposeAsync()
    {
        _host.Dispose();
        return Task.CompletedTask;
    }

    private Task<Guid> IdAsync(string name) => _host.ReadAsync(db => db.Records.Where(r => r.Name == name).Select(r => r.Id).SingleAsync());

    private async Task<OnCallSummary> BuildAsync(string name, ExportFormat format = ExportFormat.Pdf)
    {
        var id = await IdAsync(name);
        var result = await _host.RunAsync<OnCallBuilder, OperationResult<OnCallSummary>>(builder => builder.BuildAsync(id, format));
        Assert.True(result.IsOk, result.Message);
        return result.Value!;
    }

    private static IEnumerable<string> Rows(TableBlock? table) =>
        table?.Rows.Select(r => r switch
        {
            ExportGroupRow g => $"{g.Label} · {g.Note}",
            ExportDataRow d => string.Join(" | ", d.Cells.Select(ExportValues.PlainText)),
            _ => string.Empty,
        }) ?? [];

    [Fact]
    public async Task Harbor_HR_has_its_url_contacts_servers_newest_problems_and_what_expires_within_30_days()
    {
        var summary = await BuildAsync(SampleData.HarborHr);

        Assert.Equal(("Harbor HR", "System", "A", "Vended", "Dana Whitfield", (string?)null), (summary.Name, summary.KindText, summary.ClassCode, summary.TypeLabel, summary.OwnerName, summary.OwnerFrom));
        Assert.Equal(new OnCallLink("https://harbor.riverton.example/", "https://harbor.riverton.example"), summary.ProductionUrl);
        Assert.Equal(["Dana Whitfield · System owner · x4412 · Internal", "HRIS Team · Primary support (team) · x4400 · Internal", "Priya Raman · Payroll lead (business) · x4471 · Internal", "Northwind Support Desk · Vendor support · 1-800-555-0142 · External"],
            summary.Contacts.Select(c => $"{c.Name} · {c.Role} · {c.Phone} · {(c.IsInternal ? "Internal" : "External")}"));
        Assert.Equal(new LinkRun("mailto:dana.whitfield@riverton.example", "dana.whitfield@riverton.example"), summary.Contacts[0].Reach);
        Assert.Equal(new LinkRun("https://support.northwind.example/", "support.northwind.example"), summary.Contacts[3].Reach);
        Assert.Null(summary.ContactsFrom);
        Assert.Equal("Environments", summary.ServersTitle);
        Assert.Equal(["Host", "IP", "Role", "URL"], summary.Servers!.Columns.Select(c => c.Header));
        Assert.Equal(
            [
                "Production · 3 servers",
                "hrapp-p01.corp.riverton.example | 10.20.4.11 | App / SAML connector | harbor.riverton.example",
                "hrapp-p02.corp.riverton.example | 10.20.4.12 | App / roster sync | None",
                "hrsql-p01.corp.riverton.example | 10.20.6.30 | Database (export staging) | None",
                "Integration · 1 server",
                "hrapp-i01.corp.riverton.example | 10.30.4.11 | All roles | harbor-int.riverton.example",
                "Development · 1 server",
                "hrapp-d01.corp.riverton.example | 10.40.4.11 | All roles | None",
            ],
            Rows(summary.Servers));
        Assert.Equal(["KB-0031 Payroll export fails with SFTP timeout (Payroll export feed)", "KB-0027 Users stuck in a “Session expired” loop after sign-in (SAML sign-in connector)", "KB-0024 Timecards missing for new hires (Nightly roster sync)"],
            summary.Problems.Select(p => $"{p.Number} {p.Title} ({p.RecordName})"));
        Assert.Equal("Re-apply rule RIV-HR-SFTP, then run Test-NetConnection sftp.northwind.example -Port 22 and re-run the export from the job console.", ExportValues.PlainText(summary.Problems[0].Fix));
        Assert.Contains(new TextRun("Test-NetConnection sftp.northwind.example -Port 22", TextStyle.Code), summary.Problems[0].Fix);
        Assert.Equal(
            [new OnCallWatch(CardKind.Certificate, "harbor.riverton.example", new DateOnly(2026, 10, 15), null), new OnCallWatch(CardKind.Secret, "svc_harbor_sftp", new DateOnly(2026, 10, 31), "Payroll export feed")],
            summary.Watch);
        Assert.Equal(("Cert", "12 d", false), (summary.Watch[0].KindText, summary.Watch[0].DaysText(_host.Today), summary.Watch[0].IsCritical(_host.Today)));
        Assert.Null(summary.Next);
        Assert.Null(summary.Needs);
        Assert.Null(summary.Connect);
    }

    [Fact]
    public async Task A_database_server_says_where_to_connect_which_systems_need_it_and_what_expires_next()
    {
        var summary = await BuildAsync(SampleData.SqlClus01);

        Assert.Equal(("Database server", "Servers"), (summary.KindText, summary.ServersTitle));
        Assert.Equal(new OnCallConnect("sqlclus01.corp.riverton.example", "Generic host name. Instance MSSQLSERVER on port 1433."), summary.Connect);
        Assert.Equal("Systems that need it", summary.NeedsTitle);
        Assert.Equal([new OnCallSystem("Harbor HR", "A", "through the Payroll database")], summary.Needs);
        Assert.Empty(summary.Watch);
        Assert.Equal(new OnCallWatch(CardKind.Certificate, "sqlclus01.corp.riverton.example", new DateOnly(2026, 11, 20), null), summary.Next);
        Assert.Equal(["Host", "DNS aliases", "Platform"], summary.Servers!.Columns.Select(c => c.Header));
        Assert.Equal(["KB-0045", "KB-0041", "KB-0039"], summary.Problems.Select(p => p.Number));
        Assert.Equal(["DBA Team", "Nadia Kerr", "Server Team"], summary.Contacts.Select(c => c.Name));
        Assert.Null(summary.ProductionUrl);
    }

    [Fact]
    public async Task A_database_is_reached_through_its_server_and_takes_its_contacts_and_owner_from_it()
    {
        var summary = await BuildAsync(SampleData.PayrollDatabase);

        Assert.Equal(("Database", "SQLCLUS01", "A"), (summary.KindText, summary.SystemName, summary.ClassCode));
        Assert.Equal(new OnCallConnect("sqlclus01.corp.riverton.example", "Generic host name of SQLCLUS01. Database HarborPayroll, instance MSSQLSERVER, port 1433."), summary.Connect);
        Assert.Equal(("Required by", "Harbor HR", "and its Payroll export feed"), (summary.NeedsTitle, summary.Needs![0].Name, summary.Needs[0].Via));
        Assert.Equal(("SQLCLUS01", "DBA Team"), (summary.ContactsFrom, summary.Contacts[0].Name));
        Assert.Equal(("Nadia Kerr", "SQLCLUS01"), (summary.OwnerName, summary.OwnerFrom));
        Assert.Equal(["KB-0041"], summary.Problems.Select(p => p.Number));
    }

    [Fact]
    public async Task A_port_that_is_neither_a_number_nor_text_is_left_out()
    {
        var server = await IdAsync(SampleData.SqlClus01);
        var document = await _host.ReadAsync(db => db.Records.Where(r => r.Id == server).Select(r => r.Document).SingleAsync());
        var changed = Regex.Replace(document, "\"port\"\\s*:\\s*\"?1433\"?(?=[,}])", "\"port\":true");
        await _host.ReadAsync(db => db.Records.Where(r => r.Id == server).ExecuteUpdateAsync(s => s.SetProperty(r => r.Document, changed)));

        var summary = await BuildAsync(SampleData.SqlClus01);
        var database = await BuildAsync(SampleData.PayrollDatabase);

        Assert.NotEqual(document, changed);
        Assert.Equal("Generic host name. Instance MSSQLSERVER.", summary.Connect!.Note);
        Assert.Equal("Generic host name of SQLCLUS01. Database HarborPayroll, instance MSSQLSERVER.", database.Connect!.Note);
    }

    [Fact]
    public async Task A_component_without_contacts_of_its_own_shows_its_systems()
    {
        var summary = await BuildAsync(SampleData.PayrollExportFeed);

        Assert.Equal(("Component", "Harbor HR", "Harbor HR"), (summary.KindText, summary.SystemName, summary.ContactsFrom));
        Assert.Equal(4, summary.Contacts.Count);
        Assert.Equal(("Dana Whitfield", "Harbor HR"), (summary.OwnerName, summary.OwnerFrom));
        Assert.Equal([new OnCallWatch(CardKind.Secret, "svc_harbor_sftp", new DateOnly(2026, 10, 31), null)], summary.Watch);
        Assert.Null(summary.ProductionUrl);
        Assert.Equal(["KB-0031"], summary.Problems.Select(p => p.Number));
    }

    [Fact]
    public async Task An_archived_record_watches_nothing()
    {
        var summary = await BuildAsync(SampleData.PeopleTrack);

        Assert.True(summary.IsArchived);
        Assert.Empty(summary.Watch);
        Assert.Null(summary.Next);
    }

    [Fact]
    public void A_fix_is_one_run_of_text_with_lists_numbered_in_line()
    {
        var context = ExportContext.For(new DateOnly(2026, 10, 3));

        var fix = OnCallBuilder.Inline(RichTextBlocks.Convert("<p>Check <strong>both</strong> nodes.</p><ol><li>Fail over.</li><li>Patch.</li></ol><ul><li>Then <code>CHECKDB</code></li></ul><pre><code>Get-Cluster\nGet-ClusterNode</code></pre>", context));

        Assert.Equal("Check both nodes. 1. Fail over. 2. Patch. • Then CHECKDB Get-Cluster Get-ClusterNode", ExportValues.PlainText(fix));
        Assert.Contains(new TextRun("both", TextStyle.Bold), fix);
    }

    [Fact]
    public async Task No_secret_value_is_in_a_summary()
    {
        var summary = await BuildAsync(SampleData.PayrollExportFeed);

        Assert.DoesNotContain(SampleData.SftpSecretValue, JsonSerializer.Serialize(summary, VitalsJson.Options), StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_unknown_record_is_not_found()
    {
        var result = await _host.RunAsync<OnCallBuilder, OperationResult<OnCallSummary>>(builder => builder.BuildAsync(Guid.CreateVersion7(), ExportFormat.Html));

        Assert.Equal((OperationStatus.NotFound, "This system or component does not exist."), (result.Status, result.Message));
    }

    [Fact]
    public async Task The_export_is_audited_with_its_format_and_file_name()
    {
        var summary = await BuildAsync(SampleData.HarborHr, ExportFormat.Markdown);

        await _host.RunAsync<OnCallBuilder, bool>(async builder =>
        {
            await builder.AuditAsync(summary, "Harbor-HR-on-call-2026-10-03.md");
            return true;
        });

        var audit = await _host.ReadAsync(db => db.AuditEvents.SingleAsync(e => e.Action == AuditAction.Export));
        Assert.Equal((AuditEntityTypes.System, summary.RecordId), (audit.EntityType, audit.RecordId));
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse("""{"summary":"on-call","format":"md","fileName":"Harbor-HR-on-call-2026-10-03.md"}"""), JsonNode.Parse(audit.Changes)));
    }
}
