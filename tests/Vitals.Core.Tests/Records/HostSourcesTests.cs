using Vitals.Core.Fields;
using Vitals.Core.Records;
using Vitals.Core.Templates;
using Vitals.Core.Tests.Support;

namespace Vitals.Core.Tests.Records;

public class HostSourcesTests
{
    private static readonly TemplateDefinition Template = SampleTemplates.WithVendorSection(
        new FieldDefinition { Key = "genericHostName", Section = "vendor", Label = "Generic host name", Type = "hostName", Order = 10 },
        new FieldDefinition { Key = "dnsAliases", Section = "vendor", Label = "DNS aliases", Type = "list", Settings = F.Obj("""{"itemType":"hostName"}"""), Order = 20 },
        new FieldDefinition { Key = "standby", Section = "vendor", Label = "Standby server", Type = "server", Order = 30 });

    private static readonly RecordDocument Document = new()
    {
        Values = F.Obj("""
            {
              "genericHostName": "sqlclus01.corp.riverton.example",
              "dnsAliases": ["payroll-db.corp.riverton.example"],
              "standby": { "host": "sqlstandby.corp.riverton.example" },
              "environments": [
                { "host": "sqlclus01-n1.corp.riverton.example", "aliases": ["HRSQL-P02.corp.riverton.example"] },
                { "host": "sqlclus01-n2.corp.riverton.example" }
              ]
            }
            """),
    };

    private static HostSource Find(string fieldKey, string host) => HostSources.Find(EffectiveLayout.Build(Template, Document), Document, fieldKey, host);

    [Fact]
    public void A_server_in_a_list_or_on_its_own_is_a_server()
    {
        Assert.Equal(new HostSource("environments", "Servers", HostSourceKind.Server, null), Find("environments", "sqlclus01-n2.corp.riverton.example"));
        Assert.Equal(new HostSource("standby", "Standby server", HostSourceKind.Server, null), Find("standby", "SQLSTANDBY.corp.riverton.example"));
    }

    [Fact]
    public void A_servers_dns_alias_names_the_server_it_belongs_to()
    {
        Assert.Equal(
            new HostSource("environments", "Servers", HostSourceKind.ServerAlias, "sqlclus01-n1.corp.riverton.example"),
            Find("environments", "hrsql-p02.corp.riverton.example"));
    }

    [Fact]
    public void Any_other_field_is_named_by_its_label()
    {
        Assert.Equal(new HostSource("genericHostName", "Generic host name", HostSourceKind.Field, null), Find("genericHostName", "sqlclus01.corp.riverton.example"));
        Assert.Equal(new HostSource("dnsAliases", "DNS aliases", HostSourceKind.Field, null), Find("dnsAliases", "payroll-db.corp.riverton.example"));
    }

    [Fact]
    public void A_field_the_layout_no_longer_has_is_named_by_its_key()
    {
        Assert.Equal(new HostSource("gone", "gone", HostSourceKind.Field, null), Find("gone", "old.corp.riverton.example"));
    }
}
