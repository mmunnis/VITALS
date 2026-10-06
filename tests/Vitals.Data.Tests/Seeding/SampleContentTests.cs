using System.Text.Json.Nodes;
using Vitals.Core.Fields;
using Vitals.Data.Attachments;
using Vitals.Data.Seeding;

namespace Vitals.Data.Tests.Seeding;

public class SampleContentTests
{
    [Theory]
    [InlineData("2026-10-03", "2027-03-01")]
    [InlineData("2026-10-09", "2027-03-07")]
    [InlineData("2026-03-05", "2026-08-01")]
    [InlineData("2027-02-14", "2027-07-13")]
    public void Dates_keep_their_distance_from_the_briefs_today(string briefDate, string expected)
    {
        var dates = new SampleDates(new DateOnly(2027, 3, 1));

        Assert.Equal(DateOnly.Parse(expected), dates.Shift(DateOnly.Parse(briefDate)));
    }

    [Fact]
    public void Times_are_utc_on_the_shifted_day()
    {
        var at = new SampleDates(new DateOnly(2027, 3, 1)).At(2026, 9, 12, 15);

        Assert.Equal((new DateTime(2027, 2, 8, 15, 0, 0), DateTimeKind.Utc), (at, at.Kind));
    }

    [Fact]
    public void Knowledge_entry_rich_text_is_already_in_its_sanitized_form()
    {
        var richText = FieldTypeRegistry.CreateDefault().Get("richText");
        var definition = new FieldDefinition { Key = "solution", Section = "overview", Label = "Solution", Type = "richText" };

        foreach (var (_, entry) in SampleData.KnowledgeEntries(new SampleDates(SampleDates.BriefToday)))
        {
            foreach (var html in new[] { entry.Symptoms, entry.Cause, entry.Solution }.OfType<string>())
            {
                Assert.Equal(html, richText.Normalize(JsonValue.Create(html), definition)!.GetValue<string>());
            }
        }
    }

    [Fact]
    public void The_knowledge_entries_are_the_database_samples_three_and_the_briefs_six()
    {
        var entries = SampleData.KnowledgeEntries(new SampleDates(SampleDates.BriefToday));

        Assert.Equal(
            [
                (45L, "SQLCLUS01", "Nadia Kerr", new DateTime(2026, 9, 21, 15, 0, 0)),
                (41L, "Payroll database", "Nadia Kerr", new DateTime(2026, 9, 17, 15, 0, 0)),
                (39L, "SQLCLUS01", "Nadia Kerr", new DateTime(2026, 9, 15, 15, 0, 0)),
                (31L, "Payroll export feed", "Marcus Lee", new DateTime(2026, 9, 12, 15, 0, 0)),
                (27L, "SAML sign-in connector", "Dana Whitfield", new DateTime(2026, 8, 2, 15, 0, 0)),
                (24L, "Nightly roster sync", "Dana Whitfield", new DateTime(2026, 6, 20, 15, 0, 0)),
                (19L, "Harbor HR", "Marcus Lee", new DateTime(2026, 4, 8, 15, 0, 0)),
                (12L, "Harbor HR", "Dana Whitfield", new DateTime(2026, 1, 15, 15, 0, 0)),
                (8L, "Harbor HR", "Dana Whitfield", new DateTime(2025, 11, 3, 15, 0, 0)),
            ],
            entries.Select(e => (e.Entry.Number, e.RecordName, e.Entry.Author, e.Entry.CreatedAt)));
    }

    [Fact]
    public void Sample_contacts_and_hosts_use_reserved_example_domains_only()
    {
        var dates = new SampleDates(SampleDates.BriefToday);
        var content = string.Join(
            " ",
            new[]
            {
                SampleData.HarborHrInput(dates), SampleData.PayrollExportFeedInput(dates), SampleData.NightlyRosterSyncInput(), SampleData.SamlSignInConnectorInput(),
                SampleData.PermitPortalInput(), SampleData.KeystoneAccessInput(), SampleData.ManagementConsoleInput(dates),
                SampleData.SqlClus01Input(dates), SampleData.PayrollDatabaseInput(dates),
            }.Select(i => $"{i.OwnerEmail} {i.Document}")
            .Concat(SampleData.KnowledgeEntries(dates).Select(e => $"{e.Entry.Symptoms} {e.Entry.Cause} {e.Entry.Solution}")));

        Assert.DoesNotMatch(@"\.(gov|com|org|net|edu|us)\b", content);
        Assert.Contains("riverton.example", content, StringComparison.Ordinal);
    }

    [Fact]
    public void The_architecture_diagram_is_a_real_png()
    {
        using var diagram = SampleData.OpenArchitectureDiagram();

        Assert.True(FileTypes.Find("png")!.Matches(diagram));
        Assert.Equal(2039, diagram.Length);
    }
}
