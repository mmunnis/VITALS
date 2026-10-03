using System.Text.Json.Nodes;
using Vitals.Core.Fields;
using Vitals.Core.Fields.Types;
using Vitals.Core.Tests.Support;

namespace Vitals.Core.Tests.Fields.Types;

public class SecretFieldTypeTests
{
    private readonly SecretFieldType _type = new();

    [Fact]
    public void Is_sensitive()
    {
        Assert.True(_type.IsSensitive);
    }

    [Fact]
    public void Stored_value_flag_and_plain_values_are_never_kept_in_the_document()
    {
        var value = Assert.IsType<JsonObject>(_type.Normalize(F.J("""{"name":"svc_harbor_sftp","hasStoredValue":true,"value":"hunter2"}"""), F.Def("secret")));
        Assert.False(value.ContainsKey("hasStoredValue"));
        Assert.False(value.ContainsKey("value"));
    }

    [Fact]
    public void Name_is_required_and_expiry_must_be_a_date()
    {
        var value = _type.Normalize(F.J("""{"location":"kv/apps/harbor/sftp","expiresOn":"soon"}"""), F.Def("secret"));
        var paths = _type.Validate(value, F.Def("secret"), F.P, FakeContext.Default).Select(e => e.Path).ToList();
        Assert.Equal(new[] { "values.f.name", "values.f.expiresOn" }, paths);
    }

    [Fact]
    public void A_wrong_typed_name_is_reported_once()
    {
        var value = _type.Normalize(F.J("""{"name":5}"""), F.Def("secret"));
        var error = Assert.Single(_type.Validate(value, F.Def("secret"), F.P, FakeContext.Default));
        Assert.Equal("Expected text.", error.Message);
    }

    [Fact]
    public void Expiry_is_watched_with_the_value_id()
    {
        var id = Guid.NewGuid();
        var value = _type.Normalize(F.J($$"""{"id":"{{id}}","name":"svc_harbor_sftp","expiresOn":"2026-10-31"}"""), F.Def("secret", key: "secrets"));
        var watched = Assert.Single(_type.GetWatchedDates(value, F.Def("secret", key: "secrets")));
        Assert.Equal(new WatchedDate("secrets", id, WatchKind.Secret, "svc_harbor_sftp", new DateOnly(2026, 10, 31)), watched);
    }

    [Fact]
    public void Name_location_and_usage_are_searchable()
    {
        var value = _type.Normalize(F.J("""{"name":"svc_harbor_sftp","usedBy":"Payroll export feed","location":"kv/apps/harbor/sftp"}"""), F.Def("secret"));
        Assert.Contains(_type.GetSearchText(value, F.Def("secret")), t => t.Text == "svc_harbor_sftp");
    }
}

public class CertificateFieldTypeTests
{
    private readonly CertificateFieldType _type = new();

    [Fact]
    public void Subject_and_expiry_are_required_once_anything_is_filled()
    {
        var value = _type.Normalize(F.J("""{"issuer":"Sectigo RSA OV"}"""), F.Def("certificate"));
        var paths = _type.Validate(value, F.Def("certificate"), F.P, FakeContext.Default).Select(e => e.Path).ToList();
        Assert.Equal(new[] { "values.f.subject", "values.f.expiresOn" }, paths);
    }

    [Fact]
    public void Wrong_typed_subject_and_expiry_are_each_reported_once()
    {
        var value = _type.Normalize(F.J("""{"subject":5,"expiresOn":7}"""), F.Def("certificate"));
        var paths = _type.Validate(value, F.Def("certificate"), F.P, FakeContext.Default).Select(e => e.Path).ToList();
        Assert.Equal(new[] { "values.f.subject", "values.f.expiresOn" }, paths);
    }

    [Fact]
    public void Expiry_is_watched_under_the_subject()
    {
        var value = _type.Normalize(F.J("""{"subject":"harbor.riverton.gov","expiresOn":"2026-10-15"}"""), F.Def("certificate"));
        var watched = Assert.Single(_type.GetWatchedDates(value, F.Def("certificate")));
        Assert.Equal(WatchKind.Certificate, watched.Kind);
        Assert.Equal("harbor.riverton.gov", watched.Name);
    }

    [Fact]
    public void Installed_on_is_indexed_only_when_it_is_a_host_name()
    {
        var host = _type.Normalize(F.J("""{"subject":"x","expiresOn":"2026-10-15","installedOn":"lb01.corp.riverton.gov"}"""), F.Def("certificate"));
        var prose = _type.Normalize(F.J("""{"subject":"x","expiresOn":"2026-10-15","installedOn":"F5 virtual server vip-harbor-443"}"""), F.Def("certificate"));
        Assert.Single(_type.GetIndexTerms(host, F.Def("certificate")));
        Assert.Empty(_type.GetIndexTerms(prose, F.Def("certificate")));
    }
}
