using System.Text.Json.Nodes;
using Vitals.Core.Fields;
using Vitals.Core.Fields.Types;
using Vitals.Core.Tests.Support;

namespace Vitals.Core.Tests.Fields.Types;

public class ContactFieldTypeTests
{
    private readonly ContactFieldType _type = new();

    [Fact]
    public void Empty_contact_is_no_value_even_with_a_flag()
    {
        Assert.Null(_type.Normalize(F.J("{}"), F.Def("contact")));
        Assert.Null(_type.Normalize(F.J("""{"isInternal":true}"""), F.Def("contact")));
    }

    [Fact]
    public void Unknown_properties_are_dropped_and_an_id_assigned()
    {
        var value = Assert.IsType<JsonObject>(_type.Normalize(F.J("""{"name":" Dana Whitfield ","nickname":"D"}"""), F.Def("contact")));
        Assert.Equal("Dana Whitfield", value["name"]!.GetValue<string>());
        Assert.False(value.ContainsKey("nickname"));
        Assert.True(value.ContainsKey("id"));
    }

    [Fact]
    public void A_contact_needs_a_name_once_anything_is_filled()
    {
        var value = _type.Normalize(F.J("""{"email":"hris@riverton.gov"}"""), F.Def("contact"));
        var error = Assert.Single(_type.Validate(value, F.Def("contact"), F.P, FakeContext.Default));
        Assert.Equal("values.f.name", error.Path);
    }

    [Fact]
    public void Email_and_directory_link_are_checked()
    {
        var value = _type.Normalize(F.J("""{"name":"HRIS Team","email":"nope","directoryUrl":"intranet/hris"}"""), F.Def("contact"));
        var paths = _type.Validate(value, F.Def("contact"), F.P, FakeContext.Default).Select(e => e.Path).ToList();
        Assert.Equal(new[] { "values.f.email", "values.f.directoryUrl" }, paths);
    }

    [Fact]
    public void A_wrong_typed_name_is_reported_once()
    {
        var value = _type.Normalize(F.J("""{"name":5}"""), F.Def("contact"));
        var error = Assert.Single(_type.Validate(value, F.Def("contact"), F.P, FakeContext.Default));
        Assert.Equal("values.f.name", error.Path);
        Assert.Equal("Expected text.", error.Message);
    }

    [Fact]
    public void Search_covers_name_role_and_email()
    {
        var value = _type.Normalize(F.J("""{"name":"Dana Whitfield","role":"System owner","email":"dana.whitfield@riverton.gov","isInternal":true}"""), F.Def("contact"));
        Assert.Equal(3, _type.GetSearchText(value, F.Def("contact")).Count());
    }
}

public class ServerFieldTypeTests
{
    private readonly ServerFieldType _type = new();

    [Fact]
    public void Comma_separated_ips_become_a_list()
    {
        var value = Assert.IsType<JsonObject>(_type.Normalize(F.J("""{"host":"hrapp-p01","ips":"10.20.4.11, 10.20.4.12"}"""), F.Def("server")));
        Assert.Equal(2, value["ips"]!.AsArray().Count);
    }

    [Fact]
    public void Bad_ip_is_reported_at_its_index()
    {
        var value = _type.Normalize(F.J("""{"host":"hrapp-p01.corp.riverton.gov","ips":["10.20.4.311"],"environment":"Production"}"""), F.Def("server"));
        var error = Assert.Single(_type.Validate(value, F.Def("server"), F.P, FakeContext.Default));
        Assert.Equal("values.f.ips[0]", error.Path);
        Assert.Equal("10.20.4.311 is not a valid IPv4 address.", error.Message);
    }

    [Fact]
    public void Host_is_required_and_environment_must_be_configured()
    {
        var value = _type.Normalize(F.J("""{"role":"App","environment":"Staging"}"""), F.Def("server"));
        var errors = _type.Validate(value, F.Def("server"), F.P, FakeContext.Default).ToList();
        Assert.Contains(errors, e => e.Path == "values.f.host" && e.Message == "Enter a host name.");
        Assert.Contains(errors, e => e.Path == "values.f.environment" && e.Message == "Staging is not a configured environment.");
    }

