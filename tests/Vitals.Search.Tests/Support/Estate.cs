using Vitals.Core.Search;
using Vitals.Search.Index;

namespace Vitals.Search.Tests.Support;

/// <summary>
/// A small estate in an index, as the guide's search examples need it: Harbor HR (alias HHR) with its payroll export
/// feed, a knowledge entry, a server, a certificate and a runbook; SQLCLUS01; Riverton ERP, whose long description
/// mentions Harbor once; and PeopleTrack, archived.
/// </summary>
internal sealed class Estate : IDisposable
{
    public const string Thumbprint = "3A:7F:00:11:22:33:44:55:66:77:88:99:AA:BB:CC:DD:EE:FF:01:02";

    public static readonly Guid VendedTemplate = Guid.Parse("00000000-0000-0000-0000-0000000000a1");
    public static readonly Guid DevelopedTemplate = Guid.Parse("00000000-0000-0000-0000-0000000000a2");

    public Estate()
    {
        Harbor = Docs.System("Harbor HR", owner: "Dana Whitfield", environments: ["production"]);
        Feed = Docs.Component(Harbor, "Payroll export feed", owner: "Dana Whitfield", environments: ["production"]);
        Sql = Docs.System("SQLCLUS01", type: "infrastructure", classCode: "b", owner: "Lena Brooks", environments: ["production", "integration"], template: DevelopedTemplate);
        Erp = Docs.System("Riverton ERP", type: "developed", classCode: "b", owner: "dana whitfield", template: DevelopedTemplate);
        PeopleTrack = Docs.System("PeopleTrack", classCode: "c", archived: true);
        Kb31 = Docs.Knowledge(Feed, 31, "Payroll export fails with SFTP timeout", "Restore firewall rule RIV-HR-SFTP, then rerun the export.");
        Server = Docs.Field(
            Harbor,
            "environments",
            "Servers",
            "hrapp01.riverton.example",
            exact: [.. ExactTerms.Hosts("sqlclus01-n1.riverton.example"), ExactTerms.Ip("10.20.30.41")]) with
        {
            Parts =
            [
                new SearchPart(SearchPartKind.Short, "In Servers", "sqlclus01-n1.riverton.example"),
                new SearchPart(SearchPartKind.Short, "In Servers", "10.20.30.41"),
                new SearchPart(SearchPartKind.Short, "In Servers", "Database listener"),
            ],
        };
        Certificate = Docs.Field(Harbor, "certificates", "Certificates", "CN=hr.riverton.example", exact: ExactTerms.Thumbprint(Thumbprint)!);
        Documents =
        [
            Docs.Record(Harbor, aliases: ["HHR"], shortDescription: "Payroll and HR for county staff"),
            Docs.Field(Harbor, "longDescription", "Long description", "Harbor HR runs payroll for Riverton County. The harbor team owns it.", SearchPartKind.Long),
            Server,
            Certificate,
            Docs.Record(Feed),
            Docs.Field(Feed, "transferMethod", "Transfer method", "SFTP to sftp.northwind.example, 30 s timeout"),
            Kb31,
            Docs.Page(Feed, "runbook.pdf", 2, "Escalate the SFTP timeout to Northwind Bank after two failed retries."),
            Docs.Record(Sql),
            Docs.Record(Erp, shortDescription: "Finance and purchasing"),
            Docs.Field(Erp, "longDescription", "Long description", "Riverton ERP holds the general ledger. Payroll totals arrive from the HR system nightly; see the harbor interface notes in the vendor portal for the full field mapping and the retry schedule.", SearchPartKind.Long),
            Docs.Record(PeopleTrack, shortDescription: "Payroll before Harbor HR (retired)"),
        ];
        Index = SearchIndex.InMemory();
        Index.Replace([Harbor.SystemId, Sql.SystemId, Erp.SystemId, PeopleTrack.SystemId], Documents);
        Index.Commit(new IndexState(ISearchIndex.FormatVersion, 0, 0, []));
    }

    public SearchRecord Harbor { get; }

    public SearchRecord Feed { get; }

    public SearchRecord Sql { get; }

    public SearchRecord Erp { get; }

    public SearchRecord PeopleTrack { get; }

    public SearchDocument Kb31 { get; }

    public SearchDocument Server { get; }

    public SearchDocument Certificate { get; }

    public IReadOnlyList<SearchDocument> Documents { get; }

    public SearchIndex Index { get; }

    public void Dispose() => Index.Dispose();
}
