using Vitals.Core.Fields;
using Vitals.Core.Records;
using Vitals.Data.Records;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Records;

public sealed class RecordLookupTests : RecordTestBase
{
    private async Task<IReadOnlyList<RecordLookupItem>> LookupAsync(string? q, int limit = RecordService.DefaultLookupLimit)
    {
        await using var db = Context();
        var result = await Records(db).LookupAsync(new RecordLookupQuery(q, limit));
        Assert.True(result.IsOk, Describe(result));
        return result.Value!;
    }

    private async Task<RecordDetails> SystemAsync(string name, string valuesJson = "{}", string[]? aliases = null, string classCode = "A") =>
        await CreateSystemAsync(SystemInput(name, valuesJson, classCode) with { Aliases = [.. aliases ?? []], ShortDescription = $"About {name}." });

    [Fact]
    public async Task Systems_and_components_match_by_part_of_the_name_or_an_alias_ignoring_case()
    {
        var harbor = await SystemAsync("Harbor HR", aliases: ["HRIS", "Payroll platform"]);
        await SystemAsync("Permit Portal");
        var feed = await CreateComponentAsync(harbor.Id, ComponentInput("Payroll export feed"));

        var found = await LookupAsync("PAYROLL");

        Assert.Equal(
            [(harbor.Id, RecordKind.System, LookupMatch.Alias, "Payroll platform"), (feed.Id, RecordKind.Component, LookupMatch.Name, null)],
            found.Select(i => (i.RecordId, i.Kind, i.Match, i.Alias)));
        Assert.Equal(
            ("Payroll export feed", harbor.Id, "Harbor HR", "Interface", "A"),
            (found[1].Name, found[1].SystemId, found[1].SystemName, found[1].TemplateName, found[1].ClassCode));
        Assert.Equal(("Vended System", "About Harbor HR.", "Vended", (Guid?)null), (found[0].TemplateName, found[0].ShortDescription, found[0].TypeCode, found[0].SystemId));
    }

    [Fact]
    public async Task Names_that_start_with_the_text_come_first()
    {
        await SystemAsync("Grants Tracker", aliases: ["grants"]);
        await SystemAsync("County grants portal");
        await SystemAsync("Archive of grants");

        Assert.Equal(["Grants Tracker", "Archive of grants", "County grants portal"], (await LookupAsync("grants")).Select(i => i.Name));
    }

    [Fact]
    public async Task Host_names_match_from_their_start_and_say_where_they_come_from()
    {
        var harbor = await SystemAsync("Harbor HR", """
            { "environments": [
              { "host": "hrsql-p01.corp.riverton.example", "environment": "Production" },
              { "host": "sqlclus01-n1.corp.riverton.example", "aliases": ["hrsql-p02.corp.riverton.example"] }
            ] }
            """);
        await SystemAsync("Permit Portal", """{ "environments": [ { "host": "permit-hrsql.corp.riverton.example" } ] }""");

        var found = await LookupAsync("HRSQL");

        Assert.Equal(
            [
                ("hrsql-p01.corp.riverton.example", "environments", "Servers", HostSourceKind.Server, null),
                ("hrsql-p02.corp.riverton.example", "environments", "Servers", HostSourceKind.ServerAlias, "sqlclus01-n1.corp.riverton.example"),
            ],
            found.Select(i => (i.Host!.Name, i.Host.Source.FieldKey, i.Host.Source.FieldLabel, i.Host.Source.Kind, i.Host.Source.ServerHost)));
        Assert.All(found, i => Assert.Equal((LookupMatch.Host, harbor.Id, "Harbor HR"), (i.Match, i.RecordId, i.Name)));
    }

    [Fact]
    public async Task A_host_name_in_a_server_and_a_certificate_is_described_as_the_server()
    {
        await SystemAsync("Harbor HR", """
            {
              "environments": [ { "host": "hrapp-p01.corp.riverton.example" } ],
              "certificates": [ { "subject": "harbor.riverton.example", "expiresOn": "2027-01-01", "installedOn": "hrapp-p01.corp.riverton.example" } ]
            }
            """);

        var found = Assert.Single(await LookupAsync("hrapp-p01"));

        Assert.Equal(("environments", HostSourceKind.Server), (found.Host!.Source.FieldKey, found.Host.Source.Kind));
    }

    [Fact]
    public async Task A_whole_host_name_finds_its_record()
    {
        var harbor = await SystemAsync("Harbor HR", """{ "environments": [ { "host": "hrapp-p01.corp.riverton.example" } ] }""");

        var found = Assert.Single(await LookupAsync("  HRAPP-P01.corp.riverton.example  "));

        Assert.Equal((harbor.Id, "hrapp-p01.corp.riverton.example"), (found.RecordId, found.Host!.Name));
    }

    [Fact]
    public async Task Wildcards_in_the_text_match_only_themselves()
    {
        await SystemAsync("Harbor HR", """{ "environments": [ { "host": "hrapp-p01.corp.riverton.example" } ] }""");

        Assert.Empty(await LookupAsync("h_app"));
        Assert.Empty(await LookupAsync("hr%"));
        Assert.Empty(await LookupAsync("[h]rapp"));
    }

    [Fact]
    public async Task Archived_records_are_left_out()
    {
        var harbor = await SystemAsync("Harbor HR", """{ "environments": [ { "host": "harbor-p01.corp.riverton.example" } ] }""");
        var feed = await CreateComponentAsync(harbor.Id, ComponentInput("Harbor feed"));
        await SystemAsync("PeopleTrack", """{ "environments": [ { "host": "harbor-old.corp.riverton.example" } ] }""", aliases: ["Old harbor"]);
        await using (var db = Context())
        {
            var people = (await LookupAsync("PeopleTrack")).Single();
            Assert.True((await Records(db).ArchiveAsync(people.RecordId)).IsOk);
            Assert.True((await Records(db).ArchiveAsync(feed.Id)).IsOk);
        }

        Assert.Equal([("Harbor HR", LookupMatch.Name), ("Harbor HR", LookupMatch.Host)], (await LookupAsync("harbor")).Select(i => (i.Name, i.Match)));
    }

    [Fact]
    public async Task Each_kind_of_match_is_limited_on_its_own()
    {
        for (var i = 1; i <= 4; i++)
        {
            await SystemAsync($"Node {i}", $$"""{ "environments": [ { "host": "node{{i}}.corp.riverton.example" } ] }""");
        }

        var found = await LookupAsync("node", limit: 3);

        Assert.Equal([3, 3], found.GroupBy(i => i.Match).Select(g => g.Count()));
    }

    [Fact]
    public async Task Fewer_than_two_characters_find_nothing()
    {
        await SystemAsync("A system");

        Assert.Empty(await LookupAsync(" a "));
        Assert.Empty(await LookupAsync(null));
    }

    [Fact]
    public async Task A_long_text_or_a_limit_out_of_range_is_invalid()
    {
        await using var db = Context();

        var tooLong = await Records(db).LookupAsync(new RecordLookupQuery(new string('a', RecordService.MaxQueryLength + 1)));
        var tooMany = await Records(db).LookupAsync(new RecordLookupQuery("harbor", RecordService.MaxLookupLimit + 1));
        var none = await Records(db).LookupAsync(new RecordLookupQuery("harbor", 0));

        Assert.Equal([new FieldError("q", "Use at most 100 characters.")], tooLong.Errors);
        Assert.Equal([new FieldError("limit", "Use a limit from 1 to 50.")], tooMany.Errors);
        Assert.Equal([new FieldError("limit", "Use a limit from 1 to 50.")], none.Errors);
    }
}