    [Fact]
    public void A_wrong_typed_host_is_reported_once()
    {
        var value = _type.Normalize(F.J("""{"host":5}"""), F.Def("server"));
        var error = Assert.Single(_type.Validate(value, F.Def("server"), F.P, FakeContext.Default));
        Assert.Equal("values.f.host", error.Path);
        Assert.Equal("Expected text.", error.Message);
    }

    [Fact]
    public void Ip_terms_match_the_ip_address_type_and_are_distinct()
    {
        var ipType = new IpAddressFieldType();
        foreach (var ip in new[] { "010.020.004.011", "2001:DB8:0:0::1" })
        {
            var server = _type.Normalize(F.J($$"""{"host":"h","ips":["{{ip}}"]}"""), F.Def("server"));
            var fromServer = _type.GetIndexTerms(server, F.Def("server")).Where(t => t.Kind == IndexTermKind.Ip).ToList();
            var fromIp = ipType.GetIndexTerms(JsonValue.Create(ip), F.Def("ipAddress")).ToList();
            Assert.Equal(fromIp, fromServer);
        }

        var duplicated = _type.Normalize(F.J("""{"host":"h","ips":["10.0.0.1","010.000.000.001","10.0.0.1"]}"""), F.Def("server"));
        Assert.Single(_type.GetIndexTerms(duplicated, F.Def("server")), t => t.Kind == IndexTermKind.Ip);
    }

    [Fact]
    public void Index_terms_cover_host_ips_and_environment()
    {
        var value = _type.Normalize(F.J("""{"host":"HRAPP-P01.corp.riverton.gov","ips":["10.20.4.11"],"environment":"Production"}"""), F.Def("server"));
        var terms = _type.GetIndexTerms(value, F.Def("server")).ToList();
        Assert.Contains(IndexTerm.Of(IndexTermKind.Host, "hrapp-p01.corp.riverton.gov"), terms);
        Assert.Contains(IndexTerm.Of(IndexTermKind.Ip, "10.20.4.11"), terms);
        Assert.Contains(IndexTerm.Of(IndexTermKind.Environment, "production"), terms);
    }

    [Fact]
    public void Platform_and_dns_aliases_are_kept_trimmed_and_aliases_may_be_typed_as_one_text()
    {
        var value = Assert.IsType<JsonObject>(_type.Normalize(
            F.J("""{"host":"sqlclus01-n1.corp.riverton.example","platform":" Virtual ","aliases":"hrsql-p02.corp.riverton.example,  SQLPROD.corp.riverton.example; sqlprod.corp.riverton.example"}"""),
            F.Def("server")));

        Assert.Equal("virtual", value["platform"]!.GetValue<string>());
        Assert.Equal(["hrsql-p02.corp.riverton.example", "SQLPROD.corp.riverton.example"], value["aliases"]!.AsArray().Select(a => a!.GetValue<string>()));
        Assert.Empty(_type.Validate(value, F.Def("server"), F.P, FakeContext.Default));
    }

    [Fact]
    public void Blank_aliases_and_platform_are_no_value()
    {
        var value = Assert.IsType<JsonObject>(_type.Normalize(F.J("""{"host":"h","platform":" ","aliases":["", "  "]}"""), F.Def("server")));

        Assert.False(value.ContainsKey("platform"));
        Assert.False(value.ContainsKey("aliases"));
        Assert.Null(_type.Normalize(F.J("""{"aliases":[]}"""), F.Def("server")));
    }

    [Fact]
    public void Platform_is_physical_or_virtual_and_each_alias_a_host_name()
    {
        var value = _type.Normalize(F.J("""{"host":"h","platform":"cloud","aliases":["good.example","not a host",7]}"""), F.Def("server"));

        Assert.Equal(
            [("values.f.aliases[1]", "not a host is not a valid host name."), ("values.f.aliases[2]", "Expected text."), ("values.f.platform", "Choose physical or virtual.")],
            _type.Validate(value, F.Def("server"), F.P, FakeContext.Default).Select(e => (e.Path, e.Message)));
    }

