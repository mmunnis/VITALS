using System.Text.Json.Nodes;
using Vitals.Core.Fields;
using Vitals.Core.Fields.Types;
using Vitals.Core.Tests.Support;

namespace Vitals.Core.Tests.Fields.Types;

public class UrlFieldTypeTests
{
    private readonly UrlFieldType _type = new();

    [Fact]
    public void A_plain_string_becomes_a_link_with_an_id()
    {
        var value = Assert.IsType<JsonObject>(_type.Normalize(F.J("\" https://harbor.riverton.gov \""), F.Def("url")));
        Assert.Equal("https://harbor.riverton.gov", value["url"]!.GetValue<string>());
        Assert.True(Guid.TryParse(value["id"]!.GetValue<string>(), out _));
    }

    [Fact]
    public void Existing_ids_are_kept()
    {
        var id = Guid.NewGuid();
        var value = _type.Normalize(F.J($$"""{"id":"{{id}}","url":"https://x.example"}"""), F.Def("url"))!;
        Assert.Equal(id.ToString(), value["id"]!.GetValue<string>());
    }

    [Fact]
    public void Label_without_address_is_an_error()
    {
        var value = _type.Normalize(F.J("""{"label":"Status page"}"""), F.Def("url"));
        var error = Assert.Single(_type.Validate(value, F.Def("url"), F.P, FakeContext.Default));
        Assert.Equal("values.f.url", error.Path);
        Assert.Equal("Enter the address for this link.", error.Message);
    }

    [Fact]
    public void Address_must_be_http()
    {
        var value = _type.Normalize(F.J("""{"url":"ftp://x.example"}"""), F.Def("url"));
        Assert.Equal(Validators.HttpUrlMessage, Assert.Single(_type.Validate(value, F.Def("url"), F.P, FakeContext.Default)).Message);
    }

    [Fact]
    public void Search_includes_label_and_address()
    {
        var value = _type.Normalize(F.J("""{"url":"https://status.northwind.example","label":"Vendor status"}"""), F.Def("url"));
        var texts = _type.GetSearchText(value, F.Def("url")).Select(t => t.Text).ToList();
        Assert.Contains("Vendor status", texts);
        Assert.Contains("https://status.northwind.example", texts);
    }
}

public class IpAddressFieldTypeTests
{
    private readonly IpAddressFieldType _type = new();

    [Fact]
    public void Reports_the_spec_message_for_a_bad_ipv4_address()
    {
        var error = Assert.Single(_type.Validate(F.J("\"10.20.4.311\""), F.Def("ipAddress"), F.P, FakeContext.Default));
        Assert.Equal("10.20.4.311 is not a valid IPv4 address.", error.Message);
    }

    [Fact]
    public void Produces_an_ip_index_term()
    {
        var term = Assert.Single(_type.GetIndexTerms(F.J("\"10.20.4.11\""), F.Def("ipAddress")));
        Assert.Equal(IndexTerm.Of(IndexTermKind.Ip, "10.20.4.11"), term);
    }
}

public class IpAddressIndexTests
{
    [Fact]
    public void Index_terms_use_the_canonical_form()
    {
        var term = Assert.Single(new IpAddressFieldType().GetIndexTerms(F.J("\"FE80::0001\""), F.Def("ipAddress")));
        Assert.Equal(IndexTerm.Of(IndexTermKind.Ip, "fe80::1"), term);
    }
}

public class IpAddressDecimalIndexTests
{
    [Fact]
    public void Leading_zero_octets_are_indexed_as_decimal()
    {
        var term = Assert.Single(new IpAddressFieldType().GetIndexTerms(F.J("\"10.20.4.011\""), F.Def("ipAddress")));
        Assert.Equal(IndexTerm.Of(IndexTermKind.Ip, "10.20.4.11"), term);
    }
}

public class HostNameFieldTypeTests
{
    private readonly HostNameFieldType _type = new();

    [Fact]
    public void Rejects_invalid_host_names()
    {
        var error = Assert.Single(_type.Validate(F.J("\"bad_host.example\""), F.Def("hostName"), F.P, FakeContext.Default));
        Assert.Equal("bad_host.example is not a valid host name.", error.Message);
    }

    [Fact]
    public void Index_terms_are_lower_case()
    {
        var term = Assert.Single(_type.GetIndexTerms(F.J("\"HRAPP-P01.corp.riverton.gov\""), F.Def("hostName")));
        Assert.Equal("hrapp-p01.corp.riverton.gov", term.Value);
        Assert.Equal(IndexTermKind.Host, term.Kind);
    }
}
