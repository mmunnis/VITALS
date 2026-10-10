using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Api.Audit;
using Vitals.Api.Auth;
using Vitals.Api.Tests.Support;
using Vitals.Data;
using Vitals.Data.Audit;
using Vitals.Data.Entities;

namespace Vitals.Api.Tests;

/// <summary>
/// The Audit log as CSV (the audit history spec, 3.2 and 4; choice 10): the columns, a row per changed field with its
/// label, secrets redacted, formulas made harmless, and the download logged as an Export only once it is complete.
/// </summary>
public class AuditCsvTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    private static readonly DateTime Start = new(2021, 5, 4, 8, 0, 0, DateTimeKind.Utc);

    /// <summary>The CSV's rows, split into cells (no cell in these tests holds a line break).</summary>
    private static List<List<string>> Parse(string csv)
    {
        var rows = new List<List<string>>();
        foreach (var line in csv.TrimStart('﻿').Split("\r\n", StringSplitOptions.RemoveEmptyEntries))
        {
            var cells = new List<string>();
            var cell = new StringBuilder();
            var quoted = false;
            for (var i = 0; i < line.Length; i++)
            {
                var c = line[i];
                if (quoted && c == '"' && i + 1 < line.Length && line[i + 1] == '"')
                {
                    cell.Append('"');
                    i++;
                }
                else if (c == '"')
                {
                    quoted = !quoted;
                }
                else if (c == ',' && !quoted)
                {
                    cells.Add(cell.ToString());
                    cell.Clear();
                }
                else
                {
                    cell.Append(c);
                }
            }

            cells.Add(cell.ToString());
            rows.Add(cells);
        }

        return rows;
    }

    [Theory]
    [InlineData("=SUM(A1:A9)", "'=SUM(A1:A9)")]
    [InlineData("+1 555 0100", "'+1 555 0100")]
    [InlineData("-2", "'-2")]
    [InlineData("@user", "'@user")]
    [InlineData("\tTabbed", "'\tTabbed")]
    [InlineData("Harbor HR, Payroll", "\"Harbor HR, Payroll\"")]
    [InlineData("Say \"hi\"", "\"Say \"\"hi\"\"\"")]
    [InlineData("=A1,B1", "\"'=A1,B1\"")]
    [InlineData("Plain", "Plain")]
    public void Cells_that_a_spreadsheet_would_run_start_with_an_apostrophe_and_commas_and_quotes_are_quoted(string value, string cell) =>
        Assert.Equal(cell, AuditCsv.Cell(value));

    [Fact]
    public async Task A_rows_per_changed_field_with_labels_and_secrets_redacted()
    {
        var templates = await factory.ReferenceDataAsync();
        var editor = await factory.CreateUserAsync(FactoryExtensions.NewUserName("csv"), Roles.Editor);
        var session = await ApiSession.SignInAsync(factory, editor.UserName!, VitalsApiFactory.UserPassword);
        var request = RecordApi.NewSystem(templates.System, "=Harbor HR");
        request["values"] = new JsonObject { ["vendorName"] = "Northwind", ["apiKey"] = new JsonObject { ["name"] = "svc_harbor_sftp" }, ["longDescription"] = "<p>Hosted by <strong>Northwind</strong>.</p>" };
        request["extraFields"] = new JsonArray(new JsonObject { ["key"] = "apiKey", ["section"] = "vendor", ["label"] = "API key", ["type"] = "secret" });
        var system = await (await session.Client.PostAsJsonAsync("/api/v1/systems", request)).JsonAsync();
        await session.Client.PutAsJsonAsync($"/api/v1/records/{system.Id()}/secrets/apiKey/{system["values"]!["apiKey"]!["id"]!.GetValue<Guid>()}", new { value = "Never-In-A-Csv-77" });
        var update = RecordApi.UpdateOf(system);
        update["values"]!["vendorName"] = "Northwind Cloud";
        Assert.Equal(HttpStatusCode.OK, (await session.Client.PutAsJsonAsync($"/api/v1/systems/{system.Id()}", update)).StatusCode);
        var admin = await ApiSession.AdminAsync(factory);

        var response = await admin.Client.GetAsync($"/api/v1/audit/export.csv?userId={editor.Id}&area=records");
        var csv = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/csv", response.Content.Headers.ContentType!.MediaType);
        Assert.Matches("^attachment; filename=\"vitals-audit-[0-9]{4}-[0-9]{2}-[0-9]{2}\\.csv\"$", response.Content.Headers.ContentDisposition!.ToString());
        var rows = Parse(csv);
        Assert.Equal(["When", "Who", "Area", "Action", "What", "Field", "Old", "New"], rows[0]);
        var vendor = Assert.Single(rows, r => r[5] == "Vendor › Vendor name" && r[3] == "Changed");
        Assert.Equal((editor.DisplayName, "Records", "'=Harbor HR", "Northwind", "Northwind Cloud"), (vendor[1], vendor[2], vendor[4], vendor[6], vendor[7]));
        Assert.Matches("^20[0-9]{2}-[0-9]{2}-[0-9]{2}T[0-9]{2}:[0-9]{2}:[0-9]{2}Z$", vendor[0]);
        Assert.Contains(rows, r => r[5] == "Overview › Long description" && r[7] == "Hosted by Northwind.");
        Assert.Contains(rows, r => r[3] == "Created" && r[4] == "svc_harbor_sftp" && r[5] == "Value" && r[7] == "(not recorded)");
        Assert.DoesNotContain("Never-In-A-Csv-77", csv, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_download_is_logged_as_an_export_with_its_filters_and_rows()
    {
        var who = Guid.NewGuid();
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<VitalsDbContext>();
            db.AuditEvents.AddRange(
                new AuditEventEntity { At = Start, UserId = who, UserName = "Rob Tanaka", EntityType = AuditEntityTypes.User, EntityId = who.ToString(), Action = AuditAction.SignIn, Changes = """{"with":"password","ip":"10.20.18.52","userAgent":"-Mozilla"}""" },
                new AuditEventEntity { At = Start.AddMinutes(1), UserId = who, UserName = "Rob Tanaka", EntityType = AuditEntityTypes.User, EntityId = who.ToString(), Action = AuditAction.SignOut, Changes = "{}" });
            await db.SaveChangesAsync();
        }

        var admin = await ApiSession.AdminAsync(factory);
        var me = (await admin.Client.GetFromJsonAsync<JsonObject>("/api/v1/me"))!;

        var rows = Parse(await admin.Client.GetStringAsync($"/api/v1/audit/export.csv?userId={who}&area=signIn&from=2021-01-01T00:00:00Z"));

        Assert.Equal(3, rows.Count);
        Assert.Equal(("Rob Tanaka", "Sign-in", "Signed out", ""), (rows[1][1], rows[1][2], rows[1][3], rows[1][7]));
        Assert.Equal("Method: password; IP address: 10.20.18.52; Browser: -Mozilla", rows[2][7]);
        var logged = (await admin.Client.GetFromJsonAsync<JsonObject>($"/api/v1/audit/saves?userId={me.Id()}&area=exports&take=1"))!["saves"]![0]!["events"]![0]!;
        Assert.Equal(("AuditLog", "export", "The audit log"), (logged["entityType"]!.GetValue<string>(), logged["action"]!.GetValue<string>(), logged["what"]!.GetValue<string>()));
        var changes = logged["changes"]!;
        Assert.Equal(("csv", 2, "signIn", who), (changes["format"]!.GetValue<string>(), changes["rows"]!.GetValue<int>(), changes["filters"]!["area"]!.GetValue<string>(), changes["filters"]!["userId"]!.GetValue<Guid>()));
        Assert.StartsWith("vitals-audit-", changes["fileName"]!.GetValue<string>(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_download_that_breaks_off_is_not_logged()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<VitalsDbContext>();
        db.AuditEvents.Add(new AuditEventEntity { At = Start, UserId = null, UserName = "System", EntityType = AuditEntityTypes.Setting, EntityId = "OrganizationName", Action = AuditAction.Update, Changes = """{"value":{"new":"Riverton"}}""" });
        await db.SaveChangesAsync();
        var before = await db.AuditEvents.CountAsync(e => e.EntityType == AuditEntityTypes.AuditLog);
        var context = new DefaultHttpContext();
        context.Response.Body = new BrokenStream();

        await Assert.ThrowsAsync<IOException>(() => scope.ServiceProvider.GetRequiredService<AuditCsv>().WriteAsync(context.Response, new AuditLogFilter(), CancellationToken.None));

        Assert.Equal(before, await db.AuditEvents.CountAsync(e => e.EntityType == AuditEntityTypes.AuditLog));
    }

    [Fact]
    public async Task Only_administrators_download_it_and_bad_filters_are_refused()
    {
        var editor = await ApiSession.WithRoleAsync(factory, Roles.Editor);
        var admin = await ApiSession.AdminAsync(factory);

        Assert.Equal(HttpStatusCode.Forbidden, (await editor.Client.GetAsync("/api/v1/audit/export.csv")).StatusCode);
        Assert.Equal(["area"], (await (await admin.Client.GetAsync("/api/v1/audit/export.csv?area=widgets")).ErrorsAsync()).Keys);
    }

    /// <summary>A connection that drops as soon as anything is written.</summary>
    private sealed class BrokenStream : MemoryStream
    {
        public override void Write(byte[] buffer, int offset, int count) => throw new IOException("The connection dropped.");

        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) => throw new IOException("The connection dropped.");

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) => throw new IOException("The connection dropped.");
    }
}