    [Fact]
    public void Aliases_must_be_a_list_of_at_most_fifty()
    {
        var wrong = _type.Normalize(F.J("""{"host":"h","aliases":{"a":1}}"""), F.Def("server"));
        var many = _type.Normalize(F.J($$"""{"host":"h","aliases":[{{string.Join(",", Enumerable.Range(1, 51).Select(i => $"\"a{i}.example\""))}}]}"""), F.Def("server"));

        Assert.Equal([("values.f.aliases", "Expected a list of host names.")], _type.Validate(wrong, F.Def("server"), F.P, FakeContext.Default).Select(e => (e.Path, e.Message)));
        Assert.Equal([("values.f.aliases", "Use at most 50 DNS aliases.")], _type.Validate(many, F.Def("server"), F.P, FakeContext.Default).Select(e => (e.Path, e.Message)));
    }

    [Fact]
    public void Dns_aliases_are_indexed_and_searched_as_host_names()
    {
        var value = _type.Normalize(F.J("""{"host":"sqlclus01-n1.corp.riverton.example","aliases":["HRSQL-P02.corp.riverton.example"]}"""), F.Def("server"));

        Assert.Equal(
            [IndexTerm.Of(IndexTermKind.Host, "sqlclus01-n1.corp.riverton.example"), IndexTerm.Of(IndexTermKind.Host, "hrsql-p02.corp.riverton.example")],
            _type.GetIndexTerms(value, F.Def("server")).Where(t => t.Kind == IndexTermKind.Host));
        Assert.Contains(new SearchText("HRSQL-P02.corp.riverton.example", SearchWeight.Short), _type.GetSearchText(value, F.Def("server")));
    }

    [Fact]
    public void A_template_chooses_the_columns_it_shows()
    {
        Assert.Empty(_type.ValidateSettings(F.Obj("""{"columns":["host","aliases","platform","environment"]}"""), F.P));
        Assert.Empty(_type.ValidateSettings(null, F.P));
        Assert.Equal(
            ServerFieldType.DefaultColumns,
            ["host", "ips", "role", "environment", "url", "notes"]);
        Assert.Equal(["host", "aliases", "platform", "environment"], ServerFieldType.ColumnsOf(F.Def("server", """{"columns":["host","aliases","platform","environment"]}""")));
        Assert.Equal(ServerFieldType.DefaultColumns, ServerFieldType.ColumnsOf(F.Def("server")));
    }

    [Fact]
    public void Columns_are_known_parts_once_each_and_always_include_the_host()
    {
        Assert.Equal(
            [("values.f.columns[1]", "Unknown column 'disk'. Choose from host, aliases, platform, ips, role, environment, url and notes."), ("values.f.columns[2]", "This column is listed twice.")],
            _type.ValidateSettings(F.Obj("""{"columns":["host","disk","host"]}"""), F.P).Select(e => (e.Path, e.Message)));
        Assert.Equal(
            [("values.f.columns", "Servers always show their host.")],
            _type.ValidateSettings(F.Obj("""{"columns":["ips"]}"""), F.P).Select(e => (e.Path, e.Message)));
        Assert.Equal(
            [("values.f.disks", "Unknown setting 'disks'.")],
            _type.ValidateSettings(F.Obj("""{"disks":2}"""), F.P).Select(e => (e.Path, e.Message)));
    }

    [Fact]
    public void Values_in_parts_a_template_doesnt_show_are_kept()
    {
        var value = Assert.IsType<JsonObject>(_type.Normalize(F.J("""{"host":"h","role":"App","url":"https://h.example"}"""), F.Def("server", """{"columns":["host","platform"]}""")));

        Assert.Equal(("App", "https://h.example"), (value["role"]!.GetValue<string>(), value["url"]!.GetValue<string>()));
    }
}
