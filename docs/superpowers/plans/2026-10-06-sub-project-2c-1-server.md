# VITALS sub-project 2c-1: database platforms, the record lookup and what the 2c screens read. Implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ] `) syntax for tracking.

**Goal:** The server side of sub-project 2c (spec 2 section 3 "2c", section 3a, section 5 items 4 to 6, section 9), the first of three plans:
- **Servers** gain DNS aliases and a platform, and a template chooses which server columns it shows.
- **Reference data version 2:** the Infrastructure system type and the Database server and Database templates, applied once to every database.
- **Sample data:** SQLCLUS01, a two-node virtual cluster holding the Payroll database that Harbor HR depends on.
- **`GET records/lookup`:** the record picker's search, by name, alias and host name.
- **`GET attachments/limits`:** the size limit and allowed types, so the browser refuses a file before sending it.
- **Links** name the other record's system, class and template, and a system can list its components' links.

Plan 2c-2 (`docs/superpowers/plans/2026-10-06-sub-project-2c-2-links-picker-databases.md`) builds the record picker, links and the database pages on this; plan 2c-3 (`docs/superpowers/plans/2026-10-06-sub-project-2c-3-knowledge-uploads.md`) builds knowledge entries and uploads.

**Architecture:**
- **Core:** `ServerFieldType` gets `ServerSettings` (`columns`) and normalizes, validates, searches and indexes `aliases` and `platform`. `CoreFields.WithCore` keeps a re-declared core list's item settings when its item type is unchanged. `HostSources` says where a host name sits in a record.
- **Data:** `ReferenceData.Version2` and `SeededTemplates.DatabaseServer`/`Database` (ids `5eed0000-0000-7000-8000-000000000006` and `…07`); `SampleData.SqlClus01Input`/`PayrollDatabaseInput`; `RecordService.LookupAsync` (a new partial, `RecordService.Lookup.cs`); `LinkService.ListForRecordAsync(…, includeComponents)` with richer `RecordLinkView`s.
- **API:** `GET records/lookup` (in the existing `/records` group) and `GET attachments/limits` (in `/attachments`), both open to Readers, documented in OpenAPI and listed in `EndpointProtectionTests`; the client's types are regenerated.
- **No migration.** Reference data and sample data go through the existing services; the server value's new parts live in the record document, and host names in the existing `FieldIndex`. Nothing rewrites stored documents: a record whose servers have no aliases or platform reads as before.

**Tech Stack:** .NET 10, EF Core (SQLite and SQL Server), xUnit; the Angular client only regenerates its API types. No new packages.

**Spec:** spec 2 (`docs/superpowers/specs/2026-10-05-vitals-record-editor-viewer-design.md`) §3 "2c", §3a, §5 items 4–6, §6, §7, §9; spec 1 (`docs/superpowers/specs/2026-10-03-vitals-foundation-design.md`) §4.4 (field types), §4.5 (attachments, links), §4.6 (`FieldIndex`), §7 (seeding). **Approved samples:** `docs/design-samples/sub-project-2c/` (`database-server.html` for the sample data and the templates). **Seeding pattern:** plan 5a (`docs/superpowers/plans/2026-10-04-foundation-phase-5a-seeding.md`).

**Out of scope here:** every screen (plans 2c-2 and 2c-3); search's ranking (sub-project 4); exports (3); the template editor (a later sub-project).

---

## Binding notes handled here

| Requirement or note (source) | Where |
|---|---|
| The Server type gains `platform` (`physical` or `virtual`) and `aliases` (DNS aliases, validated and indexed like `host`); existing values are unaffected (spec 2 §3a, §5 item 5) | Task 1, Decision 16 |
| A `columns` setting on the Server type chooses which of host, aliases, platform, IP, role, environment, URL and notes a template shows; the default is today's set; the Database server template shows host, aliases, platform and environment (spec 2 §3a) | Tasks 1 and 2, Decision 15 |
| A third system type, Infrastructure; the Database server template (pinned Clustered and Generic host name, DNS aliases, Engine and version, Instances, core fields with its chosen server columns, support contacts, certificates and secrets) and the Database template (database name, purpose, data owner, backup schedule, retention, restore procedure, maintenance window, certificates and secrets), with fixed ids …06 and …07 (spec 2 §3a, §5 item 6) | Task 2, Decision 17 |
| Reference data version 2 is applied once to existing databases, like version 1; items an administrator later deletes are never re-created (spec 2 §3a; spec 1 §7; plan 5a) | Task 2 (a version-1 database gets only version 2's items) |
| Host-name search: the generic host name, every server behind it and every DNS alias go into `FieldIndex` (Host) (spec 2 §3a) | Tasks 1 and 3 (the sample cluster's six host terms) |
| Sample data: SQLCLUS01, a two-node virtual cluster with a generic host name and a DNS alias, holding the Payroll database; Harbor HR links to it (spec 2 §3a) | Task 3, Decision 18 |
| Existing records: nothing moves on its own (spec 2 §3a) | Architecture (no migration, no document rewrite) |
| `GET records/lookup?q=&limit=`: systems and components by part of the name or an alias, host names by their start; id, name, kind, the system's name for a component, the template's name, and for a host match the host and the field it came from; `q` trimmed and capped as `GET systems?q=`; 20 by default; Readers; OpenAPI, `EndpointProtectionTests`, regenerated client types (spec 2 §5 item 4, §5) | Task 4, Decision 19 |
| A small endpoint, open to Readers, gives the allowed extensions and the size limit (spec 2 §9) | Task 5, Decision 20 |
| A database server's "Systems that need it" and a database's "Required by" come from the databases' reverse links (spec 2 §9) | Task 6 (`includeComponents`, the other record's system and class); the panels are plan 2c-2's |
| Migrations only if needed | None needed (Architecture) |
| An independent review of the plans and code, with a security lens on uploads, the lookup endpoint and host matching (the 2c brief) | Done while the plans were written; its findings are folded in (Decision 19: ordered, active-only host read; template versions read once; a server described before a certificate) |
| Exit criteria are the plan's own checks (Michael, 2026-10-05) | "Sub-project 2c-1 exit criteria" below |

## Decisions this plan makes (not settled by the spec or the design log)

Numbered on from plan 2b-2's. Plan 2c-3's last task records them, with plans 2c-2's and 2c-3's, in `docs/design-log.md`.

15. **Server columns.** `ServerSettings.Columns` lists the parts a template shows, from host, aliases, platform, ips, role, environment, url and notes, each once, host always ("Servers always show their host."); left out, it is the six every server field had (host, ips, role, environment, url, notes). It governs what the screens show and ask for, never what is kept: parts a template leaves out are still normalized and checked. A template sets it on the core Environments field through the list's `itemSettings`; `CoreFields.WithCore` keeps a re-declared core list's `itemSettings` when its item type is the core one, and keeps the core settings otherwise (the validator already refuses another item type, and now also checks the columns).
16. **DNS aliases and platform.** `aliases` is a list of host names, given as a list or as one text split at commas, semicolons and white space; items are trimmed, blanks and repeats (ignoring case) dropped; at most 50 ("Use at most 50 DNS aliases."), each a valid host name. Aliases are searched (short text) and indexed as Host terms. `platform` is stored in lower case and must be `physical` or `virtual` ("Choose physical or virtual."). A server's notes stay its notes.
17. **The two templates.** Database server (system): Overview first, then a Database server section (order 15) with Clustered (checkbox, pinned), Generic host name (host name, pinned), DNS aliases (list of host names), Engine and version (text) and Instances (a table of Instance and Port, both text: a port is a name, not an amount, and must not read as 1,433); Environments re-declared with the columns host, aliases, platform and environment; support contacts required, as on the other system templates; certificates and secrets. Database (component): a Database section with Database name (pinned), Instance (the server's instance that holds it; the approved sample shows it, though spec 2 §3a doesn't list it), Data owner (a contact, pinned), Purpose (multiline), Backup schedule, Retention and Maintenance window; a Restore procedure section with the rich-text procedure; certificates and secrets. The Infrastructure type sorts after Vended and Developed.
18. **The sample cluster.** SQLCLUS01 (Infrastructure, class A, owner Nadia Kerr, also known as "Production SQL cluster"): clustered; generic host name `sqlclus01.corp.riverton.example`; DNS aliases `sqlprod` and `payroll-db`; SQL Server 2022 Enterprise, CU 14; instances MSSQLSERVER (1433) and REPORTING (14333); two virtual Production nodes, the first with the DNS alias `hrsql-p02` ("Its name before the 2025 move"); three contacts; a certificate expiring in 48 days and a secret. Its component, the Payroll database (type Infrastructure): HarborPayroll on MSSQLSERVER, data owner Priya Raman, a five-step restore procedure and a secret. Links: Harbor HR and its Payroll export feed depend on the Payroll database; SQLCLUS01 depends on Active Directory. Knowledge entries KB-0039 and KB-0045 (on SQLCLUS01) and KB-0041 (on the database), dated in number order a few weeks before the brief's today, and a review 25 days ago. The counter moves to 45. Every date keeps its distance from today, as the other sample dates do.
19. **The lookup.** `RecordService.LookupAsync(new RecordLookupQuery(q, limit))`: `q` trimmed, at most 100 characters (a 400 at `q`, as `GET systems`); `limit` 1 to 50, 20 by default (a 400 at `limit`); under 2 characters, no matches. Active systems and components are read (name, short description, aliases, type, template, a component's system) and matched in memory: the name contains `q`, else an alias does (the alias is returned); names that start with `q` first, then names that contain it, then aliases, each by name. Host names: `FieldIndex` Host rows whose value starts with `q` in lower case (EF turns `StartsWith` into a LIKE with its wildcards escaped; the test of that runs on SQLite, and SQL Server rests on EF's translation), of active records, ordered by value then record and capped at 1,000 rows; one result per record and host, ordered by host then record name. Each host is described by `HostSources.Find` from its record's document and template version (each version read once): a server's host, one of a server's DNS aliases (with the server's host), or another field (its key and label); when several fields of a record name the host, the server wins, then the server's alias, then the field keys in ordinal order. `limit` applies to each of the three groups. The response is one list, systems first, then components, then host names; a host match carries `host: { name, fieldKey, fieldLabel, source, serverHost }` (a nested object, so no enum in the OpenAPI document is nullable).
20. **The upload limits** come from `StorageOptions`: `maxBytes`, `maxSizeText` ("25 MB") and `extensions` (lower case, no dot), as the upload checks them. Nothing else about storage is exposed.
21. **Links.** `RecordLinkView` gains `RecordId` (the record whose side it is), `OtherRecordSystemId`, `OtherRecordSystemName`, `OtherRecordClassCode` (a system's, or a component's system's) and `OtherRecordTemplateId`. `ListForRecordAsync(id, includeComponents)` with `includeComponents` adds the links of `ComponentsBelow.Of` the record (the components its page shows: active ones, or those archived in the same batch), the record's own first, then each component's in name order; a link between two of them is listed on each side.

## Conventions for every task

- Start from `main` after PR #21 merged (`21e266f`, the 2c spec update and samples), on a new branch `feature/2c`: `git switch -c feature/2c origin/main`. Each plan ships as its own pull request from that branch; plans 2c-2 and 2c-3 continue on it after the pull request before theirs has merged.
- Run every command from the repository root. The shell needs .NET 10 and Node.js 24 on the `PATH` (README, "Getting started"). Commit trailers name the model that wrote the commit.
- `dotnet build` and `dotnet test` never need Node.js; regenerating the client's types does (Tasks 4 to 6).
- Playwright needs ports 5180 and 4200 free: stop any `dotnet run` of your own first.
- **Counts at the start:** Core 429, Data 588, Api 666 tests; the client 494; Playwright 40. The expected outputs below show each task's counts.

## File map (created or changed in this plan)

```
src/Vitals.Core/Fields/JsonRead.cs                         Strings(): a JSON array of strings
src/Vitals.Core/Fields/Types/ServerFieldType.cs             ServerSettings (columns), aliases, platform
src/Vitals.Core/Templates/CoreFields.cs                     a re-declared core list keeps its item settings
src/Vitals.Core/Records/HostSources.cs                      where a host name sits in a record
src/Vitals.Data/Seeding/ReferenceData.cs                    Version2
src/Vitals.Data/Seeding/SeededTemplates.cs                  Database server, Database
src/Vitals.Data/Seeding/SampleData.cs, SampleDataSeeder.cs  SQLCLUS01 and the Payroll database
src/Vitals.Data/Records/RecordService.Lookup.cs             LookupAsync
src/Vitals.Data/Links/LinkService.cs                        richer link views, includeComponents
src/Vitals.Api/Contracts/LookupContracts.cs                 RecordLookupItemResponse, RecordLookupHostResponse
src/Vitals.Api/Contracts/AttachmentContracts.cs             UploadLimitsResponse
src/Vitals.Api/Contracts/ReviewAndLinkContracts.cs          RecordLinkResponse's new members
src/Vitals.Api/Endpoints/RecordEndpoints.cs                 GET records/lookup
src/Vitals.Api/Endpoints/AttachmentEndpoints.cs             GET attachments/limits
src/Vitals.Api/Endpoints/LinkEndpoints.cs                   includeComponents
client/src/app/api/schema.d.ts                              regenerated
client/src/app/records/testing.ts                           link() fixture builder
client/e2e/accessibility.spec.ts                            4 class-A systems
tests/…                                                     the tests of each task
```

---

### Task 1: Servers: DNS aliases, a platform, and the columns a template shows

Decisions 15 and 16. The server type gets two optional parts, `aliases` (DNS aliases: host names checked, searched and
indexed like `host`) and `platform` (`physical` or `virtual`), and a setting, `columns`, that says which parts a
template shows. Parts a template leaves out are still kept and checked, so no value is lost when a template stops
asking for one. A template sets the columns of its core Environments field through that list's item settings, which
`CoreFields.WithCore` now keeps when the item type stays the same (the validator already refuses another item type).

**Files:**
- Modify: `src/Vitals.Core/Fields/JsonRead.cs`, `src/Vitals.Core/Fields/Types/ServerFieldType.cs`, `src/Vitals.Core/Templates/CoreFields.cs`
- Test: `tests/Vitals.Core.Tests/Fields/Types/ContactAndServerTests.cs`, `tests/Vitals.Core.Tests/Templates/CoreFieldsTests.cs`, `tests/Vitals.Core.Tests/Templates/TemplateDefinitionValidatorTests.cs`

- [ ] **Step 1: Write the failing tests**

In `tests/Vitals.Core.Tests/Fields/Types/ContactAndServerTests.cs`, replace:

```csharp
        Assert.Contains(IndexTerm.Of(IndexTermKind.Environment, "production"), terms);
    }
}
```

with:

```csharp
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
```

In `tests/Vitals.Core.Tests/Templates/CoreFieldsTests.cs`, replace:

```csharp
        Assert.Equal("list", field.Type);
    }
}
```

with:

```csharp
        Assert.Equal("list", field.Type);
    }

    [Fact]
    public void A_template_may_choose_the_server_columns_of_its_environments()
    {
        var template = new TemplateDefinition
        {
            Fields =
            [
                new FieldDefinition
                {
                    Key = "environments",
                    Section = "environments",
                    Label = "Servers",
                    Type = "list",
                    Settings = F.Obj("""{"itemType":"server","itemSettings":{"columns":["host","aliases","platform","environment"]}}"""),
                    Order = 10,
                },
            ],
        };

        var field = CoreFields.WithCore(template).Fields.Single(f => f.Key == "environments");

        Assert.Equal("""{"itemType":"server","itemSettings":{"columns":["host","aliases","platform","environment"]}}""", field.Settings!.ToJsonString());
    }

    [Fact]
    public void Settings_of_another_item_type_are_not_taken()
    {
        var template = new TemplateDefinition
        {
            Fields = [new FieldDefinition { Key = "environments", Section = "environments", Label = "Servers", Type = "list", Settings = F.Obj("""{"itemType":"hostName"}""") }],
        };

        Assert.Equal("""{"itemType":"server"}""", CoreFields.WithCore(template).Fields.Single(f => f.Key == "environments").Settings!.ToJsonString());
    }
}
```

In `tests/Vitals.Core.Tests/Templates/TemplateDefinitionValidatorTests.cs`, replace:

```csharp
        Assert.Equal("The type of a core field cannot change.", error.Message);
    }
}
```

with:

```csharp
        Assert.Equal("The type of a core field cannot change.", error.Message);
    }

    [Fact]
    public void Server_columns_chosen_for_the_core_environments_are_checked()
    {
        var template = new TemplateDefinition
        {
            Fields = [SampleTemplates.Field("environments", "list", section: "environments", settingsJson: """{"itemType":"server","itemSettings":{"columns":["host","racks"]}}""")],
        };

        var error = Assert.Single(_validator.Validate(template));

        Assert.Equal("fields[0].settings.itemSettings.columns[1]", error.Path);
    }
}
```

- [ ] **Step 2: Run them to see them fail**

```bash
dotnet build Vitals.slnx 2>&1 | grep -oE "error CS[0-9]+: [^[]+" | sort -u
```

Expected:

```text
error CS0117: 'ServerFieldType' does not contain a definition for 'ColumnsOf' 
error CS0117: 'ServerFieldType' does not contain a definition for 'DefaultColumns' 
```

The new tests use `ServerFieldType.ColumnsOf` and `DefaultColumns`, which don't exist yet.

- [ ] **Step 3: Implement**

In `src/Vitals.Core/Fields/JsonRead.cs`, replace:

```csharp
    }

    public static Guid? Guid(JsonNode? node) => System.Guid.TryParse(String(node), out var g) ? g : null;

```

with:

```csharp
    }

    /// <summary>A JSON array of strings as a list; null when it is not one.</summary>
    public static IReadOnlyList<string>? Strings(JsonNode? node) =>
        node is JsonArray array && array.All(IsString) ? array.Select(item => String(item)!).ToList() : null;

    public static Guid? Guid(JsonNode? node) => System.Guid.TryParse(String(node), out var g) ? g : null;

```

Replace the whole of `src/Vitals.Core/Fields/Types/ServerFieldType.cs` with:

```csharp
using System.Text.Json.Nodes;

namespace Vitals.Core.Fields.Types;

/// <summary>
/// The server type's settings: which of a server's parts a template shows (sub-project 2 spec 3a), in order. Null
/// means <see cref="ServerFieldType.DefaultColumns"/>. Parts a template leaves out are still kept and checked.
/// </summary>
public sealed class ServerSettings
{
    public IReadOnlyList<string>? Columns { get; init; }
}

/// <summary>
/// Value: { id, host, aliases[], platform, ips[], role, environment, url, notes }. <c>aliases</c> are DNS aliases that
/// point at this server, checked and indexed as host names like <c>host</c>; <c>platform</c> is <c>physical</c> or
/// <c>virtual</c>.
/// </summary>
public sealed class ServerFieldType : FieldTypeBase<ServerSettings>
{
    /// <summary>The most DNS aliases one server can have.</summary>
    public const int MaxAliases = 50;

    /// <summary>The parts a template can show, in the order they are named in messages.</summary>
    public static readonly IReadOnlyList<string> Columns = ["host", "aliases", "platform", "ips", "role", "environment", "url", "notes"];

    /// <summary>The parts a template shows when it doesn't choose (every server field before 2c).</summary>
    public static readonly IReadOnlyList<string> DefaultColumns = ["host", "ips", "role", "environment", "url", "notes"];

    public static readonly IReadOnlyList<string> Platforms = ["physical", "virtual"];

    private static readonly string[] TextParts = ["host", "platform", "role", "environment", "url", "notes"];
    private static readonly string[] ShortStrings = ["host", "platform", "role", "environment", "url"];
    private static readonly string[] LongStrings = ["notes"];
    private static readonly char[] Separators = [',', ' ', ';', '\n', '\r', '\t'];

    public override string Key => "server";

    public override string DisplayName => "Server";

    public override string Description => "A host with its DNS aliases, platform, IP addresses, role, environment, URL and notes.";

    public override bool IsScalar => false;

    /// <summary>The columns a field shows: its template's choice, or <see cref="DefaultColumns"/>.</summary>
    public static IReadOnlyList<string> ColumnsOf(FieldDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        var settings = JsonRead.Strings(definition.Settings?["columns"]);
        return settings is { Count: > 0 } chosen && chosen.All(Columns.Contains) ? chosen : DefaultColumns;
    }

    public override JsonNode? Normalize(JsonNode? value, FieldDefinition definition) =>
        ObjectValue.Normalize(value, TextParts, static (source, result) =>
        {
            if (result["platform"] is { } platform && JsonRead.String(platform) is { } text)
            {
                result["platform"] = text.ToLowerInvariant();
            }

            var ips = CopyList(source["ips"], result, "ips", distinct: false);
            var aliases = CopyList(source["aliases"], result, "aliases", distinct: true);
            return ips || aliases;
        });

    protected override IEnumerable<FieldError> ValidateParsedSettings(ServerSettings settings, FieldPath path)
    {
        if (settings.Columns is not { } columns)
        {
            yield break;
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < columns.Count; i++)
        {
            var column = columns[i];
            if (column is null || !Columns.Contains(column))
            {
                yield return Error(path.Property("columns").Index(i), $"Unknown column '{column}'. Choose from {string.Join(", ", Columns.Take(Columns.Count - 1))} and {Columns[^1]}.");
            }
            else if (!seen.Add(column))
            {
                yield return Error(path.Property("columns").Index(i), "This column is listed twice.");
            }
        }

        if (!columns.Contains("host"))
        {
            yield return Error(path.Property("columns"), "Servers always show their host.");
        }
    }

    public override IEnumerable<FieldError> Validate(JsonNode? value, FieldDefinition definition, FieldPath path, IFieldValidationContext context)
    {
        if (value is null)
        {
            yield break;
        }

        if (value is not JsonObject server)
        {
            yield return Error(path, "Expected a server.");
            yield break;
        }

        foreach (var error in ObjectValue.WrongTypeErrors(server, TextParts, path))
        {
            yield return error;
        }

        foreach (var error in ObjectValue.LengthErrors(server, ShortStrings, LongStrings, path))
        {
            yield return error;
        }

        var host = JsonRead.String(server["host"]);
        if (server["host"] is null)
        {
            yield return Error(path.Property("host"), "Enter a host name.");
        }
        else if (host is not null && !Validators.IsHostName(host))
        {
            yield return Error(path.Property("host"), $"{host} is not a valid host name.");
        }

        switch (server["ips"])
        {
            case null:
                break;
            case JsonArray ips:
                for (var i = 0; i < ips.Count; i++)
                {
                    var ip = JsonRead.String(ips[i]);
                    if (ip is null)
                    {
                        yield return Error(path.Property("ips").Index(i), "Expected text.");
                    }
                    else if (!Validators.IsIpAddress(ip))
                    {
                        yield return Error(path.Property("ips").Index(i), Validators.IpAddressError(ip));
                    }
                }

                break;
            default:
                yield return Error(path.Property("ips"), "Expected a list of IP addresses.");
                break;
        }

        switch (server["aliases"])
        {
            case null:
                break;
            case JsonArray aliases:
                if (aliases.Count > MaxAliases)
                {
                    yield return Error(path.Property("aliases"), $"Use at most {MaxAliases} DNS aliases.");
                    break;
                }

                for (var i = 0; i < aliases.Count; i++)
                {
                    var alias = JsonRead.String(aliases[i]);
                    if (alias is null)
                    {
                        yield return Error(path.Property("aliases").Index(i), "Expected text.");
                    }
                    else if (!Validators.IsHostName(alias))
                    {
                        yield return Error(path.Property("aliases").Index(i), $"{alias} is not a valid host name.");
                    }
                }

                break;
            default:
                yield return Error(path.Property("aliases"), "Expected a list of host names.");
                break;
        }

        if (JsonRead.String(server["platform"]) is { } platform && !Platforms.Contains(platform))
        {
            yield return Error(path.Property("platform"), "Choose physical or virtual.");
        }

        if (JsonRead.String(server["environment"]) is { } environment && !context.IsKnownEnvironment(environment))
        {
            yield return Error(path.Property("environment"), $"{environment} is not a configured environment.");
        }

        if (JsonRead.String(server["url"]) is { } url && !Validators.IsHttpUrl(url))
        {
            yield return Error(path.Property("url"), Validators.HttpUrlMessage);
        }
    }

    public override bool HasValue(JsonNode? value, FieldDefinition definition) => !string.IsNullOrWhiteSpace(ObjectValue.Str(value, "host"));

    public override IEnumerable<SearchText> GetSearchText(JsonNode? value, FieldDefinition definition)
    {
        foreach (var text in ObjectValue.Short(value, "host", "role"))
        {
            yield return text;
        }

        foreach (var alias in ListPart(value, "aliases"))
        {
            yield return new SearchText(alias, SearchWeight.Short);
        }

        foreach (var ip in ListPart(value, "ips"))
        {
            yield return new SearchText(ip, SearchWeight.Short);
        }

        if (ObjectValue.Str(value, "notes") is { Length: > 0 } notes)
        {
            yield return new SearchText(notes, SearchWeight.Long);
        }
    }

    public override IEnumerable<IndexTerm> GetIndexTerms(JsonNode? value, FieldDefinition definition)
    {
        if (ObjectValue.Str(value, "host") is { Length: > 0 } host)
        {
            yield return IndexTerm.Of(IndexTermKind.Host, host);
        }

        foreach (var alias in ListPart(value, "aliases"))
        {
            yield return IndexTerm.Of(IndexTermKind.Host, alias);
        }

        foreach (var ip in ListPart(value, "ips").Select(Validators.CanonicalIp).Distinct())
        {
            yield return IndexTerm.Of(IndexTermKind.Ip, ip);
        }

        if (ObjectValue.Str(value, "environment") is { Length: > 0 } environment)
        {
            yield return IndexTerm.Of(IndexTermKind.Environment, environment);
        }
    }

    /// <summary>The strings of a list part (ips, aliases); other items are left to validation.</summary>
    private static IEnumerable<string> ListPart(JsonNode? value, string part) =>
        value is JsonObject { } server && server[part] is JsonArray items
            ? items.Select(JsonRead.String).OfType<string>()
            : [];

    /// <summary>
    /// Copies a list part: one text is split at commas, semicolons and white space; items are trimmed and blanks dropped
    /// (with <paramref name="distinct"/>, repeats too, ignoring case). Anything else is copied for validation to report.
    /// True when something was copied.
    /// </summary>
    private static bool CopyList(JsonNode? source, JsonObject result, string part, bool distinct)
    {
        IEnumerable<JsonNode?> items;
        if (source is null)
        {
            return false;
        }

        if (JsonRead.IsString(source))
        {
            items = JsonRead.String(source)!
                .Split(Separators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(text => (JsonNode?)JsonValue.Create(text));
        }
        else if (source is JsonArray array)
        {
            items = array
                .Select(item => JsonRead.IsString(item) ? JsonRead.TrimmedString(item) is { } s ? JsonValue.Create(s) : null : item?.DeepClone())
                .Where(item => item is not null);
        }
        else
        {
            result[part] = source.DeepClone();
            return true;
        }

        if (distinct)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            items = items.Where(item => JsonRead.String(item) is not { } text || seen.Add(text));
        }

        var list = new JsonArray(items.ToArray());
        if (list.Count == 0)
        {
            return false;
        }

        result[part] = list;
        return true;
    }
}
```

In `src/Vitals.Core/Templates/CoreFields.cs`, replace:

```csharp
/// <summary>
/// Sections and fields every template has (spec 4.2). Templates may override label, help, order,
/// required and pinned for core fields, but never their type, section or settings.
/// </summary>
public static class CoreFields
```

with:

```csharp
/// <summary>
/// Sections and fields every template has (spec 4.2). Templates may override label, help, order,
/// required and pinned for core fields, but never their type or section. Their settings stay the core ones, except
/// that a re-declared core list of the same item type keeps its own item settings: a template chooses the server
/// columns of its environments (sub-project 2 spec 3a). Any other list setting a template re-declares is checked by the
/// validator and then left out.
/// </summary>
public static class CoreFields
```

In `src/Vitals.Core/Templates/CoreFields.cs`, replace:

```csharp

            fields.Add(field.Key is { } key && coreFields.Remove(key, out var core)
                ? core with { Label = field.Label, Help = field.Help, Order = field.Order, Required = field.Required, Pinned = field.Pinned }
                : field);
        }

        fields.AddRange(CreateFields().Where(f => coreFields.ContainsKey(f.Key)));
        return new TemplateDefinition { Sections = sections, Fields = fields };
    }
}
```

with:

```csharp

            fields.Add(field.Key is { } key && coreFields.Remove(key, out var core)
                ? core with { Label = field.Label, Help = field.Help, Order = field.Order, Required = field.Required, Pinned = field.Pinned, Settings = SettingsOf(core, field) }
                : field);
        }

        fields.AddRange(CreateFields().Where(f => coreFields.ContainsKey(f.Key)));
        return new TemplateDefinition { Sections = sections, Fields = fields };
    }

    /// <summary>The core settings, with the declared item settings when the declaration keeps the core shape.</summary>
    private static JsonObject? SettingsOf(FieldDefinition core, FieldDefinition declared) =>
        declared.Settings?["itemSettings"] is JsonObject itemSettings && FieldShape.SameShape(core, declared)
            ? new JsonObject { ["itemType"] = core.Settings?["itemType"]?.DeepClone(), ["itemSettings"] = itemSettings.DeepClone() }
            : core.Settings;
}
```

- [ ] **Step 4: Run the tests**

```bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\("
dotnet test Vitals.slnx --no-build 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+" | sort
```

Expected:

```text
    0 Warning(s)
    0 Error(s)
Passed!  - Failed:     0, Passed:   440, Skipped:     0, Total:   440
Passed!  - Failed:     0, Passed:   588, Skipped:     0, Total:   588
Passed!  - Failed:     0, Passed:   666, Skipped:     0, Total:   666
```

Core has 11 more tests (8 for the server type, 2 for core fields, 1 for the validator).

- [ ] **Step 5: Commit**

```bash
git add src/Vitals.Core/Fields/JsonRead.cs \
  src/Vitals.Core/Fields/Types/ServerFieldType.cs \
  src/Vitals.Core/Templates/CoreFields.cs \
  tests/Vitals.Core.Tests/Fields/Types/ContactAndServerTests.cs \
  tests/Vitals.Core.Tests/Templates/CoreFieldsTests.cs \
  tests/Vitals.Core.Tests/Templates/TemplateDefinitionValidatorTests.cs
git commit -m "feat(core): servers gain DNS aliases and a platform, and a template chooses which server columns it shows

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 2: Reference data version 2: Infrastructure, Database server and Database

Decision 17. Version 2 of the reference data adds the Infrastructure system type and the two templates of spec 2
section 3a, with their fixed ids. A database at version 1 gets only these; a new one gets both versions. The tests
that counted version 1's items now count both versions (13 lookup values, 2 settings, 1 counter, 7 templates), and the
version a seeded database records is 2.

**Files:**
- Modify: `src/Vitals.Data/Seeding/ReferenceData.cs`, `src/Vitals.Data/Seeding/SeededTemplates.cs`
- Test: `tests/Vitals.Api.Tests/SeedingStartupTests.cs`, `tests/Vitals.Data.Tests/Seeding/ReferenceDataSeederTests.cs`

- [ ] **Step 1: Write the failing tests**

In `tests/Vitals.Api.Tests/SeedingStartupTests.cs`, replace:

```csharp

        Assert.Equal(
            ["Developed System", "Integration", "Interface", "Scheduled Job", "Vended System"],
            templates.Select(t => t!["name"]!.GetValue<string>()));
        Assert.Equal(Vitals.Data.Seeding.SeededTemplates.VendedSystemId, templates.Single(t => t!["name"]!.GetValue<string>() == "Vended System")!.Id());
```

with:

```csharp

        Assert.Equal(
            ["Database", "Database server", "Developed System", "Integration", "Interface", "Scheduled Job", "Vended System"],
            templates.Select(t => t!["name"]!.GetValue<string>()));
        Assert.Equal(Vitals.Data.Seeding.SeededTemplates.VendedSystemId, templates.Single(t => t!["name"]!.GetValue<string>() == "Vended System")!.Id());
```

In `tests/Vitals.Data.Tests/Seeding/ReferenceDataSeederTests.cs`, replace:

```csharp

    [Fact]
    public async Task A_new_database_gets_the_lookups_settings_counter_and_templates_of_version_1()
    {
        var result = await SeedAsync();

        Assert.Equal((0, 1, 12, 2, 1, 5), Counts(result));
        Assert.Empty(result.TemplatesSkipped);
        Assert.Equal(["Vended", "Developed"], (await LookupsAsync(LookupCategories.SystemType)).Values.Select(v => v.Code));
        Assert.Equal(
            [("A", 90), ("B", 180), ("C", 365), ("D", 365)],
```

with:

```csharp

    [Fact]
    public async Task A_new_database_gets_the_lookups_settings_counter_and_templates_of_versions_1_and_2()
    {
        var result = await SeedAsync();

        Assert.Equal((0, 2, 13, 2, 1, 7), Counts(result));
        Assert.Empty(result.TemplatesSkipped);
        Assert.Equal(["Vended", "Developed", "Infrastructure"], (await LookupsAsync(LookupCategories.SystemType)).Values.Select(v => v.Code));
        Assert.Equal(
            [("A", 90), ("B", 180), ("C", 365), ("D", 365)],
```

In `tests/Vitals.Data.Tests/Seeding/ReferenceDataSeederTests.cs`, replace:

```csharp
            [("depends-on", "Depends on", "Required by"), ("integrates-with", "Integrates with", "Integrated with"), ("replaced-by", "Replaced by", "Replaces")],
            (await LookupsAsync(LookupCategories.LinkType)).Values.Select(v => (v.Code, v.Label, v.InverseLabel!)));
        Assert.Equal(1, (await LookupsAsync(LookupCategories.SystemType)).Version);

        var settings = await _host.RunAsync<SettingsService, SettingsSnapshot>(s => s.GetAsync());
        Assert.Equal((365, 1L), (settings.Values.DefaultReviewCycleDays, settings.Version));
        Assert.Equal([90, 30, 7], settings.Values.ExpiryReminderWindows);
        Assert.Equal(
            ("1", 0L),
            await _host.ReadAsync(async db => (
                (await db.AppSettings.SingleAsync(s => s.Key == ReferenceDataSeeder.VersionKey)).Value,
                (await db.Counters.SingleAsync(c => c.Name == KnowledgeEntryService.CounterName)).Value)));

        Assert.Equal(
            [
                (SeededTemplates.DevelopedSystemId, "Developed System", TemplateAppliesTo.System),
                (SeededTemplates.IntegrationId, "Integration", TemplateAppliesTo.Component),
```

with:

```csharp
            [("depends-on", "Depends on", "Required by"), ("integrates-with", "Integrates with", "Integrated with"), ("replaced-by", "Replaced by", "Replaces")],
            (await LookupsAsync(LookupCategories.LinkType)).Values.Select(v => (v.Code, v.Label, v.InverseLabel!)));
        Assert.Equal(2, (await LookupsAsync(LookupCategories.SystemType)).Version);

        var settings = await _host.RunAsync<SettingsService, SettingsSnapshot>(s => s.GetAsync());
        Assert.Equal((365, 1L), (settings.Values.DefaultReviewCycleDays, settings.Version));
        Assert.Equal([90, 30, 7], settings.Values.ExpiryReminderWindows);
        Assert.Equal(
            ("2", 0L),
            await _host.ReadAsync(async db => (
                (await db.AppSettings.SingleAsync(s => s.Key == ReferenceDataSeeder.VersionKey)).Value,
                (await db.Counters.SingleAsync(c => c.Name == KnowledgeEntryService.CounterName)).Value)));

        Assert.Equal(
            [
                (SeededTemplates.DatabaseId, "Database", TemplateAppliesTo.Component),
                (SeededTemplates.DatabaseServerId, "Database server", TemplateAppliesTo.System),
                (SeededTemplates.DevelopedSystemId, "Developed System", TemplateAppliesTo.System),
                (SeededTemplates.IntegrationId, "Integration", TemplateAppliesTo.Component),
```

In `tests/Vitals.Data.Tests/Seeding/ReferenceDataSeederTests.cs`, replace:

```csharp
        await SeedAsync();

        foreach (var id in new[] { SeededTemplates.VendedSystemId, SeededTemplates.DevelopedSystemId, SeededTemplates.InterfaceId, SeededTemplates.IntegrationId, SeededTemplates.ScheduledJobId })
        {
            var template = await _host.RunAsync<TemplateService, TemplateDetails>(async t => (await t.GetAsync(id)).Value!);
```

with:

```csharp
        await SeedAsync();

        foreach (var id in new[] { SeededTemplates.VendedSystemId, SeededTemplates.DevelopedSystemId, SeededTemplates.InterfaceId, SeededTemplates.IntegrationId, SeededTemplates.ScheduledJobId, SeededTemplates.DatabaseServerId, SeededTemplates.DatabaseId })
        {
            var template = await _host.RunAsync<TemplateService, TemplateDetails>(async t => (await t.GetAsync(id)).Value!);
```

In `tests/Vitals.Data.Tests/Seeding/ReferenceDataSeederTests.cs`, replace:

```csharp

    [Fact]
    public async Task Seeding_again_changes_nothing()
    {
```

with:

```csharp

    [Fact]
    public async Task A_database_at_version_1_gets_only_the_items_of_version_2()
    {
        await SeedAsync(ReferenceData.Version1);
        var renamed = await _host.RunAsync<LookupService, OperationResult<LookupList>>(async l =>
        {
            var types = (await l.ListAsync(LookupCategories.SystemType, includeInactive: true)).Value!;
            return await l.ReplaceCategoryAsync(LookupCategories.SystemType, types.Values.Select(v => v.Code == "Vended" ? v with { Label = "Bought in" } : v).ToList(), types.Version);
        });
        Assert.True(renamed.IsOk);

        var result = await SeedAsync();

        Assert.Equal((1, 2, 1, 0, 0, 2), Counts(result));
        Assert.Equal([("Vended", "Bought in"), ("Developed", "Developed"), ("Infrastructure", "Infrastructure")], (await LookupsAsync(LookupCategories.SystemType)).Values.Select(v => (v.Code, v.Label)));
        Assert.Equal(7, (await TemplatesAsync()).Count);
    }

    [Fact]
    public async Task The_database_server_template_pins_clustered_and_the_generic_host_name_and_shows_four_server_columns()
    {
        await SeedAsync();

        var template = await _host.RunAsync<TemplateService, TemplateDetails>(async t => (await t.GetAsync(SeededTemplates.DatabaseServerId)).Value!);
        var layout = EffectiveLayout.Build(template.Definition, new RecordDocument());
        var fields = layout.Sections.SelectMany(s => s.Fields).ToDictionary(f => f.Definition.Key, f => f.Definition);

        Assert.Equal(TemplateAppliesTo.System, template.AppliesTo);
        Assert.Equal(["overview", "databaseServer", "environments", "supportContacts", "certificatesAndSecrets"], layout.Sections.Select(s => s.Section.Key));
        Assert.Equal(["clustered", "genericHostName"], fields.Values.Where(f => f.Pinned).Select(f => f.Key));
        Assert.Equal(("checkbox", "hostName", "hostName", "table"), (fields["clustered"].Type, fields["genericHostName"].Type, fields["dnsAliases"].Settings!["itemType"]!.GetValue<string>(), fields["instances"].Type));
        Assert.Equal(["host", "aliases", "platform", "environment"], Vitals.Core.Fields.Types.ServerFieldType.ColumnsOf(fields[CoreFields.Environments] with { Settings = fields[CoreFields.Environments].Settings!["itemSettings"]!.AsObject() }));
        Assert.True(fields[CoreFields.SupportContacts].Required);
    }

    [Fact]
    public async Task The_database_template_is_a_component_with_its_name_and_data_owner_pinned()
    {
        await SeedAsync();

        var template = await _host.RunAsync<TemplateService, TemplateDetails>(async t => (await t.GetAsync(SeededTemplates.DatabaseId)).Value!);
        var fields = EffectiveLayout.Build(template.Definition, new RecordDocument()).Sections.SelectMany(s => s.Fields).ToDictionary(f => f.Definition.Key, f => f.Definition);

        Assert.Equal(TemplateAppliesTo.Component, template.AppliesTo);
        Assert.Equal(["databaseName", "dataOwner"], fields.Values.Where(f => f.Pinned).Select(f => f.Key));
        Assert.Equal(
            [("databaseName", "text"), ("instance", "text"), ("dataOwner", "contact"), ("purpose", "text"), ("backupSchedule", "text"), ("retention", "text"), ("maintenanceWindow", "text"), ("restoreProcedure", "richText")],
            fields.Values.Where(f => f.Section is "database" or "restore").Select(f => (f.Key, f.Type)));
        Assert.False(fields[CoreFields.SupportContacts].Required);
    }

    [Fact]
    public async Task Seeding_again_changes_nothing()
    {
```

In `tests/Vitals.Data.Tests/Seeding/ReferenceDataSeederTests.cs`, replace:

```csharp
        var again = await SeedAsync();

        Assert.Equal((1, 1, 0, 0, 0, 0), Counts(again));
        Assert.Equal(events, await _host.ReadAsync(db => db.AuditEvents.CountAsync()));
        Assert.Equal(1, (await LookupsAsync(LookupCategories.Environment)).Version);
```

with:

```csharp
        var again = await SeedAsync();

        Assert.Equal((2, 2, 0, 0, 0, 0), Counts(again));
        Assert.Equal(events, await _host.ReadAsync(db => db.AuditEvents.CountAsync()));
        Assert.Equal(1, (await LookupsAsync(LookupCategories.Environment)).Version);
```

In `tests/Vitals.Data.Tests/Seeding/ReferenceDataSeederTests.cs`, replace:

```csharp
        var events = await _host.ReadAsync(db => db.AuditEvents.AsNoTracking().ToListAsync());

        Assert.All(events, e => Assert.Equal(("System", null, AuditAction.Create), (e.UserName, e.UserId, e.Action)));
        Assert.Equal(12, events.Count(e => e.EntityType == AuditEntityTypes.LookupValue));
        Assert.Equal(5, events.Count(e => e.EntityType == AuditEntityTypes.Template));
        Assert.Contains(events, e => e.EntityType == AuditEntityTypes.Setting && e.EntityId == ReferenceDataSeeder.VersionKey);
    }
```

with:

```csharp
        var events = await _host.ReadAsync(db => db.AuditEvents.AsNoTracking().ToListAsync());

        Assert.All(events, e => Assert.Equal(("System", null), (e.UserName, e.UserId)));
        Assert.All(events.Where(e => e.EntityId != ReferenceDataSeeder.VersionKey), e => Assert.Equal(AuditAction.Create, e.Action));
        Assert.Equal(13, events.Count(e => e.EntityType == AuditEntityTypes.LookupValue));
        Assert.Equal(7, events.Count(e => e.EntityType == AuditEntityTypes.Template));
        Assert.Contains(events, e => e.EntityType == AuditEntityTypes.Setting && e.EntityId == ReferenceDataSeeder.VersionKey);
    }
```

In `tests/Vitals.Data.Tests/Seeding/ReferenceDataSeederTests.cs`, replace:

```csharp
        Assert.Equal([("Development", "Development"), ("Production", "Live")], (await LookupsAsync(LookupCategories.Environment)).Values.Select(v => (v.Code, v.Label)));
        Assert.True((await TemplatesAsync()).Single(t => t.Id == SeededTemplates.ScheduledJobId).IsArchived);
        Assert.Equal(5, (await TemplatesAsync()).Count);
    }

```

with:

```csharp
        Assert.Equal([("Development", "Development"), ("Production", "Live")], (await LookupsAsync(LookupCategories.Environment)).Values.Select(v => (v.Code, v.Label)));
        Assert.True((await TemplatesAsync()).Single(t => t.Id == SeededTemplates.ScheduledJobId).IsArchived);
        Assert.Equal(7, (await TemplatesAsync()).Count);
    }

```

In `tests/Vitals.Data.Tests/Seeding/ReferenceDataSeederTests.cs`, replace:

```csharp
        var result = await SeedAsync();

        Assert.Equal((0, 1, 11, 1, 1, 4), Counts(result));
        Assert.Equal(["Interface"], result.TemplatesSkipped);
        Assert.Equal([("vended", "Bought in"), ("Developed", "Developed")], (await LookupsAsync(LookupCategories.SystemType)).Values.Select(v => (v.Code, v.Label)));
        Assert.Equal("Our own.", (await TemplatesAsync()).Single(t => t.Name == "Interface").Description);
        Assert.Equal(180, (await _host.RunAsync<SettingsService, SettingsSnapshot>(s => s.GetAsync())).Values.DefaultReviewCycleDays);
```

with:

```csharp
        var result = await SeedAsync();

        Assert.Equal((0, 2, 12, 1, 1, 6), Counts(result));
        Assert.Equal(["Interface"], result.TemplatesSkipped);
        Assert.Equal([("vended", "Bought in"), ("Developed", "Developed"), ("Infrastructure", "Infrastructure")], (await LookupsAsync(LookupCategories.SystemType)).Values.Select(v => (v.Code, v.Label)));
        Assert.Equal("Our own.", (await TemplatesAsync()).Single(t => t.Name == "Interface").Description);
        Assert.Equal(180, (await _host.RunAsync<SettingsService, SettingsSnapshot>(s => s.GetAsync())).Values.DefaultReviewCycleDays);
```

In `tests/Vitals.Data.Tests/Seeding/ReferenceDataSeederTests.cs`, replace:

```csharp
        });

        Assert.Equal((0, 1, 12, 2, 1, 5), Counts(await SeedAsync()));
    }

```

with:

```csharp
        });

        Assert.Equal((0, 2, 13, 2, 1, 7), Counts(await SeedAsync()));
    }

```

In `tests/Vitals.Data.Tests/Seeding/ReferenceDataSeederTests.cs`, replace:

```csharp
        var warning = Assert.Single(_host.Logs.Entries, e => e.Level == LogLevel.Warning && e.Category == typeof(ReferenceDataSeeder).FullName);
        Assert.Contains("version 9", warning.Message, StringComparison.Ordinal);
        Assert.Contains("version 1", warning.Message, StringComparison.Ordinal);
    }

```

with:

```csharp
        var warning = Assert.Single(_host.Logs.Entries, e => e.Level == LogLevel.Warning && e.Category == typeof(ReferenceDataSeeder).FullName);
        Assert.Contains("version 9", warning.Message, StringComparison.Ordinal);
        Assert.Contains("version 2", warning.Message, StringComparison.Ordinal);
    }

```

In `tests/Vitals.Data.Tests/Seeding/ReferenceDataSeederTests.cs`, replace:

```csharp
        });

        Assert.Equal((0, 1, 0, 0, 0, 0), Counts(result));
        Assert.Equal(12, await _host.ReadAsync(db => db.LookupValues.CountAsync()));
        Assert.Equal(5, (await TemplatesAsync()).Count);
    }

```

with:

```csharp
        });

        Assert.Equal((0, 2, 0, 0, 0, 0), Counts(result));
        Assert.Equal(13, await _host.ReadAsync(db => db.LookupValues.CountAsync()));
        Assert.Equal(7, (await TemplatesAsync()).Count);
    }

```

In `tests/Vitals.Data.Tests/Seeding/ReferenceDataSeederTests.cs`, replace:

```csharp
        });

        Assert.Equal((0, 1, 0, 0, 0, 0), Counts(result));
        Assert.Equal(5, (await TemplatesAsync()).Count);
    }

```

with:

```csharp
        });

        Assert.Equal((0, 2, 0, 0, 0, 0), Counts(result));
        Assert.Equal(7, (await TemplatesAsync()).Count);
    }

```

In `tests/Vitals.Data.Tests/Seeding/ReferenceDataSeederTests.cs`, replace:

```csharp
        });

        Assert.Equal(2, attempts);
        Assert.Equal((0, 1, 12, 2, 1, 5), Counts(result));
        Assert.Equal(12, await _host.ReadAsync(db => db.LookupValues.CountAsync()));
        Assert.Equal(5, (await TemplatesAsync()).Count);
    }

```

with:

```csharp
        });

        // Version 1 twice, then version 2 once.
        Assert.Equal(3, attempts);
        Assert.Equal((0, 2, 13, 2, 1, 7), Counts(result));
        Assert.Equal(13, await _host.ReadAsync(db => db.LookupValues.CountAsync()));
        Assert.Equal(7, (await TemplatesAsync()).Count);
    }

```

In `tests/Vitals.Data.Tests/Seeding/ReferenceDataSeederTests.cs`, replace:

```csharp
    public void Seeded_template_definitions_read_back_as_written()
    {
        foreach (var template in ReferenceData.Version1.Templates)
        {
            var definition = JsonSerializer.Deserialize<TemplateDefinition>(template.DefinitionJson, StrictOptions)!;
```

with:

```csharp
    public void Seeded_template_definitions_read_back_as_written()
    {
        foreach (var template in ReferenceData.Versions.SelectMany(v => v.Templates))
        {
            var definition = JsonSerializer.Deserialize<TemplateDefinition>(template.DefinitionJson, StrictOptions)!;
```

- [ ] **Step 2: Run them to see them fail**

```bash
dotnet build Vitals.slnx 2>&1 | grep -oE "error CS[0-9]+: [^[]+" | sort -u
```

Expected:

```text
error CS0117: 'SeededTemplates' does not contain a definition for 'DatabaseId' 
error CS0117: 'SeededTemplates' does not contain a definition for 'DatabaseServerId' 
```

`SeededTemplates.DatabaseServerId` and `DatabaseId` don't exist yet.

- [ ] **Step 3: Implement**

In `src/Vitals.Data/Seeding/ReferenceData.cs`, replace:

```csharp
        [SeededTemplates.VendedSystem, SeededTemplates.DevelopedSystem, SeededTemplates.Interface, SeededTemplates.Integration, SeededTemplates.ScheduledJob]);

    /// <summary>Every version, oldest first. The last one's number is the version a fully seeded database records.</summary>
    public static IReadOnlyList<ReferenceDataVersion> Versions { get; } = [Version1];
}
```

with:

```csharp
        [SeededTemplates.VendedSystem, SeededTemplates.DevelopedSystem, SeededTemplates.Interface, SeededTemplates.Integration, SeededTemplates.ScheduledJob]);

    /// <summary>
    /// Version 2 (sub-project 2 spec 3a): the Infrastructure system type and the Database server and Database templates.
    /// A database that already has version 1 gets only these.
    /// </summary>
    public static ReferenceDataVersion Version2 { get; } = new(
        2,
        [new(LookupCategories.SystemType, new LookupValue("Infrastructure", "Infrastructure", 30))],
        [],
        [],
        [SeededTemplates.DatabaseServer, SeededTemplates.Database]);

    /// <summary>Every version, oldest first. The last one's number is the version a fully seeded database records.</summary>
    public static IReadOnlyList<ReferenceDataVersion> Versions { get; } = [Version1, Version2];
}
```

In `src/Vitals.Data/Seeding/SeededTemplates.cs`, replace:

```csharp

/// <summary>
/// The five templates of spec 4.2, with fixed ids so a seeded template is recognised whatever an administrator does
/// to it. Each has a Certificates and secrets section. The two system templates re-declare the core field
/// <c>supportContacts</c> to make it required; a re-declared core field keeps its core type and section (Phase 1).
/// </summary>
```

with:

```csharp

/// <summary>
/// The templates of spec 4.2 (reference data version 1) and of sub-project 2 spec 3a (version 2: Database server and
/// Database), with fixed ids so a seeded template is recognised whatever an administrator does to it. Each has a
/// Certificates and secrets section. The two system templates re-declare the core field
/// <c>supportContacts</c> to make it required; a re-declared core field keeps its core type and section (Phase 1).
/// </summary>
```

In `src/Vitals.Data/Seeding/SeededTemplates.cs`, replace:

```csharp
    public static readonly Guid IntegrationId = Guid.Parse("5eed0000-0000-7000-8000-000000000004");
    public static readonly Guid ScheduledJobId = Guid.Parse("5eed0000-0000-7000-8000-000000000005");

    public static SeedTemplate VendedSystem { get; } = new(
```

with:

```csharp
    public static readonly Guid IntegrationId = Guid.Parse("5eed0000-0000-7000-8000-000000000004");
    public static readonly Guid ScheduledJobId = Guid.Parse("5eed0000-0000-7000-8000-000000000005");
    public static readonly Guid DatabaseServerId = Guid.Parse("5eed0000-0000-7000-8000-000000000006");
    public static readonly Guid DatabaseId = Guid.Parse("5eed0000-0000-7000-8000-000000000007");

    public static SeedTemplate VendedSystem { get; } = new(
```

In `src/Vitals.Data/Seeding/SeededTemplates.cs`, replace:

```csharp
        }
        """);
}
```

with:

```csharp
        }
        """);

    /// <summary>
    /// A database server or cluster (sub-project 2 spec 3a): a system of the Infrastructure type. "Clustered" and the
    /// generic host name are pinned to the header; its DNS aliases and its servers' (host, DNS aliases, platform and
    /// environment) are host names the record picker finds it by. Its databases are components on the Database template.
    /// </summary>
    public static SeedTemplate DatabaseServer { get; } = new(
        DatabaseServerId,
        "Database server",
        TemplateAppliesTo.System,
        "A database server or cluster that other systems share: its generic host name, DNS aliases, engine and instances. Each database is a component.",
        """
        {
          "sections": [
            { "key": "overview", "title": "Overview", "order": 10 },
            { "key": "databaseServer", "title": "Database server", "order": 15 },
            { "key": "certificatesAndSecrets", "title": "Certificates and secrets", "order": 60 }
          ],
          "fields": [
            { "key": "clustered", "section": "databaseServer", "label": "Clustered", "type": "checkbox", "help": "Its databases move between nodes behind a generic host name.", "order": 10, "pinned": true },
            { "key": "genericHostName", "section": "databaseServer", "label": "Generic host name", "type": "hostName", "help": "The name applications connect to. Shown in the header; the record picker finds this server by it.", "order": 20, "pinned": true },
            { "key": "dnsAliases", "section": "databaseServer", "label": "DNS aliases", "type": "list", "settings": { "itemType": "hostName" }, "help": "Names that point at the server or cluster as a whole. Each is checked as a host name, and the record picker finds this server by any of them.", "order": 30 },
            { "key": "engine", "section": "databaseServer", "label": "Engine and version", "type": "text", "help": "For example “SQL Server 2022” or “PostgreSQL 16”.", "order": 40 },
            { "key": "instances", "section": "databaseServer", "label": "Instances", "type": "table", "settings": { "columns": [
              { "key": "instance", "label": "Instance", "type": "text" },
              { "key": "port", "label": "Port", "type": "text" }
            ] }, "order": 50 },
            { "key": "environments", "section": "environments", "label": "Servers", "type": "list", "settings": { "itemType": "server", "itemSettings": { "columns": ["host", "aliases", "platform", "environment"] } }, "help": "The servers behind it.", "order": 10 },
            { "key": "supportContacts", "section": "supportContacts", "label": "Support contacts", "type": "list", "help": "Who to call, inside and outside the county.", "required": true, "order": 10 },
            { "key": "certificates", "section": "certificatesAndSecrets", "label": "Certificates", "type": "list", "settings": { "itemType": "certificate" }, "order": 10 },
            { "key": "secrets", "section": "certificatesAndSecrets", "label": "Secrets", "type": "list", "settings": { "itemType": "secret" }, "order": 20 }
          ]
        }
        """);

    /// <summary>
    /// One database on a database server (sub-project 2 spec 3a), a component, so a server holds any number. Systems
    /// that use it link to it ("Depends on"); its page and its server's gather those links.
    /// </summary>
    public static SeedTemplate Database { get; } = new(
        DatabaseId,
        "Database",
        TemplateAppliesTo.Component,
        "One database on a database server: its name, purpose, data owner, backups and how to restore it.",
        """
        {
          "sections": [
            { "key": "database", "title": "Database", "order": 40 },
            { "key": "restore", "title": "Restore procedure", "order": 50 },
            { "key": "certificatesAndSecrets", "title": "Certificates and secrets", "order": 60 }
          ],
          "fields": [
            { "key": "databaseName", "section": "database", "label": "Database name", "type": "text", "help": "As the server knows it, for example HarborPayroll.", "order": 10, "pinned": true },
            { "key": "instance", "section": "database", "label": "Instance", "type": "text", "help": "The server's instance that holds it, for example MSSQLSERVER.", "order": 15 },
            { "key": "dataOwner", "section": "database", "label": "Data owner", "type": "contact", "help": "Who decides what the data is for and who may see it.", "order": 20, "pinned": true },
            { "key": "purpose", "section": "database", "label": "Purpose", "type": "text", "settings": { "multiline": true }, "order": 30 },
            { "key": "backupSchedule", "section": "database", "label": "Backup schedule", "type": "text", "order": 40 },
            { "key": "retention", "section": "database", "label": "Retention", "type": "text", "order": 50 },
            { "key": "maintenanceWindow", "section": "database", "label": "Maintenance window", "type": "text", "order": 60 },
            { "key": "restoreProcedure", "section": "restore", "label": "Restore procedure", "type": "richText", "help": "The steps, in order, and who to tell first.", "order": 10 },
            { "key": "certificates", "section": "certificatesAndSecrets", "label": "Certificates", "type": "list", "settings": { "itemType": "certificate" }, "order": 10 },
            { "key": "secrets", "section": "certificatesAndSecrets", "label": "Secrets", "type": "list", "settings": { "itemType": "secret" }, "order": 20 }
          ]
        }
        """);
}
```

- [ ] **Step 4: Run the tests**

```bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\("
dotnet test Vitals.slnx --no-build 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+" | sort
```

Expected:

```text
    0 Warning(s)
    0 Error(s)
Passed!  - Failed:     0, Passed:   440, Skipped:     0, Total:   440
Passed!  - Failed:     0, Passed:   591, Skipped:     0, Total:   591
Passed!  - Failed:     0, Passed:   666, Skipped:     0, Total:   666
```

- [ ] **Step 5: Commit**

```bash
git add src/Vitals.Data/Seeding/ReferenceData.cs \
  src/Vitals.Data/Seeding/SeededTemplates.cs \
  tests/Vitals.Api.Tests/SeedingStartupTests.cs \
  tests/Vitals.Data.Tests/Seeding/ReferenceDataSeederTests.cs
git commit -m "feat(data): reference data version 2: the Infrastructure type and the Database server and Database templates

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 3: Sample data: SQLCLUS01 and its Payroll database

Decision 18. New development databases also get SQLCLUS01, a two-node virtual SQL Server cluster on the Database
server template (a generic host name, two DNS aliases, a server with a DNS alias of its own), holding the Payroll
database on the Database template. Harbor HR and its Payroll export feed depend on the database, and SQLCLUS01 on
Active Directory; three knowledge entries and a review match the approved sample `database-server.html`. The
counts in the seeding tests move with it (12 records, 9 knowledge entries, 6 links, 3 reviews), and the end-to-end
keyboard test now finds 4 class-A systems.

**Files:**
- Modify: `src/Vitals.Data/Seeding/SampleData.cs`, `src/Vitals.Data/Seeding/SampleDataSeeder.cs`
- Test: `client/e2e/accessibility.spec.ts`, `tests/Vitals.Api.Tests/SeedingStartupTests.cs`, `tests/Vitals.Data.Tests/Seeding/SampleContentTests.cs`, `tests/Vitals.Data.Tests/Seeding/SampleDataSeederTests.cs`

- [ ] **Step 1: Write the failing tests**

In `client/e2e/accessibility.spec.ts`, replace:

```ts
  expect(order).toEqual([
    'f-type',
    'Class A, 3 systems',
    'Class B, no systems',
    'Class C, 2 systems',
```

with:

```ts
  expect(order).toEqual([
    'f-type',
    'Class A, 4 systems',
    'Class B, no systems',
    'Class C, 2 systems',
```

In `tests/Vitals.Api.Tests/SeedingStartupTests.cs`, replace:

```csharp
        var systems = await ItemsAsync(admin, "/api/v1/systems");
        Assert.Equal(
            ["Active Directory", "Harbor HR", "Keystone Access", "Permit Portal", "Riverton ERP"],
            systems.Select(s => s!["name"]!.GetValue<string>()).Order(StringComparer.Ordinal));

```

with:

```csharp
        var systems = await ItemsAsync(admin, "/api/v1/systems");
        Assert.Equal(
            ["Active Directory", "Harbor HR", "Keystone Access", "Permit Portal", "Riverton ERP", "SQLCLUS01"],
            systems.Select(s => s!["name"]!.GetValue<string>()).Order(StringComparer.Ordinal));

```

In `tests/Vitals.Api.Tests/SeedingStartupTests.cs`, replace:

```csharp
        using var scope = host.Services.CreateScope();

        Assert.Equal(10, await scope.ServiceProvider.GetRequiredService<VitalsDbContext>().Records.CountAsync());
        Assert.DoesNotContain(logs.Entries, e => e.Level == LogLevel.Warning && e.Message.Contains("outside Development", StringComparison.Ordinal));
    }
```

with:

```csharp
        using var scope = host.Services.CreateScope();

        Assert.Equal(12, await scope.ServiceProvider.GetRequiredService<VitalsDbContext>().Records.CountAsync());
        Assert.DoesNotContain(logs.Entries, e => e.Level == LogLevel.Warning && e.Message.Contains("outside Development", StringComparison.Ordinal));
    }
```

In `tests/Vitals.Data.Tests/Seeding/SampleContentTests.cs`, replace:

```csharp

    [Fact]
    public void The_knowledge_entries_are_the_briefs_six()
    {
        var entries = SampleData.KnowledgeEntries(new SampleDates(SampleDates.BriefToday));

        Assert.Equal(
            [
                (31L, "Payroll export feed", "Marcus Lee", new DateTime(2026, 9, 12, 15, 0, 0)),
                (27L, "SAML sign-in connector", "Dana Whitfield", new DateTime(2026, 8, 2, 15, 0, 0)),
```

with:

```csharp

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
```

In `tests/Vitals.Data.Tests/Seeding/SampleContentTests.cs`, replace:

```csharp
                SampleData.HarborHrInput(dates), SampleData.PayrollExportFeedInput(dates), SampleData.NightlyRosterSyncInput(), SampleData.SamlSignInConnectorInput(),
                SampleData.PermitPortalInput(), SampleData.KeystoneAccessInput(), SampleData.ManagementConsoleInput(dates),
            }.Select(i => $"{i.OwnerEmail} {i.Document}")
            .Concat(SampleData.KnowledgeEntries(dates).Select(e => $"{e.Entry.Symptoms} {e.Entry.Cause} {e.Entry.Solution}")));
```

with:

```csharp
                SampleData.HarborHrInput(dates), SampleData.PayrollExportFeedInput(dates), SampleData.NightlyRosterSyncInput(), SampleData.SamlSignInConnectorInput(),
                SampleData.PermitPortalInput(), SampleData.KeystoneAccessInput(), SampleData.ManagementConsoleInput(dates),
                SampleData.SqlClus01Input(dates), SampleData.PayrollDatabaseInput(dates),
            }.Select(i => $"{i.OwnerEmail} {i.Document}")
            .Concat(SampleData.KnowledgeEntries(dates).Select(e => $"{e.Entry.Symptoms} {e.Entry.Cause} {e.Entry.Solution}")));
```

In `tests/Vitals.Data.Tests/Seeding/SampleDataSeederTests.cs`, replace:

```csharp
        var records = await _host.ReadAsync(db => db.Records.AsNoTracking().ToListAsync());
        Assert.Equal(
            ["Active Directory", "Harbor HR", "Keystone Access", "PeopleTrack", "Permit Portal", "Riverton ERP"],
            records.OfType<SystemRecord>().Select(r => r.Name).Order(StringComparer.Ordinal));
        Assert.Equal(
            [("Harbor HR", "Nightly roster sync"), ("Harbor HR", "Payroll export feed"), ("Harbor HR", "SAML sign-in connector"), ("Keystone Access", "Management console")],
            records.OfType<ComponentRecord>().Select(c => (records.Single(r => r.Id == c.SystemId).Name, c.Name)).Order());
        var harbor = records.OfType<SystemRecord>().Single(r => r.Name == SampleData.HarborHr);
        Assert.Equal(("Vended", "A", "Dana Whitfield", "dana.whitfield@riverton.example", SeededTemplates.VendedSystemId), (harbor.TypeCode, harbor.ClassCode, harbor.OwnerName, harbor.OwnerEmail, harbor.TemplateId));
        Assert.Equal(["HRIS", "Harbor", "the HR system"], harbor.Aliases);
        Assert.Equal(
            [("Payroll export feed", SeededTemplates.InterfaceId, "Developed"), ("Nightly roster sync", SeededTemplates.ScheduledJobId, "Developed"), ("SAML sign-in connector", SeededTemplates.IntegrationId, "Vended"), ("Management console", SeededTemplates.IntegrationId, "Vended")],
            records.OfType<ComponentRecord>().OrderBy(c => c.CreatedAt).ThenBy(c => c.Id).Select(c => (c.Name, c.TemplateId, c.TypeCode!)));
        Assert.Equal(("Developed", "A", "Jordan Castillo"), records.Where(r => r.Name == SampleData.PermitPortal).Select(r => (r.TypeCode!, ((SystemRecord)r).ClassCode!, r.OwnerName!)).Single());
```

with:

```csharp
        var records = await _host.ReadAsync(db => db.Records.AsNoTracking().ToListAsync());
        Assert.Equal(
            ["Active Directory", "Harbor HR", "Keystone Access", "PeopleTrack", "Permit Portal", "Riverton ERP", "SQLCLUS01"],
            records.OfType<SystemRecord>().Select(r => r.Name).Order(StringComparer.Ordinal));
        Assert.Equal(
            [("Harbor HR", "Nightly roster sync"), ("Harbor HR", "Payroll export feed"), ("Harbor HR", "SAML sign-in connector"), ("Keystone Access", "Management console"), ("SQLCLUS01", "Payroll database")],
            records.OfType<ComponentRecord>().Select(c => (records.Single(r => r.Id == c.SystemId).Name, c.Name)).Order());
        var harbor = records.OfType<SystemRecord>().Single(r => r.Name == SampleData.HarborHr);
        Assert.Equal(("Vended", "A", "Dana Whitfield", "dana.whitfield@riverton.example", SeededTemplates.VendedSystemId), (harbor.TypeCode, harbor.ClassCode, harbor.OwnerName, harbor.OwnerEmail, harbor.TemplateId));
        Assert.Equal(["HRIS", "Harbor", "the HR system"], harbor.Aliases);
        Assert.Equal(
            [("Payroll export feed", SeededTemplates.InterfaceId, "Developed"), ("Nightly roster sync", SeededTemplates.ScheduledJobId, "Developed"), ("SAML sign-in connector", SeededTemplates.IntegrationId, "Vended"), ("Management console", SeededTemplates.IntegrationId, "Vended"), ("Payroll database", SeededTemplates.DatabaseId, "Infrastructure")],
            records.OfType<ComponentRecord>().OrderBy(c => c.CreatedAt).ThenBy(c => c.Id).Select(c => (c.Name, c.TemplateId, c.TypeCode!)));
        Assert.Equal(("Developed", "A", "Jordan Castillo"), records.Where(r => r.Name == SampleData.PermitPortal).Select(r => (r.TypeCode!, ((SystemRecord)r).ClassCode!, r.OwnerName!)).Single());
```

In `tests/Vitals.Data.Tests/Seeding/SampleDataSeederTests.cs`, replace:

```csharp
                (27, "SAML sign-in connector", "Dana Whitfield", Today.AddDays(-62)),
                (31, "Payroll export feed", "Marcus Lee", Today.AddDays(-21)),
            ],
            entries.OrderBy(e => e.Number).Select(e => ((int)e.Number, e.Record, e.CreatedBy, DateOnly.FromDateTime(e.CreatedAt))));
        Assert.Equal(31, await _host.ReadAsync(async db => (await db.Counters.SingleAsync(c => c.Name == KnowledgeEntryService.CounterName)).Value));

        var harbor = await RecordAsync(SampleData.HarborHr);
```

with:

```csharp
                (27, "SAML sign-in connector", "Dana Whitfield", Today.AddDays(-62)),
                (31, "Payroll export feed", "Marcus Lee", Today.AddDays(-21)),
                (39, "SQLCLUS01", "Nadia Kerr", Today.AddDays(-18)),
                (41, "Payroll database", "Nadia Kerr", Today.AddDays(-16)),
                (45, "SQLCLUS01", "Nadia Kerr", Today.AddDays(-12)),
            ],
            entries.OrderBy(e => e.Number).Select(e => ((int)e.Number, e.Record, e.CreatedBy, DateOnly.FromDateTime(e.CreatedAt))));
        Assert.Equal(45, await _host.ReadAsync(async db => (await db.Counters.SingleAsync(c => c.Name == KnowledgeEntryService.CounterName)).Value));

        var harbor = await RecordAsync(SampleData.HarborHr);
```

In `tests/Vitals.Data.Tests/Seeding/SampleDataSeederTests.cs`, replace:

```csharp
            k.CreateAsync(harbor.Id, new KnowledgeEntryInput { Title = "A new entry", Solution = "<p>Fixed.</p>" }));

        Assert.Equal("KB-0032", created.Value!.DisplayNumber);
    }

```

with:

```csharp
            k.CreateAsync(harbor.Id, new KnowledgeEntryInput { Title = "A new entry", Solution = "<p>Fixed.</p>" }));

        Assert.Equal("KB-0046", created.Value!.DisplayNumber);
    }

```

In `tests/Vitals.Data.Tests/Seeding/SampleDataSeederTests.cs`, replace:

```csharp
        Assert.True(permit.NextReviewDue < Today, "Permit Portal's review is overdue.");
        Assert.Equal(Today.AddDays(90), (await RecordAsync(SampleData.KeystoneAccess)).NextReviewDue);
        Assert.Equal(2, await _host.ReadAsync(db => db.Reviews.CountAsync()));
    }

```

with:

```csharp
        Assert.True(permit.NextReviewDue < Today, "Permit Portal's review is overdue.");
        Assert.Equal(Today.AddDays(90), (await RecordAsync(SampleData.KeystoneAccess)).NextReviewDue);
        var cluster = await RecordAsync(SampleData.SqlClus01);
        Assert.Equal((Today.AddDays(-25), Today.AddDays(65)), (DateOnly.FromDateTime(cluster.LastReviewedAt!.Value), cluster.NextReviewDue));
        Assert.Equal(Today.AddDays(48), watches.Single(w => w.Name == "sqlclus01.corp.riverton.example").ExpiresOn);
        Assert.Equal(Today.AddDays(179), watches.Single(w => w.Name == "sql_harbor_app").ExpiresOn);
        Assert.Equal(3, await _host.ReadAsync(db => db.Reviews.CountAsync()));
    }

```

In `tests/Vitals.Data.Tests/Seeding/SampleDataSeederTests.cs`, replace:

```csharp
        var links = await _host.RunAsync<LinkService, IReadOnlyList<RecordLinkView>>(async l => (await l.ListForRecordAsync(harbor.Id)).Value!);
        Assert.Equal(
            [("Depends on", "Riverton ERP", false), ("Integrates with", "Active Directory", false), ("Replaces", "PeopleTrack", true)],
            links.Select(l => (l.Label, l.OtherRecordName, l.OtherRecordIsArchived)));

```

with:

```csharp
        var links = await _host.RunAsync<LinkService, IReadOnlyList<RecordLinkView>>(async l => (await l.ListForRecordAsync(harbor.Id)).Value!);
        Assert.Equal(
            [("Depends on", "Payroll database", false), ("Depends on", "Riverton ERP", false), ("Integrates with", "Active Directory", false), ("Replaces", "PeopleTrack", true)],
            links.Select(l => (l.Label, l.OtherRecordName, l.OtherRecordIsArchived)));

```

In `tests/Vitals.Data.Tests/Seeding/SampleDataSeederTests.cs`, replace:

```csharp

        Assert.All(events, e => Assert.Equal("System", e.UserName));
        Assert.Equal(6, events.Count(e => e.EntityType == AuditEntityTypes.System && e.Action == AuditAction.Create));
        Assert.Equal(4, events.Count(e => e.EntityType == AuditEntityTypes.Component && e.Action == AuditAction.Create));
        Assert.Equal(6, events.Count(e => e.EntityType == AuditEntityTypes.KnowledgeEntry));
        Assert.Equal(2, events.Count(e => e.EntityType == AuditEntityTypes.Review && e.Action == AuditAction.Review));
        Assert.Equal(3, events.Count(e => e.EntityType == AuditEntityTypes.Link));
        Assert.Single(events, e => e.EntityType == AuditEntityTypes.System && e.Action == AuditAction.Archive);
        Assert.Single(events, e => e.EntityType == AuditEntityTypes.SecretValue && e.Action == AuditAction.Create);
```

with:

```csharp

        Assert.All(events, e => Assert.Equal("System", e.UserName));
        Assert.Equal(7, events.Count(e => e.EntityType == AuditEntityTypes.System && e.Action == AuditAction.Create));
        Assert.Equal(5, events.Count(e => e.EntityType == AuditEntityTypes.Component && e.Action == AuditAction.Create));
        Assert.Equal(9, events.Count(e => e.EntityType == AuditEntityTypes.KnowledgeEntry));
        Assert.Equal(3, events.Count(e => e.EntityType == AuditEntityTypes.Review && e.Action == AuditAction.Review));
        Assert.Equal(6, events.Count(e => e.EntityType == AuditEntityTypes.Link));
        Assert.Single(events, e => e.EntityType == AuditEntityTypes.System && e.Action == AuditAction.Archive);
        Assert.Single(events, e => e.EntityType == AuditEntityTypes.SecretValue && e.Action == AuditAction.Create);
```

In `tests/Vitals.Data.Tests/Seeding/SampleDataSeederTests.cs`, replace:

```csharp
        Assert.False(added);
        Assert.Equal(1, await _host.ReadAsync(db => db.Records.CountAsync(r => r.Name == SampleData.HarborHr)));
        Assert.Equal(6, await _host.ReadAsync(db => db.KnowledgeEntries.CountAsync()));
    }

```

with:

```csharp
        Assert.False(added);
        Assert.Equal(1, await _host.ReadAsync(db => db.Records.CountAsync(r => r.Name == SampleData.HarborHr)));
        Assert.Equal(9, await _host.ReadAsync(db => db.KnowledgeEntries.CountAsync()));
    }

```

In `tests/Vitals.Data.Tests/Seeding/SampleDataSeederTests.cs`, replace:

```csharp
        Assert.True(added);
        Assert.Equal(2, attempts);
        Assert.Equal(10, await _host.ReadAsync(db => db.Records.CountAsync()));
        Assert.Equal(6, await _host.ReadAsync(db => db.KnowledgeEntries.CountAsync()));
    }

```

with:

```csharp
        Assert.True(added);
        Assert.Equal(2, attempts);
        Assert.Equal(12, await _host.ReadAsync(db => db.Records.CountAsync()));
        Assert.Equal(9, await _host.ReadAsync(db => db.KnowledgeEntries.CountAsync()));
    }

```

In `tests/Vitals.Data.Tests/Seeding/SampleDataSeederTests.cs`, replace:

```csharp
    }

    private static string RecordValues(RecordEntity record) => RecordDocument.FromJson(record.Document).Values.ToJsonString();
}
```

with:

```csharp
    }

    [Fact]
    public async Task Sqlclus01_is_a_two_node_virtual_cluster_holding_the_payroll_database()
    {
        await SeedAsync();
        var cluster = await DetailsAsync(SampleData.SqlClus01);
        var payroll = await DetailsAsync(SampleData.PayrollDatabase);

        Assert.Equal((SeededTemplates.DatabaseServerId, "Infrastructure", "A", "Nadia Kerr"), (cluster.TemplateId, cluster.TypeCode, cluster.ClassCode, cluster.OwnerName));
        Assert.Empty(cluster.MissingRequired);
        Assert.Equal(
            ["sqlclus01-n1.corp.riverton.example", "sqlclus01-n2.corp.riverton.example"],
            cluster.Document.Values["environments"]!.AsArray().Select(s => s!["host"]!.GetValue<string>()));
        Assert.All(cluster.Document.Values["environments"]!.AsArray(), s => Assert.Equal("virtual", s!["platform"]!.GetValue<string>()));
        Assert.Equal(
            ["hrsql-p02.corp.riverton.example", "payroll-db.corp.riverton.example", "sqlclus01-n1.corp.riverton.example", "sqlclus01-n2.corp.riverton.example", "sqlclus01.corp.riverton.example", "sqlprod.corp.riverton.example"],
            await _host.ReadAsync(db => db.FieldIndex.AsNoTracking().Where(t => t.RecordId == cluster.Id && t.TermKind == Vitals.Core.Fields.IndexTermKind.Host).Select(t => t.Value).OrderBy(v => v).ToListAsync()));
        Assert.Equal((cluster.Id, SeededTemplates.DatabaseId, "HarborPayroll"), (payroll.SystemId, payroll.TemplateId, payroll.Document.Values["databaseName"]!.GetValue<string>()));

        var required = await _host.RunAsync<LinkService, IReadOnlyList<RecordLinkView>>(async l => (await l.ListForRecordAsync(payroll.Id)).Value!);
        Assert.Equal([("Required by", "Harbor HR"), ("Required by", "Payroll export feed")], required.Select(l => (l.Label, l.OtherRecordName)));
    }

    private static string RecordValues(RecordEntity record) => RecordDocument.FromJson(record.Document).Values.ToJsonString();
}
```

- [ ] **Step 2: Run them to see them fail**

```bash
dotnet build Vitals.slnx 2>&1 | grep -oE "error CS[0-9]+: [^[]+" | sort -u
```

Expected:

```text
error CS0117: 'SampleData' does not contain a definition for 'PayrollDatabase' 
error CS0117: 'SampleData' does not contain a definition for 'PayrollDatabaseInput' 
error CS0117: 'SampleData' does not contain a definition for 'SqlClus01' 
error CS0117: 'SampleData' does not contain a definition for 'SqlClus01Input' 
```

`SampleData.SqlClus01`, `PayrollDatabase` and their inputs don't exist yet.

- [ ] **Step 3: Implement**

In `src/Vitals.Data/Seeding/SampleData.cs`, replace:

```csharp
/// The sample systems of spec 7, from the content brief: Harbor HR with its three components, six knowledge entries,
/// certificates, secrets and a field added to it only; Permit Portal with a stale review; Keystone Access with a
/// certificate about to expire; and the stub systems the links point at.
/// </summary>
public static class SampleData
```

with:

```csharp
/// The sample systems of spec 7, from the content brief: Harbor HR with its three components, six knowledge entries,
/// certificates, secrets and a field added to it only; Permit Portal with a stale review; Keystone Access with a
/// certificate about to expire; and the stub systems the links point at. Sub-project 2 spec 3a adds SQLCLUS01, a
/// two-node virtual SQL Server cluster on the Database server template, holding the Payroll database that Harbor HR
/// and its Payroll export feed depend on (the approved sample <c>docs/design-samples/sub-project-2c/database-server.html</c>).
/// </summary>
public static class SampleData
```

In `src/Vitals.Data/Seeding/SampleData.cs`, replace:

```csharp
    public const string SamlSignInConnector = "SAML sign-in connector";
    public const string ManagementConsole = "Management console";

    /// <summary>The PNG attached to Harbor HR, embedded in this assembly.</summary>
```

with:

```csharp
    public const string SamlSignInConnector = "SAML sign-in connector";
    public const string ManagementConsole = "Management console";
    public const string SqlClus01 = "SQLCLUS01";
    public const string PayrollDatabase = "Payroll database";

    /// <summary>The PNG attached to Harbor HR, embedded in this assembly.</summary>
```

In `src/Vitals.Data/Seeding/SampleData.cs`, replace:

```csharp
        """);

    /// <summary>The systems the sample links point at (spec 7): Vended, class C, a short description only.</summary>
    public static RecordInput StubInput(string name, string shortDescription) =>
```

with:

```csharp
        """);

    public static RecordInput SqlClus01Input(SampleDates dates) => System(
        SqlClus01,
        "Two-node SQL Server cluster that holds the county’s application databases: payroll, permits and grants.",
        SeededTemplates.DatabaseServerId,
        "Infrastructure",
        "A",
        ("Nadia Kerr", "nadia.kerr@riverton.example"),
        ["Production SQL cluster"],
        $$"""
        {
          "longDescription": "<p>Applications connect to the generic host name <code>sqlclus01.corp.riverton.example</code> or one of its DNS aliases, never to a node, so a failover doesn’t change their connection strings.</p><p>Patching: one node at a time on the second Sunday of the month, after failing the databases over to the other node.</p>",
          "clustered": true,
          "genericHostName": "sqlclus01.corp.riverton.example",
          "dnsAliases": ["sqlprod.corp.riverton.example", "payroll-db.corp.riverton.example"],
          "engine": "SQL Server 2022 Enterprise, CU 14",
          "instances": [
            { "instance": "MSSQLSERVER", "port": "1433" },
            { "instance": "REPORTING", "port": "14333" }
          ],
          "environments": [
            { "host": "sqlclus01-n1.corp.riverton.example", "aliases": ["hrsql-p02.corp.riverton.example"], "platform": "virtual", "environment": "Production", "notes": "Its name before the 2025 move" },
            { "host": "sqlclus01-n2.corp.riverton.example", "platform": "virtual", "environment": "Production" }
          ],
          "supportContacts": [
            { "name": "DBA Team", "role": "Primary support (team)", "phone": "x4700", "email": "dba@riverton.example", "isInternal": true },
            { "name": "Nadia Kerr", "role": "Database administrator", "phone": "x4721", "email": "nadia.kerr@riverton.example", "isInternal": true },
            { "name": "Server Team", "role": "Virtual hosts and storage", "phone": "x4650", "email": "servers@riverton.example", "isInternal": true }
          ],
          "certificates": [
            {
              "subject": "sqlclus01.corp.riverton.example",
              "issuer": "Riverton Internal CA",
              "thumbprint": "4C:91:0E:7A:22:B8:5F:13:D0:6E:A9:41:7C:2B:88:E5:03:9D:61:F4",
              "expiresOn": "{{dates.Iso(2026, 11, 20)}}",
              "installedOn": "Both nodes (SQL Server TLS)",
              "renewalNotes": "Request from the internal CA. Install on both nodes, then restart SQL Server one node at a time."
            }
          ],
          "secrets": [
            { "name": "svc_sqlbackup", "usedBy": "Nightly backup jobs", "location": "kv/infra/sql/backup", "owner": "Nadia Kerr", "expiresOn": "{{dates.Iso(2027, 1, 29)}}" }
          ]
        }
        """);

    public static RecordInput PayrollDatabaseInput(SampleDates dates) => Component(
        PayrollDatabase,
        "Pay runs, pay history and deductions for Harbor HR.",
        SeededTemplates.DatabaseId,
        "Infrastructure",
        $$"""
        {
          "databaseName": "HarborPayroll",
          "instance": "MSSQLSERVER",
          "dataOwner": { "name": "Priya Raman", "role": "Payroll lead", "phone": "x4471", "email": "priya.raman@riverton.example", "isInternal": true },
          "purpose": "Pay runs, pay history and deductions for Harbor HR. The Payroll export feed reads the closed payroll from it every night.",
          "backupSchedule": "Full nightly at 01:00; log every 15 minutes",
          "retention": "Full backups 35 days, log backups 7 days. Year-end copies 7 years.",
          "maintenanceWindow": "Second Sunday of the month, 02:00–04:00 Central, with SQLCLUS01’s patching",
          "restoreProcedure": "<ol><li>Tell Payroll (Priya Raman, x4471), then pause the Payroll export feed in the job console.</li><li>Restore the last full backup from <code>\\\\bkp01\\sql\\HarborPayroll</code> with <code>NORECOVERY</code>.</li><li>Apply the log backups up to the chosen time; the last one <code>WITH RECOVERY</code>.</li><li>Run <code>DBCC CHECKDB (HarborPayroll)</code>, and check last night’s pay run totals with Payroll.</li><li>Resume the export feed.</li></ol>",
          "secrets": [
            { "name": "sql_harbor_app", "usedBy": "Harbor HR’s database login", "location": "kv/apps/harbor/sql", "owner": "Nadia Kerr", "expiresOn": "{{dates.Iso(2027, 3, 31)}}" }
          ]
        }
        """);

    /// <summary>The systems the sample links point at (spec 7): Vended, class C, a short description only.</summary>
    public static RecordInput StubInput(string name, string shortDescription) =>
```

In `src/Vitals.Data/Seeding/SampleData.cs`, replace:

```csharp
    ];

    /// <summary>The six knowledge entries of the brief, newest first, with the record each belongs to.</summary>
    public static IReadOnlyList<(string RecordName, SampleKnowledgeEntry Entry)> KnowledgeEntries(SampleDates dates) =>
    [
        (PayrollExportFeed, new SampleKnowledgeEntry(
            31,
```

with:

```csharp
    ];

    /// <summary>
    /// The six knowledge entries of the brief, newest first, with the record each belongs to; then the three of the 2c
    /// database sample (on SQLCLUS01 and its Payroll database).
    /// </summary>
    public static IReadOnlyList<(string RecordName, SampleKnowledgeEntry Entry)> KnowledgeEntries(SampleDates dates) =>
    [
        (SqlClus01, new SampleKnowledgeEntry(
            45,
            "Applications lose their connection after a failover",
            "<p>Right after the cluster fails over, some applications report “A network-related error occurred” for about a minute.</p>",
            "<p>They connect to a node’s own name instead of the generic host name, so they follow the old node.</p>",
            "<p>Change the connection string to <code>sqlclus01.corp.riverton.example</code> or one of its DNS aliases, then restart the application.</p>",
            ["failover"],
            "Nadia Kerr",
            dates.At(2026, 9, 21, 15))),
        (PayrollDatabase, new SampleKnowledgeEntry(
            41,
            "Year-end pay run fills the log drive",
            "<p>The year-end pay run stops with “The transaction log for database HarborPayroll is full”.</p>",
            "<p>The year-end run writes far more than a normal night, and the log backups can’t keep up.</p>",
            "<p>Take a log backup at once, then grow the log drive by 20 GB before the next year-end run.</p>",
            ["year-end", "disk"],
            "Nadia Kerr",
            dates.At(2026, 9, 17, 15))),
        (SqlClus01, new SampleKnowledgeEntry(
            39,
            "Backups fail on the node that just became active",
            "<p>The first nightly backup after a failover fails with “Cannot open backup device”.</p>",
            "<p>The backup share’s permissions name each node, and only the old one was added.</p>",
            "<p>Give both nodes’ computer accounts write access to <code>\\\\bkp01\\sql</code>, then run the backup job again.</p>",
            ["backup"],
            "Nadia Kerr",
            dates.At(2026, 9, 15, 15))),
        (PayrollExportFeed, new SampleKnowledgeEntry(
            31,
```

In `src/Vitals.Data/Seeding/SampleData.cs`, replace:

```csharp
    ];

    /// <summary>The reviews of the brief: Harbor HR 41 days ago, and Permit Portal 212 days ago (overdue).</summary>
    public static IReadOnlyList<(string RecordName, string ReviewedBy, DateTime ReviewedAt, string Note)> Reviews(SampleDates dates) =>
    [
        (HarborHr, "Dana Whitfield", dates.At(2026, 8, 23, 15), "Annual review with Northwind."),
        (PermitPortal, "Jordan Castillo", dates.At(2026, 3, 5, 15), "Reviewed after the spring release."),
    ];

    /// <summary>From, to, link type and note: Harbor HR depends on Riverton ERP, integrates with Active Directory, and replaced PeopleTrack.</summary>
    public static IReadOnlyList<(string From, string To, string LinkType, string Note)> Links { get; } =
    [
        (HarborHr, RivertonErp, "depends-on", "The nightly roster sync reads employee records from the ERP."),
        (HarborHr, ActiveDirectory, "integrates-with", "Staff sign in through the SAML sign-in connector."),
        (PeopleTrack, HarborHr, "replaced-by", "Retired 2022."),
    ];

```

with:

```csharp
    ];

    /// <summary>The reviews of the brief: Harbor HR 41 days ago, SQLCLUS01 25 days ago, and Permit Portal 212 days ago (overdue).</summary>
    public static IReadOnlyList<(string RecordName, string ReviewedBy, DateTime ReviewedAt, string Note)> Reviews(SampleDates dates) =>
    [
        (HarborHr, "Dana Whitfield", dates.At(2026, 8, 23, 15), "Annual review with Northwind."),
        (SqlClus01, "Nadia Kerr", dates.At(2026, 9, 8, 15), "Checked both nodes, the backups and the certificate."),
        (PermitPortal, "Jordan Castillo", dates.At(2026, 3, 5, 15), "Reviewed after the spring release."),
    ];

    /// <summary>
    /// From, to, link type and note: Harbor HR depends on Riverton ERP, integrates with Active Directory, and replaced
    /// PeopleTrack; Harbor HR and its Payroll export feed depend on the Payroll database; SQLCLUS01 depends on Active Directory.
    /// </summary>
    public static IReadOnlyList<(string From, string To, string LinkType, string Note)> Links { get; } =
    [
        (HarborHr, RivertonErp, "depends-on", "The nightly roster sync reads employee records from the ERP."),
        (HarborHr, ActiveDirectory, "integrates-with", "Staff sign in through the SAML sign-in connector."),
        (PeopleTrack, HarborHr, "replaced-by", "Retired 2022."),
        (HarborHr, PayrollDatabase, "depends-on", "Pay runs, pay history and deductions live here."),
        (PayrollExportFeed, PayrollDatabase, "depends-on", "Reads the closed payroll every night at 01:30."),
        (SqlClus01, ActiveDirectory, "depends-on", "Service accounts and the failover cluster’s sign-in."),
    ];

```

In `src/Vitals.Data/Seeding/SampleDataSeeder.cs`, replace:

```csharp
        var keystone = await SystemAsync(SampleData.KeystoneAccessInput(), ids, cancellationToken);
        await ComponentAsync(keystone, SampleData.ManagementConsoleInput(dates), ids, cancellationToken);
        foreach (var (name, shortDescription) in SampleData.Stubs)
        {
```

with:

```csharp
        var keystone = await SystemAsync(SampleData.KeystoneAccessInput(), ids, cancellationToken);
        await ComponentAsync(keystone, SampleData.ManagementConsoleInput(dates), ids, cancellationToken);
        var cluster = await SystemAsync(SampleData.SqlClus01Input(dates), ids, cancellationToken);
        await ComponentAsync(cluster, SampleData.PayrollDatabaseInput(dates), ids, cancellationToken);
        foreach (var (name, shortDescription) in SampleData.Stubs)
        {
```

- [ ] **Step 4: Run the tests**

```bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\("
dotnet test Vitals.slnx --no-build 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+" | sort
```

Expected:

```text
    0 Warning(s)
    0 Error(s)
Passed!  - Failed:     0, Passed:   440, Skipped:     0, Total:   440
Passed!  - Failed:     0, Passed:   592, Skipped:     0, Total:   592
Passed!  - Failed:     0, Passed:   666, Skipped:     0, Total:   666
```

- [ ] **Step 5: Commit**

```bash
git add client/e2e/accessibility.spec.ts \
  src/Vitals.Data/Seeding/SampleData.cs \
  src/Vitals.Data/Seeding/SampleDataSeeder.cs \
  tests/Vitals.Api.Tests/SeedingStartupTests.cs \
  tests/Vitals.Data.Tests/Seeding/SampleContentTests.cs \
  tests/Vitals.Data.Tests/Seeding/SampleDataSeederTests.cs
git commit -m "feat(data): sample SQLCLUS01, a two-node virtual cluster holding the Payroll database that Harbor HR depends on

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 4: GET records/lookup: the record picker's search

Decision 19. `GET records/lookup?q=&limit=` (spec 2 section 5, item 4), open to Readers: active systems, then
components, whose name or an alias contains `q`, then host names that start with it. Names and aliases are compared
in memory, as `GET systems` does; host names come from `FieldIndex` (Host), matched by their lower-case start in the
database, in a fixed order, active records only, at most 1,000 rows. `HostSources` (Core) says where each host sits:
a server, a server's DNS alias (with that server's host), or another field (with its label); a host several fields
name is described as a server first. The contract nests the host's details, so no enum in the document is nullable.

**Files:**
- Create: `src/Vitals.Api/Contracts/LookupContracts.cs`, `src/Vitals.Core/Records/HostSources.cs`, `src/Vitals.Data/Records/RecordService.Lookup.cs`
- Modify: `src/Vitals.Api/Endpoints/RecordEndpoints.cs`, `client/src/app/api/schema.d.ts`
- Test: `tests/Vitals.Api.Tests/EndpointProtectionTests.cs`, `tests/Vitals.Api.Tests/RecordLookupEndpointsTests.cs`, `tests/Vitals.Core.Tests/Records/HostSourcesTests.cs`, `tests/Vitals.Data.Tests/Records/RecordLookupTests.cs`

- [ ] **Step 1: Write the failing tests**

In `tests/Vitals.Api.Tests/EndpointProtectionTests.cs`, replace:

```csharp
        { "DELETE api/v1/systems/{id:guid}", Policies.CanEdit },
        { "POST api/v1/records/{id:guid}/restore", Policies.CanEdit },
        { "GET api/v1/systems/{systemId:guid}/components", Policies.CanRead },
        { "POST api/v1/systems/{systemId:guid}/components", Policies.CanEdit },
```

with:

```csharp
        { "DELETE api/v1/systems/{id:guid}", Policies.CanEdit },
        { "POST api/v1/records/{id:guid}/restore", Policies.CanEdit },
        { "GET api/v1/records/lookup", Policies.CanRead },
        { "GET api/v1/systems/{systemId:guid}/components", Policies.CanRead },
        { "POST api/v1/systems/{systemId:guid}/components", Policies.CanEdit },
```

Create `tests/Vitals.Api.Tests/RecordLookupEndpointsTests.cs`:

```csharp
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Vitals.Api.Auth;
using Vitals.Api.Tests.Support;

namespace Vitals.Api.Tests;

public class RecordLookupEndpointsTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Fact]
    public async Task Readers_find_systems_components_and_host_names()
    {
        var templates = await factory.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(factory, Roles.Editor);
        var tag = Guid.NewGuid().ToString("N")[..8];
        var system = RecordApi.NewSystem(templates.System, $"Lookup {tag}");
        system["values"] = new JsonObject { ["environments"] = new JsonArray(new JsonObject { ["host"] = $"lk{tag}-p01.corp.riverton.example", ["aliases"] = new JsonArray($"lk{tag}-old.corp.riverton.example") }) };
        var created = await (await editor.Client.PostAsJsonAsync("/api/v1/systems", system)).JsonAsync();
        var component = await (await editor.Client.PostAsJsonAsync($"/api/v1/systems/{created.Id()}/components", new { templateId = templates.Component, name = $"Feed {tag}" })).JsonAsync();
        var reader = await ApiSession.WithRoleAsync(factory, Roles.Reader);

        var byName = await (await reader.Client.GetAsync($"/api/v1/records/lookup?q={tag}")).JsonArrayAsync();
        var byHost = await (await reader.Client.GetAsync($"/api/v1/records/lookup?q=LK{tag}")).JsonArrayAsync();

        Assert.Equal(
            [(created.Id(), "system", "name"), (component.Id(), "component", "name")],
            byName.Select(i => (i!["recordId"]!.GetValue<Guid>(), i["kind"]!.GetValue<string>(), i["match"]!.GetValue<string>())));
        Assert.Equal($"Lookup {tag}", byName[1]!["systemName"]!.GetValue<string>());
        Assert.Equal(
            [($"lk{tag}-old.corp.riverton.example", "serverAlias", $"lk{tag}-p01.corp.riverton.example"), ($"lk{tag}-p01.corp.riverton.example", "server", null)],
            byHost.Select(i => (i!["host"]!["name"]!.GetValue<string>(), i["host"]!["source"]!.GetValue<string>(), i["host"]!["serverHost"]?.GetValue<string>())));
        Assert.All(byHost, i => Assert.Equal(("host", "environments", "Servers"), (i!["match"]!.GetValue<string>(), i["host"]!["fieldKey"]!.GetValue<string>(), i["host"]!["fieldLabel"]!.GetValue<string>())));
    }

    [Fact]
    public async Task The_text_and_the_limit_are_checked()
    {
        var reader = await ApiSession.WithRoleAsync(factory, Roles.Reader);

        var tooLong = await (await reader.Client.GetAsync($"/api/v1/records/lookup?q={new string('a', 101)}")).ErrorsAsync();
        var tooMany = await (await reader.Client.GetAsync("/api/v1/records/lookup?q=harbor&limit=51")).ErrorsAsync();

        Assert.Equal(["Use at most 100 characters."], tooLong["q"]);
        Assert.Equal(["Use a limit from 1 to 50."], tooMany["limit"]);
        Assert.Empty(await (await reader.Client.GetAsync("/api/v1/records/lookup?q=h")).JsonArrayAsync());
    }

    [Fact]
    public async Task Signed_out_visitors_get_nothing()
    {
        var anonymous = await ApiSession.StartAsync(factory);

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.Client.GetAsync("/api/v1/records/lookup?q=harbor")).StatusCode);
    }
}
```

Create `tests/Vitals.Core.Tests/Records/HostSourcesTests.cs`:

```csharp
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
```

Create `tests/Vitals.Data.Tests/Records/RecordLookupTests.cs`:

```csharp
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
```

- [ ] **Step 2: Run them to see them fail**

```bash
dotnet build Vitals.slnx 2>&1 | grep -oE "error CS[0-9]+: [^[]+" | sort -u
```

Expected:

```text
error CS0117: 'RecordService' does not contain a definition for 'DefaultLookupLimit' 
error CS0246: The type or namespace name 'HostSource' could not be found (are you missing a using directive or an assembly reference?) 
error CS0246: The type or namespace name 'RecordLookupItem' could not be found (are you missing a using directive or an assembly reference?) 
```

`HostSource`, `RecordLookupItem` and `RecordService.DefaultLookupLimit` don't exist yet.

- [ ] **Step 3: Implement**

Create `src/Vitals.Api/Contracts/LookupContracts.cs`:

```csharp
using Vitals.Core.Records;
using Vitals.Data.Records;

namespace Vitals.Api.Contracts;

/// <summary>A host name the record picker matched, and where it sits in its record.</summary>
/// <param name="Name">The host name, in lower case.</param>
/// <param name="FieldKey">The field it is in.</param>
/// <param name="FieldLabel">That field's label.</param>
/// <param name="Source"><c>server</c> (a server's host), <c>serverAlias</c> (one of a server's DNS aliases, see <paramref name="ServerHost"/>) or <c>field</c> (any other field, such as a generic host name or a list of DNS aliases).</param>
/// <param name="ServerHost">For a server's DNS alias: that server's host.</param>
public sealed record RecordLookupHostResponse(string Name, string FieldKey, string FieldLabel, HostSourceKind Source, string? ServerHost);

/// <summary>
/// One result of <c>GET records/lookup</c>, the record picker (sub-project 2 spec 5, item 4): an active system or
/// component, with what the picker shows of it and what matched.
/// </summary>
/// <param name="SystemName">For a component, its system's name ("Payroll database · SQLCLUS01").</param>
/// <param name="ClassCode">A system's class, or a component's system's.</param>
/// <param name="Match"><c>name</c>, <c>alias</c> (see <paramref name="Alias"/>) or <c>host</c> (see <paramref name="Host"/>).</param>
/// <param name="Host">For a host match: the host name and where it sits.</param>
public sealed record RecordLookupItemResponse(
    Guid RecordId,
    RecordKind Kind,
    string Name,
    Guid? SystemId,
    string? SystemName,
    string? ShortDescription,
    string? ClassCode,
    string? TypeCode,
    Guid TemplateId,
    string TemplateName,
    LookupMatch Match,
    string? Alias,
    RecordLookupHostResponse? Host)
{
    public static RecordLookupItemResponse From(RecordLookupItem i) =>
        new(
            i.RecordId,
            i.Kind,
            i.Name,
            i.SystemId,
            i.SystemName,
            i.ShortDescription,
            i.ClassCode,
            i.TypeCode,
            i.TemplateId,
            i.TemplateName,
            i.Match,
            i.Alias,
            i.Host is { } host ? new RecordLookupHostResponse(host.Name, host.Source.FieldKey, host.Source.FieldLabel, host.Source.Kind, host.Source.ServerHost) : null);
}
```

In `src/Vitals.Api/Endpoints/RecordEndpoints.cs`, replace:

```csharp
namespace Vitals.Api.Endpoints;

/// <summary>Actions on a system or a component alike (spec 5, records/{id}): restore and the template upgrade.</summary>
public static class RecordEndpoints
{
    public static RouteGroupBuilder MapRecordEndpoints(this RouteGroupBuilder api)
    {
        var records = api.MapGroup("/records").WithTags("Records");

        records.MapPost("/{id:guid}/restore", async (Guid id, RecordService service, CancellationToken cancellationToken) =>
```

with:

```csharp
namespace Vitals.Api.Endpoints;

/// <summary>Systems and components alike (spec 5, records/…): the record picker's lookup, restore and the template upgrade.</summary>
public static class RecordEndpoints
{
    public static RouteGroupBuilder MapRecordEndpoints(this RouteGroupBuilder api)
    {
        var records = api.MapGroup("/records").WithTags("Records");

        records.MapGet("/lookup", async (RecordService service, CancellationToken cancellationToken, string? q = null, int limit = RecordService.DefaultLookupLimit) =>
                ApiResults.Ok(await service.LookupAsync(new RecordLookupQuery(q, limit), cancellationToken), list => list.Select(RecordLookupItemResponse.From).ToList()))
            .Produces<List<RecordLookupItemResponse>>()
            .ProducesValidationProblem()
            .WithName("LookupRecords")
            .WithSummary("The record picker: active systems, then components, whose name or an alias contains q (ignoring case; names that start with it first), then host names that start with q, each saying where it sits. q is trimmed, at most 100 characters; under 2 characters finds nothing. limit (1 to 50, default 20) applies to each of the three.");

        records.MapPost("/{id:guid}/restore", async (Guid id, RecordService service, CancellationToken cancellationToken) =>
```

Create `src/Vitals.Core/Records/HostSources.cs`:

```csharp
using System.Text.Json.Nodes;
using Vitals.Core.Fields;

namespace Vitals.Core.Records;

/// <summary>Where a host name a record lists sits: a server's host, one of a server's DNS aliases, or any other field.</summary>
public enum HostSourceKind
{
    Server,
    ServerAlias,
    Field,
}

/// <summary>
/// A host name's place in a record: the field it is in (key and label), what it is there, and for a server's DNS alias
/// the host of that server.
/// </summary>
public sealed record HostSource(string FieldKey, string FieldLabel, HostSourceKind Kind, string? ServerHost);

/// <summary>
/// Says where a host name found in a record's <c>FieldIndex</c> (Host) terms comes from, so the record picker can
/// describe it: "Server in Harbor HR", "DNS alias of sqlclus01-n1, a server in SQLCLUS01", "Generic host name of
/// SQLCLUS01". Host names compare ignoring case, as the index stores them in lower case.
/// </summary>
public static class HostSources
{
    public static HostSource Find(EffectiveLayout layout, RecordDocument document, string fieldKey, string host)
    {
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(document);
        if (layout.Find(fieldKey)?.Definition is not { } definition)
        {
            return new HostSource(fieldKey, fieldKey, HostSourceKind.Field, null);
        }

        foreach (var server in Servers(definition, document.Values[fieldKey]))
        {
            var serverHost = Text(server["host"]);
            if (Same(serverHost, host))
            {
                return new HostSource(fieldKey, definition.Label, HostSourceKind.Server, null);
            }

            if (server["aliases"] is JsonArray aliases && aliases.Any(alias => Same(Text(alias), host)))
            {
                return new HostSource(fieldKey, definition.Label, HostSourceKind.ServerAlias, serverHost);
            }
        }

        return new HostSource(fieldKey, definition.Label, HostSourceKind.Field, null);
    }

    /// <summary>The servers of a server field, or of a list of servers; none for any other field.</summary>
    private static IEnumerable<JsonObject> Servers(FieldDefinition definition, JsonNode? value) => definition.Type switch
    {
        "server" when value is JsonObject server => [server],
        "list" when definition.Settings?["itemType"] is JsonValue itemType && itemType.TryGetValue<string>(out var type) && type == "server" && value is JsonArray items
            => items.OfType<JsonObject>(),
        _ => [],
    };

    private static string? Text(JsonNode? node) => node is JsonValue value && value.TryGetValue<string>(out var text) ? text.Trim() : null;

    private static bool Same(string? a, string b) => a is not null && string.Equals(a, b.Trim(), StringComparison.OrdinalIgnoreCase);
}
```

Create `src/Vitals.Data/Records/RecordService.Lookup.cs`:

```csharp
using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Core.Records;
using Vitals.Data.Entities;

namespace Vitals.Data.Records;

/// <summary><c>GET records/lookup</c> (sub-project 2 spec 5, item 4): the text typed into the record picker, and how many of each kind of match to return.</summary>
public sealed record RecordLookupQuery(string? Q, int Limit = RecordService.DefaultLookupLimit);

/// <summary>What a lookup result matched: the record's name, one of its aliases, or a host name it lists.</summary>
public enum LookupMatch
{
    Name,
    Alias,
    Host,
}

/// <summary>A host name that matched: the name (lower case), and where it sits in its record.</summary>
public sealed record RecordLookupHost(string Name, HostSource Source);

/// <summary>
/// One result of the record picker: an active system or component, with what the picker shows of it, and what
/// matched. <see cref="ClassCode"/> is a system's class, or a component's system's. A host match carries the host name
/// and where it sits (<see cref="Host"/>).
/// </summary>
public sealed record RecordLookupItem(
    Guid RecordId,
    RecordKind Kind,
    string Name,
    Guid? SystemId,
    string? SystemName,
    string? ShortDescription,
    string? ClassCode,
    string? TypeCode,
    Guid TemplateId,
    string TemplateName,
    LookupMatch Match,
    string? Alias,
    RecordLookupHost? Host);

public sealed partial class RecordService
{
    public const int DefaultLookupLimit = 20;

    public const int MaxLookupLimit = 50;

    /// <summary>Shorter text finds nothing: one letter would list most of the catalogue and its host names.</summary>
    public const int MinLookupLength = 2;

    /// <summary>
    /// The record picker's lookup. Active systems and components whose name or an alias contains the text (ignoring
    /// case; names that start with it first), and host names (servers' hosts and DNS aliases, host-name fields) that
    /// start with it, from <c>FieldIndex</c>. Each kind of match is limited to <see cref="RecordLookupQuery.Limit"/>.
    /// Names and aliases are read and compared in memory, as <see cref="ListSystemsAsync"/> does; host names are
    /// compared in the database by their lower-case start (a LIKE prefix, whose wildcards EF escapes).
    /// </summary>
    public async Task<OperationResult<IReadOnlyList<RecordLookupItem>>> LookupAsync(RecordLookupQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        var errors = new List<FieldError>();
        var q = query.Q?.Trim() ?? string.Empty;
        if (q.Length > MaxQueryLength)
        {
            errors.Add(new FieldError("q", $"Use at most {MaxQueryLength} characters."));
        }

        if (query.Limit is < 1 or > MaxLookupLimit)
        {
            errors.Add(new FieldError("limit", $"Use a limit from 1 to {MaxLookupLimit}."));
        }

        if (errors.Count > 0)
        {
            return OperationResult<IReadOnlyList<RecordLookupItem>>.Invalid(errors);
        }

        if (q.Length < MinLookupLength)
        {
            return OperationResult<IReadOnlyList<RecordLookupItem>>.Ok([]);
        }

        var systems = await db.Records.OfType<SystemRecord>()
            .AsNoTracking()
            .Where(s => !s.IsArchived)
            .Select(s => new LookupRow(s.Id, RecordKind.System, s.Name, s.ShortDescription, s.Aliases, s.TypeCode, s.TemplateId, null, s.ClassCode))
            .ToListAsync(cancellationToken);
        var components = await db.Records.OfType<ComponentRecord>()
            .AsNoTracking()
            .Where(c => !c.IsArchived)
            .Select(c => new LookupRow(c.Id, RecordKind.Component, c.Name, c.ShortDescription, c.Aliases, c.TypeCode, c.TemplateId, c.SystemId, null))
            .ToListAsync(cancellationToken);
        var templateNames = await db.Templates.AsNoTracking().ToDictionaryAsync(t => t.Id, t => t.Name, cancellationToken);
        var bySystem = systems.ToDictionary(s => s.Id);
        var rows = systems.Concat(components).ToDictionary(r => r.Id);

        RecordLookupItem Item(LookupRow row, LookupMatch match, string? alias = null, RecordLookupHost? host = null)
        {
            var system = row.SystemId is { } systemId ? bySystem.GetValueOrDefault(systemId) : null;
            return new RecordLookupItem(
                row.Id,
                row.Kind,
                row.Name,
                row.SystemId,
                system?.Name,
                row.ShortDescription,
                row.ClassCode ?? system?.ClassCode,
                row.TypeCode,
                row.TemplateId,
                templateNames.GetValueOrDefault(row.TemplateId, string.Empty),
                match,
                alias,
                host);
        }

        IEnumerable<RecordLookupItem> ByName(IEnumerable<LookupRow> candidates) =>
            candidates
                .Select(row => (Row: row, Named: row.Name.Contains(q, StringComparison.OrdinalIgnoreCase), Alias: row.Aliases.FirstOrDefault(a => a.Contains(q, StringComparison.OrdinalIgnoreCase))))
                .Where(m => m.Named || m.Alias is not null)
                .OrderBy(m => m.Named && m.Row.Name.StartsWith(q, StringComparison.OrdinalIgnoreCase) ? 0 : m.Named ? 1 : 2)
                .ThenBy(m => m.Row.Name, StringComparer.OrdinalIgnoreCase)
                .Take(query.Limit)
                .Select(m => m.Named ? Item(m.Row, LookupMatch.Name) : Item(m.Row, LookupMatch.Alias, alias: m.Alias));

        // Active records' host names, in a fixed order, so the cap keeps the same first names every time.
        var prefix = q.ToLowerInvariant();
        var terms = await db.FieldIndex
            .AsNoTracking()
            .Where(t => t.TermKind == IndexTermKind.Host && t.Value.StartsWith(prefix) && db.Records.Any(r => r.Id == t.RecordId && !r.IsArchived))
            .OrderBy(t => t.Value)
            .ThenBy(t => t.RecordId)
            .Select(t => new { t.RecordId, t.FieldKey, t.Value })
            .Take(MaxHostTerms)
            .ToListAsync(cancellationToken);
        var matched = terms
            .Where(t => rows.ContainsKey(t.RecordId))
            .GroupBy(t => (t.RecordId, t.Value))
            .OrderBy(g => g.Key.Value, StringComparer.Ordinal)
            .ThenBy(g => rows[g.Key.RecordId].Name, StringComparer.OrdinalIgnoreCase)
            .Take(query.Limit)
            .ToList();
        var places = await PlacesAsync(matched.Select(g => g.Key.RecordId).Distinct().ToList(), cancellationToken);

        // A host name a record lists in several fields (a server's host and a certificate's "installed on", say) is
        // described by where it means most: a server, then a server's DNS alias, then any other field.
        var hosts = matched.Select(g =>
        {
            var place = places[g.Key.RecordId];
            var source = g
                .Select(t => HostSources.Find(place.Layout, place.Document, t.FieldKey, t.Value))
                .OrderBy(s => s.Kind)
                .ThenBy(s => s.FieldKey, StringComparer.Ordinal)
                .First();
            return Item(rows[g.Key.RecordId], LookupMatch.Host, host: new RecordLookupHost(g.Key.Value, source));
        });

        return OperationResult<IReadOnlyList<RecordLookupItem>>.Ok([.. ByName(systems), .. ByName(components), .. hosts]);
    }

    /// <summary>The most host-name rows one lookup reads (before it keeps one per record and host, and the limit).</summary>
    private const int MaxHostTerms = 1000;

    /// <summary>
    /// The documents and layouts of the records whose host names matched, to say where each host sits. Each template
    /// version they follow is read once.
    /// </summary>
    private async Task<Dictionary<Guid, (RecordDocument Document, EffectiveLayout Layout)>> PlacesAsync(IReadOnlyList<Guid> ids, CancellationToken cancellationToken)
    {
        var records = await db.Records.AsNoTracking().Where(r => ids.Contains(r.Id)).Select(r => new { r.Id, r.Document, r.TemplateId, r.TemplateVersion }).ToListAsync(cancellationToken);
        var definitions = new Dictionary<(Guid, int), Vitals.Core.Templates.TemplateDefinition>();
        var places = new Dictionary<Guid, (RecordDocument, EffectiveLayout)>();
        foreach (var record in records)
        {
            if (!definitions.TryGetValue((record.TemplateId, record.TemplateVersion), out var definition))
            {
                definition = await DefinitionAsync(record.TemplateId, record.TemplateVersion, cancellationToken);
                definitions[(record.TemplateId, record.TemplateVersion)] = definition;
            }

            var document = RecordDocument.FromJson(record.Document);
            places[record.Id] = (document, EffectiveLayout.Build(definition, document));
        }

        return places;
    }

    private sealed record LookupRow(
        Guid Id,
        RecordKind Kind,
        string Name,
        string? ShortDescription,
        IReadOnlyList<string> Aliases,
        string? TypeCode,
        Guid TemplateId,
        Guid? SystemId,
        string? ClassCode);
}
```

- [ ] **Step 4: Run the tests**

```bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\("
dotnet test Vitals.slnx --no-build 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+" | sort
```

Expected:

```text
    0 Warning(s)
    0 Error(s)
Passed!  - Failed:     0, Passed:   444, Skipped:     0, Total:   444
Passed!  - Failed:     0, Passed:   602, Skipped:     0, Total:   602
Passed!  - Failed:     0, Passed:   670, Skipped:     0, Total:   670
```

Core +4, Data +10, Api +4 (the endpoint's three and its row in the policy table).

- [ ] **Step 5: Regenerate the client's API types**

The build wrote the new endpoint into `artifacts/openapi/Vitals.Api.json`.

```bash
(cd client && npm run generate:api > /dev/null && npm run check:api 2>&1 | tail -1)
```

Expected:

```text
src/app/api/schema.d.ts matches the API.
```

- [ ] **Step 6: Commit**

```bash
git add client/src/app/api/schema.d.ts \
  src/Vitals.Api/Contracts/LookupContracts.cs \
  src/Vitals.Api/Endpoints/RecordEndpoints.cs \
  src/Vitals.Core/Records/HostSources.cs \
  src/Vitals.Data/Records/RecordService.Lookup.cs \
  tests/Vitals.Api.Tests/EndpointProtectionTests.cs \
  tests/Vitals.Api.Tests/RecordLookupEndpointsTests.cs \
  tests/Vitals.Core.Tests/Records/HostSourcesTests.cs \
  tests/Vitals.Data.Tests/Records/RecordLookupTests.cs
git commit -m "feat(api): GET records/lookup finds systems and components by name or alias, and host names from their start

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 5: GET attachments/limits: what an upload may be

Decision 20. `GET attachments/limits` gives any reader the size limit (in bytes and as people read it) and the allowed
extensions, so the browser can refuse a file before sending it (spec 2 section 9). The API still checks every upload.

**Files:**
- Modify: `src/Vitals.Api/Contracts/AttachmentContracts.cs`, `src/Vitals.Api/Endpoints/AttachmentEndpoints.cs`, `client/src/app/api/schema.d.ts`
- Test: `tests/Vitals.Api.Tests/AttachmentEndpointsTests.cs`, `tests/Vitals.Api.Tests/EndpointProtectionTests.cs`

- [ ] **Step 1: Write the failing tests**

In `tests/Vitals.Api.Tests/AttachmentEndpointsTests.cs`, replace:

```csharp
using Vitals.Api.Auth;
using Vitals.Api.Tests.Support;

namespace Vitals.Api.Tests;
```

with:

```csharp
using Vitals.Api.Auth;
using Vitals.Api.Tests.Support;
using Vitals.Data.Attachments;

namespace Vitals.Api.Tests;
```

In `tests/Vitals.Api.Tests/AttachmentEndpointsTests.cs`, replace:

```csharp
        Assert.Equal("The file is larger than the limit of 1 MB.", await refused.ProblemTitleAsync(HttpStatusCode.RequestEntityTooLarge));
        Assert.Equal(["The file is larger than the limit of 1 MB."], errors["file"]);
    }

```

with:

```csharp
        Assert.Equal("The file is larger than the limit of 1 MB.", await refused.ProblemTitleAsync(HttpStatusCode.RequestEntityTooLarge));
        Assert.Equal(["The file is larger than the limit of 1 MB."], errors["file"]);
    }

    [Fact]
    public async Task Readers_learn_the_size_limit_and_the_allowed_types_before_they_upload()
    {
        var limited = factory.With(("Storage:MaxAttachmentBytes", "1048576"), ("Storage:AllowedExtensions:0", ".PNG"), ("Storage:AllowedExtensions:1", "pdf"));
        var reader = await ApiSession.WithRoleAsync(limited, Roles.Reader);

        var limits = await (await reader.Client.GetAsync("/api/v1/attachments/limits")).JsonAsync();
        var defaults = await (await (await ApiSession.WithRoleAsync(factory, Roles.Reader)).Client.GetAsync("/api/v1/attachments/limits")).JsonAsync();

        Assert.Equal((1048576L, "1 MB"), (limits["maxBytes"]!.GetValue<long>(), limits["maxSizeText"]!.GetValue<string>()));
        Assert.Equal(["png", "pdf"], limits["extensions"]!.AsArray().Select(e => e!.GetValue<string>()));
        Assert.Equal((26214400L, "25 MB"), (defaults["maxBytes"]!.GetValue<long>(), defaults["maxSizeText"]!.GetValue<string>()));
        Assert.Equal(StorageOptions.DefaultExtensions, defaults["extensions"]!.AsArray().Select(e => e!.GetValue<string>()));
    }

    [Fact]
    public async Task Signed_out_visitors_cannot_read_the_upload_limits()
    {
        var anonymous = await ApiSession.StartAsync(factory);

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.Client.GetAsync("/api/v1/attachments/limits")).StatusCode);
    }

```

In `tests/Vitals.Api.Tests/EndpointProtectionTests.cs`, replace:

```csharp
        { "POST api/v1/records/{recordId:guid}/attachments", Policies.CanEdit },
        { "GET api/v1/attachments/{id:guid}", Policies.CanRead },
        { "DELETE api/v1/attachments/{id:guid}", Policies.CanEdit },
    };
```

with:

```csharp
        { "POST api/v1/records/{recordId:guid}/attachments", Policies.CanEdit },
        { "GET api/v1/attachments/{id:guid}", Policies.CanRead },
        { "GET api/v1/attachments/limits", Policies.CanRead },
        { "DELETE api/v1/attachments/{id:guid}", Policies.CanEdit },
    };
```

- [ ] **Step 2: Run them to see them fail**

```bash
dotnet build Vitals.slnx 2>&1 | grep -E "Error\("
dotnet test tests/Vitals.Api.Tests --no-build --filter "FullyQualifiedName~AttachmentEndpointsTests|FullyQualifiedName~EndpointProtectionTests" 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+"
```

Expected:

```text
    0 Error(s)
Failed!  - Failed:     3, Passed:    76, Skipped:     0, Total:    79
```

The tests build; the three about the new endpoint fail (an unknown route under `/attachments` is a 404).

- [ ] **Step 3: Implement**

In `src/Vitals.Api/Contracts/AttachmentContracts.cs`, replace:

```csharp
        new(a.Id, a.RecordId, a.FileName, a.ContentType, a.SizeBytes, a.Sha256, a.Inline, a.UploadedAt, a.UploadedBy);
}
```

with:

```csharp
        new(a.Id, a.RecordId, a.FileName, a.ContentType, a.SizeBytes, a.Sha256, a.Inline, a.UploadedAt, a.UploadedBy);
}

/// <summary>
/// What an upload may be (Storage settings), so a browser can refuse a file before sending it. The API still checks
/// every upload, its content included.
/// </summary>
/// <param name="MaxBytes">The largest file accepted, in bytes.</param>
/// <param name="MaxSizeText">The same, as people read it: "25 MB".</param>
/// <param name="Extensions">The allowed file extensions, lower case, without a dot.</param>
public sealed record UploadLimitsResponse(long MaxBytes, string MaxSizeText, IReadOnlyList<string> Extensions)
{
    public static UploadLimitsResponse From(StorageOptions storage) => new(storage.MaxAttachmentBytes, storage.MaxSizeText, storage.Extensions);
}
```

In `src/Vitals.Api/Endpoints/AttachmentEndpoints.cs`, replace:

```csharp
        var attachments = api.MapGroup("/attachments").WithTags("Attachments");

        attachments.MapGet("/{id:guid}", async (Guid id, AttachmentService service, HttpResponse response, CancellationToken cancellationToken) =>
            {
```

with:

```csharp
        var attachments = api.MapGroup("/attachments").WithTags("Attachments");

        attachments.MapGet("/limits", (IOptions<StorageOptions> options) => TypedResults.Ok(UploadLimitsResponse.From(options.Value)))
            .Produces<UploadLimitsResponse>()
            .WithName("GetUploadLimits")
            .WithSummary("The size limit and the allowed file types of an upload (Storage:MaxAttachmentBytes and Storage:AllowedExtensions), for refusing a file before it is sent.");

        attachments.MapGet("/{id:guid}", async (Guid id, AttachmentService service, HttpResponse response, CancellationToken cancellationToken) =>
            {
```

- [ ] **Step 4: Run the tests**

```bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\("
dotnet test Vitals.slnx --no-build 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+" | sort
```

Expected:

```text
    0 Warning(s)
    0 Error(s)
Passed!  - Failed:     0, Passed:   444, Skipped:     0, Total:   444
Passed!  - Failed:     0, Passed:   602, Skipped:     0, Total:   602
Passed!  - Failed:     0, Passed:   673, Skipped:     0, Total:   673
```

- [ ] **Step 5: Regenerate the client's API types**

```bash
(cd client && npm run generate:api > /dev/null && npm run check:api 2>&1 | tail -1)
```

Expected:

```text
src/app/api/schema.d.ts matches the API.
```

- [ ] **Step 6: Commit**

```bash
git add client/src/app/api/schema.d.ts \
  src/Vitals.Api/Contracts/AttachmentContracts.cs \
  src/Vitals.Api/Endpoints/AttachmentEndpoints.cs \
  tests/Vitals.Api.Tests/AttachmentEndpointsTests.cs \
  tests/Vitals.Api.Tests/EndpointProtectionTests.cs
git commit -m "feat(api): GET attachments/limits tells the browser the size limit and the allowed file types

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 6: Links: the other record's system, class and template, and a system's components' links

Decision 21. A link now says which record's side it is (`recordId`) and names the other record's system (for a
component), class (a component's system's) and template, so a link can read "DB Payroll database · SQLCLUS01".
`GET records/{id}/links?includeComponents=true` adds the links of the components the record's page shows (active ones,
or those archived with it), so a database server's page gathers its databases' "Required by" in one request. The
client's link fixtures gain a `link()` builder for the new members.

**Files:**
- Modify: `src/Vitals.Api/Contracts/ReviewAndLinkContracts.cs`, `src/Vitals.Api/Endpoints/LinkEndpoints.cs`, `src/Vitals.Data/Links/LinkService.cs`, `client/src/app/api/schema.d.ts`
- Test: `client/src/app/records/testing.ts`, `tests/Vitals.Api.Tests/LinkEndpointsTests.cs`, `tests/Vitals.Data.Tests/Links/LinkServiceTests.cs`

- [ ] **Step 1: Write the failing tests**

In `client/src/app/records/testing.ts`, replace:

```ts
];

export const HARBOR_LINKS: RecordLink[] = [
  { id: 'l1', direction: 'outgoing', otherRecordId: 'erp', otherRecordName: 'Riverton ERP', otherRecordKind: 'system', otherRecordIsArchived: false, linkTypeCode: 'depends-on', label: 'Depends on', note: 'The roster sync reads the ERP.' },
  { id: 'l2', direction: 'incoming', otherRecordId: 'pt', otherRecordName: 'PeopleTrack', otherRecordKind: 'system', otherRecordIsArchived: true, linkTypeCode: 'replaced-by', label: 'Replaces', note: null },
];

```

with:

```ts
];

/** A link as Harbor HR sees it (the other record is a system unless the overrides say otherwise). */
export function link(overrides: Partial<RecordLink> & Pick<RecordLink, 'id' | 'otherRecordId' | 'otherRecordName'>): RecordLink {
  return {
    recordId: HARBOR_ID,
    direction: 'outgoing',
    otherRecordKind: 'system',
    otherRecordIsArchived: false,
    otherRecordSystemId: null,
    otherRecordSystemName: null,
    otherRecordClassCode: 'C',
    otherRecordTemplateId: 't-vended',
    linkTypeCode: 'depends-on',
    label: 'Depends on',
    note: null,
    ...overrides,
  };
}

export const HARBOR_LINKS: RecordLink[] = [
  link({ id: 'l1', otherRecordId: 'erp', otherRecordName: 'Riverton ERP', note: 'The roster sync reads the ERP.' }),
  link({ id: 'l2', direction: 'incoming', otherRecordId: 'pt', otherRecordName: 'PeopleTrack', otherRecordIsArchived: true, linkTypeCode: 'replaced-by', label: 'Replaces' }),
];

```

In `tests/Vitals.Api.Tests/LinkEndpointsTests.cs`, replace:

```csharp
        Assert.Equal("Required by", incoming["label"]!.GetValue<string>());
        Assert.Equal(from.Id(), incoming["otherRecordId"]!.GetValue<Guid>());
    }

```

with:

```csharp
        Assert.Equal("Required by", incoming["label"]!.GetValue<string>());
        Assert.Equal(from.Id(), incoming["otherRecordId"]!.GetValue<Guid>());
    }

    [Fact]
    public async Task A_system_lists_its_components_links_with_include_components()
    {
        var templates = await factory.ReferenceDataAsync();
        var (editor, cluster, harbor) = await TwoSystemsAsync();
        var payroll = await (await editor.Client.PostAsJsonAsync($"/api/v1/systems/{cluster.Id()}/components", new { templateId = templates.Component, name = "Payroll database" })).JsonAsync();
        await editor.Client.PostAsJsonAsync($"/api/v1/records/{harbor.Id()}/links", new { toRecordId = payroll.Id(), linkTypeCode = "depends-on" });

        var own = await (await editor.Client.GetAsync($"/api/v1/records/{cluster.Id()}/links")).JsonArrayAsync();
        var all = await (await editor.Client.GetAsync($"/api/v1/records/{cluster.Id()}/links?includeComponents=true")).JsonArrayAsync();
        var fromHarbor = Assert.Single(await (await editor.Client.GetAsync($"/api/v1/records/{harbor.Id()}/links")).JsonArrayAsync())!;

        Assert.Empty(own);
        var link = Assert.Single(all)!;
        Assert.Equal((payroll.Id(), "Required by", harbor.Id(), "A"), (link["recordId"]!.GetValue<Guid>(), link["label"]!.GetValue<string>(), link["otherRecordId"]!.GetValue<Guid>(), link["otherRecordClassCode"]!.GetValue<string>()));
        Assert.Equal(
            (cluster.Id(), cluster["name"]!.GetValue<string>(), templates.Component),
            (fromHarbor["otherRecordSystemId"]!.GetValue<Guid>(), fromHarbor["otherRecordSystemName"]!.GetValue<string>(), fromHarbor["otherRecordTemplateId"]!.GetValue<Guid>()));
    }

```

In `tests/Vitals.Data.Tests/Links/LinkServiceTests.cs`, replace:

```csharp
    }

    private async Task<IReadOnlyList<RecordLinkView>> ListAsync(Guid recordId)
    {
        await using var db = Database.CreateContext();
        var result = await new LinkService(db).ListForRecordAsync(recordId);
        Assert.True(result.IsOk, Describe(result));
        return result.Value!;
```

with:

```csharp
    }

    private async Task<IReadOnlyList<RecordLinkView>> ListAsync(Guid recordId, bool includeComponents = false)
    {
        await using var db = Database.CreateContext();
        var result = await new LinkService(db).ListForRecordAsync(recordId, includeComponents);
        Assert.True(result.IsOk, Describe(result));
        return result.Value!;
```

In `tests/Vitals.Data.Tests/Links/LinkServiceTests.cs`, replace:

```csharp
            return (link.Direction, link.OtherRecordName, link.Label);
        }
    }

```

with:

```csharp
            return (link.Direction, link.OtherRecordName, link.Label);
        }
    }

    [Fact]
    public async Task A_link_says_which_record_it_is_on_and_where_the_other_record_sits()
    {
        var harbor = await CreateSystemAsync();
        var cluster = await CreateSystemAsync(SystemInput("SQLCLUS01", classCode: "B"));
        var payroll = await CreateComponentAsync(cluster.Id, ComponentInput("Payroll database"));
        await LinkAsync(harbor.Id, payroll.Id);

        var outgoing = Assert.Single(await ListAsync(harbor.Id));
        var incoming = Assert.Single(await ListAsync(payroll.Id));

        Assert.Equal(
            (harbor.Id, payroll.Id, (Guid?)cluster.Id, "SQLCLUS01", "B", ComponentTemplateId),
            (outgoing.RecordId, outgoing.OtherRecordId, outgoing.OtherRecordSystemId, outgoing.OtherRecordSystemName, outgoing.OtherRecordClassCode, outgoing.OtherRecordTemplateId));
        Assert.Equal(
            (payroll.Id, harbor.Id, (Guid?)null, (string?)null, "A", SystemTemplateId),
            (incoming.RecordId, incoming.OtherRecordId, incoming.OtherRecordSystemId, incoming.OtherRecordSystemName, incoming.OtherRecordClassCode, incoming.OtherRecordTemplateId));
    }

    [Fact]
    public async Task A_system_lists_its_components_links_too_when_asked()
    {
        var cluster = await CreateSystemAsync(SystemInput("SQLCLUS01"));
        var payroll = await CreateComponentAsync(cluster.Id, ComponentInput("Payroll database"));
        var permits = await CreateComponentAsync(cluster.Id, ComponentInput("Permits database"));
        var archived = await CreateComponentAsync(cluster.Id, ComponentInput("Old database"));
        var harbor = await CreateSystemAsync();
        var portal = await CreateSystemAsync(SystemInput("Permit Portal"));
        var directory = await CreateSystemAsync(SystemInput("Active Directory"));
        await LinkAsync(cluster.Id, directory.Id);
        await LinkAsync(harbor.Id, payroll.Id);
        await LinkAsync(portal.Id, permits.Id);
        await LinkAsync(harbor.Id, archived.Id);
        await using (var db = Context())
        {
            Assert.True((await Records(db).ArchiveAsync(archived.Id)).IsOk);
        }

        var all = await ListAsync(cluster.Id, includeComponents: true);

        Assert.Equal(
            [(cluster.Id, "Depends on", "Active Directory"), (payroll.Id, "Required by", "Harbor HR"), (permits.Id, "Required by", "Permit Portal")],
            all.Select(l => (l.RecordId, l.Label, l.OtherRecordName)));
        Assert.Single(await ListAsync(cluster.Id));
    }

```

- [ ] **Step 2: Run them to see them fail**

```bash
dotnet build Vitals.slnx 2>&1 | grep -oE "error CS[0-9]+: [^[]+" | sort -u
```

Expected:

```text
error CS1061: 'RecordLinkView' does not contain a definition for 'OtherRecordClassCode' and no accessible extension method 'OtherRecordClassCode' accepting a first argument of type 'RecordLinkView' could be found (are you missing a using directive or an assembly reference?) 
error CS1061: 'RecordLinkView' does not contain a definition for 'OtherRecordSystemId' and no accessible extension method 'OtherRecordSystemId' accepting a first argument of type 'RecordLinkView' could be found (are you missing a using directive or an assembly reference?) 
error CS1061: 'RecordLinkView' does not contain a definition for 'OtherRecordSystemName' and no accessible extension method 'OtherRecordSystemName' accepting a first argument of type 'RecordLinkView' could be found (are you missing a using directive or an assembly reference?) 
error CS1061: 'RecordLinkView' does not contain a definition for 'OtherRecordTemplateId' and no accessible extension method 'OtherRecordTemplateId' accepting a first argument of type 'RecordLinkView' could be found (are you missing a using directive or an assembly reference?) 
error CS1061: 'RecordLinkView' does not contain a definition for 'RecordId' and no accessible extension method 'RecordId' accepting a first argument of type 'RecordLinkView' could be found (are you missing a using directive or an assembly reference?) 
error CS1503: Argument 2: cannot convert from 'bool' to 'System.Threading.CancellationToken' 
```

`RecordLinkView` has none of the new members yet, and `ListForRecordAsync` takes no `includeComponents`.

- [ ] **Step 3: Implement**

In `src/Vitals.Api/Contracts/ReviewAndLinkContracts.cs`, replace:

```csharp

/// <summary>A link as one of its two records sees it.</summary>
/// <param name="Direction"><c>outgoing</c> when this record is the link's From side, <c>incoming</c> when it is the To side.</param>
/// <param name="Label">The link type's label for an outgoing link ("Depends on"), its inverse label for an incoming one ("Required by").</param>
public sealed record RecordLinkResponse(
    Guid Id,
    LinkDirection Direction,
    Guid OtherRecordId,
    string OtherRecordName,
    RecordKind OtherRecordKind,
    bool OtherRecordIsArchived,
    string LinkTypeCode,
    string Label,
    string? Note)
{
    public static RecordLinkResponse From(RecordLinkView l) =>
        new(l.Id, l.Direction, l.OtherRecordId, l.OtherRecordName, l.OtherRecordKind, l.OtherRecordIsArchived, l.LinkTypeCode, l.Label, l.Note);
}

```

with:

```csharp

/// <summary>A link as one of its two records sees it.</summary>
/// <param name="RecordId">The record whose side this is: the one asked for, or one of its components (includeComponents).</param>
/// <param name="Direction"><c>outgoing</c> when this record is the link's From side, <c>incoming</c> when it is the To side.</param>
/// <param name="OtherRecordSystemId">When the other record is a component: its system.</param>
/// <param name="OtherRecordSystemName">When the other record is a component: its system's name.</param>
/// <param name="OtherRecordClassCode">The other record's class: a system's own, a component's system's.</param>
/// <param name="Label">The link type's label for an outgoing link ("Depends on"), its inverse label for an incoming one ("Required by").</param>
public sealed record RecordLinkResponse(
    Guid Id,
    Guid RecordId,
    LinkDirection Direction,
    Guid OtherRecordId,
    string OtherRecordName,
    RecordKind OtherRecordKind,
    bool OtherRecordIsArchived,
    Guid? OtherRecordSystemId,
    string? OtherRecordSystemName,
    string? OtherRecordClassCode,
    Guid OtherRecordTemplateId,
    string LinkTypeCode,
    string Label,
    string? Note)
{
    public static RecordLinkResponse From(RecordLinkView l) => new(
        l.Id,
        l.RecordId,
        l.Direction,
        l.OtherRecordId,
        l.OtherRecordName,
        l.OtherRecordKind,
        l.OtherRecordIsArchived,
        l.OtherRecordSystemId,
        l.OtherRecordSystemName,
        l.OtherRecordClassCode,
        l.OtherRecordTemplateId,
        l.LinkTypeCode,
        l.Label,
        l.Note);
}

```

In `src/Vitals.Api/Endpoints/LinkEndpoints.cs`, replace:

```csharp
        var ofRecord = api.MapGroup("/records/{recordId:guid}/links").WithTags("Links");

        ofRecord.MapGet("", async (Guid recordId, LinkService service, CancellationToken cancellationToken) =>
                ApiResults.Ok(await service.ListForRecordAsync(recordId, cancellationToken), list => list.Select(RecordLinkResponse.From).ToList()))
            .Produces<List<RecordLinkResponse>>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithName("ListLinks")
            .WithSummary("A record's links in both directions: outgoing first, then by label and the other record's name.");

        ofRecord.MapPost("", async (Guid recordId, CreateLinkRequest request, LinkService service, CancellationToken cancellationToken) =>
```

with:

```csharp
        var ofRecord = api.MapGroup("/records/{recordId:guid}/links").WithTags("Links");

        ofRecord.MapGet("", async (Guid recordId, LinkService service, CancellationToken cancellationToken, bool includeComponents = false) =>
                ApiResults.Ok(await service.ListForRecordAsync(recordId, includeComponents, cancellationToken), list => list.Select(RecordLinkResponse.From).ToList()))
            .Produces<List<RecordLinkResponse>>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithName("ListLinks")
            .WithSummary("A record's links in both directions: outgoing first, then by label and the other record's name. includeComponents adds the links of the components below it, each with its recordId.");

        ofRecord.MapPost("", async (Guid recordId, CreateLinkRequest request, LinkService service, CancellationToken cancellationToken) =>
```

In `src/Vitals.Data/Links/LinkService.cs`, replace:

```csharp
}

/// <summary>A link as one of its two records sees it.</summary>
public sealed record RecordLinkView(
    Guid Id,
    LinkDirection Direction,
    Guid OtherRecordId,
    string OtherRecordName,
    RecordKind OtherRecordKind,
    bool OtherRecordIsArchived,
    string LinkTypeCode,
    string Label,
```

with:

```csharp
}

/// <summary>
/// A link as one of its two records sees it: <see cref="RecordId"/> is that record (a system listed with its components
/// shows its components' links too). The other record comes with what a link needs to show it: its system (for a
/// component), its class (a component's system's) and its template.
/// </summary>
public sealed record RecordLinkView(
    Guid Id,
    Guid RecordId,
    LinkDirection Direction,
    Guid OtherRecordId,
    string OtherRecordName,
    RecordKind OtherRecordKind,
    bool OtherRecordIsArchived,
    Guid? OtherRecordSystemId,
    string? OtherRecordSystemName,
    string? OtherRecordClassCode,
    Guid OtherRecordTemplateId,
    string LinkTypeCode,
    string Label,
```

In `src/Vitals.Data/Links/LinkService.cs`, replace:

```csharp
    private const string BothArchivedMessage = "Both records are archived. Restore one of them before changing their links.";

    /// <summary>Every link of a record, in both directions: outgoing first, then by label and by the other record's name.</summary>
    public async Task<OperationResult<IReadOnlyList<RecordLinkView>>> ListForRecordAsync(Guid recordId, CancellationToken cancellationToken = default)
    {
        if (await RecordAsync(recordId, cancellationToken) is null)
        {
            return OperationResult<IReadOnlyList<RecordLinkView>>.NotFound(RecordMissingMessage);
        }

        var links = await db.RecordLinks
            .AsNoTracking()
            .Where(l => l.FromRecordId == recordId || l.ToRecordId == recordId)
            .ToListAsync(cancellationToken);
        var otherIds = links.Select(l => l.FromRecordId == recordId ? l.ToRecordId : l.FromRecordId).Distinct().ToList();
        var others = await Project(db.Records.Where(r => otherIds.Contains(r.Id))).ToDictionaryAsync(r => r.Id, cancellationToken);
        var types = await LinkTypesAsync(cancellationToken);

        return OperationResult<IReadOnlyList<RecordLinkView>>.Ok(links
            .Select(l => l.FromRecordId == recordId
                ? View(l, LinkDirection.Outgoing, others[l.ToRecordId], types)
                : View(l, LinkDirection.Incoming, others[l.FromRecordId], types))
            .OrderBy(v => v.Direction)
            .ThenBy(v => v.Label, StringComparer.OrdinalIgnoreCase)
            .ThenBy(v => v.OtherRecordName, StringComparer.OrdinalIgnoreCase)
```

with:

```csharp
    private const string BothArchivedMessage = "Both records are archived. Restore one of them before changing their links.";

    /// <summary>
    /// Every link of a record, in both directions: outgoing first, then by label and by the other record's name. With
    /// <paramref name="includeComponents"/>, the links of the components its page shows follow (sub-project 2 spec 3a: a
    /// database server's page gathers its databases' links), each component's in its name's order; a link between two of
    /// them is listed on each side.
    /// </summary>
    public async Task<OperationResult<IReadOnlyList<RecordLinkView>>> ListForRecordAsync(Guid recordId, bool includeComponents = false, CancellationToken cancellationToken = default)
    {
        var record = await db.Records.AsNoTracking().Where(r => r.Id == recordId).Select(r => new { r.Id, IsSystem = r is SystemRecord, r.IsArchived, r.ArchiveBatchId }).SingleOrDefaultAsync(cancellationToken);
        if (record is null)
        {
            return OperationResult<IReadOnlyList<RecordLinkView>>.NotFound(RecordMissingMessage);
        }

        var below = includeComponents
            ? await ComponentsBelow.Of(db, record.Id, record.IsSystem, record.IsArchived, record.ArchiveBatchId).AsNoTracking().Select(c => new { c.Id, c.Name }).ToListAsync(cancellationToken)
            : [];
        var order = below.OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase).Select(c => c.Id).Prepend(record.Id).ToList();
        var links = await db.RecordLinks
            .AsNoTracking()
            .Where(l => order.Contains(l.FromRecordId) || order.Contains(l.ToRecordId))
            .ToListAsync(cancellationToken);
        var otherIds = links.SelectMany(l => new[] { l.FromRecordId, l.ToRecordId }).Distinct().ToList();
        var others = await InfoAsync(otherIds, cancellationToken);
        var types = await LinkTypesAsync(cancellationToken);

        return OperationResult<IReadOnlyList<RecordLinkView>>.Ok(links
            .SelectMany(l => new[]
            {
                order.Contains(l.FromRecordId) ? View(l, l.FromRecordId, LinkDirection.Outgoing, others[l.ToRecordId], types) : null,
                order.Contains(l.ToRecordId) ? View(l, l.ToRecordId, LinkDirection.Incoming, others[l.FromRecordId], types) : null,
            })
            .OfType<RecordLinkView>()
            .OrderBy(v => order.IndexOf(v.RecordId))
            .ThenBy(v => v.Direction)
            .ThenBy(v => v.Label, StringComparer.OrdinalIgnoreCase)
            .ThenBy(v => v.OtherRecordName, StringComparer.OrdinalIgnoreCase)
```

In `src/Vitals.Data/Links/LinkService.cs`, replace:

```csharp
        }

        return OperationResult<RecordLinkView>.Ok(View(link, LinkDirection.Outgoing, to, types));
    }

```

with:

```csharp
        }

        return OperationResult<RecordLinkView>.Ok(View(link, from.Id, LinkDirection.Outgoing, (await InfoAsync([to.Id], cancellationToken))[to.Id], types));
    }

```

In `src/Vitals.Data/Links/LinkService.cs`, replace:

```csharp

    /// <summary>Outgoing links read with the label, incoming ones with the inverse label (the code if the type is gone).</summary>
    private static RecordLinkView View(RecordLinkEntity link, LinkDirection direction, RecordInfo other, Dictionary<string, LookupValueEntity> types)
    {
        var type = types.GetValueOrDefault(link.LinkTypeCode);
        var label = direction == LinkDirection.Outgoing ? type?.Label : type?.InverseLabel ?? type?.Label;
        return new RecordLinkView(link.Id, direction, other.Id, other.Name, other.Kind, other.IsArchived, link.LinkTypeCode, label ?? link.LinkTypeCode, link.Note);
    }

    private sealed record RecordInfo(Guid Id, string Name, RecordKind Kind, bool IsArchived);

    /// <summary>Filter before projecting: EF cannot translate a filter on the constructed record.</summary>
```

with:

```csharp

    /// <summary>Outgoing links read with the label, incoming ones with the inverse label (the code if the type is gone).</summary>
    private static RecordLinkView View(RecordLinkEntity link, Guid recordId, LinkDirection direction, OtherInfo other, Dictionary<string, LookupValueEntity> types)
    {
        var type = types.GetValueOrDefault(link.LinkTypeCode);
        var label = direction == LinkDirection.Outgoing ? type?.Label : type?.InverseLabel ?? type?.Label;
        return new RecordLinkView(
            link.Id,
            recordId,
            direction,
            other.Id,
            other.Name,
            other.Kind,
            other.IsArchived,
            other.SystemId,
            other.SystemName,
            other.ClassCode,
            other.TemplateId,
            link.LinkTypeCode,
            label ?? link.LinkTypeCode,
            link.Note);
    }

    private sealed record RecordInfo(Guid Id, string Name, RecordKind Kind, bool IsArchived);

    /// <summary>The other record of a link, with its system (for a component), its class (a component's system's) and its template.</summary>
    private sealed record OtherInfo(Guid Id, string Name, RecordKind Kind, bool IsArchived, Guid? SystemId, string? SystemName, string? ClassCode, Guid TemplateId);

    private async Task<Dictionary<Guid, OtherInfo>> InfoAsync(IReadOnlyList<Guid> ids, CancellationToken cancellationToken)
    {
        var systems = await db.Records.OfType<SystemRecord>().AsNoTracking().Where(s => ids.Contains(s.Id))
            .Select(s => new OtherInfo(s.Id, s.Name, RecordKind.System, s.IsArchived, null, null, s.ClassCode, s.TemplateId))
            .ToListAsync(cancellationToken);
        var components = await db.Records.OfType<ComponentRecord>().AsNoTracking().Where(c => ids.Contains(c.Id))
            .Select(c => new { c.Id, c.Name, c.IsArchived, c.SystemId, c.TemplateId })
            .ToListAsync(cancellationToken);
        var systemIds = components.Select(c => c.SystemId).Distinct().ToList();
        var parents = await db.Records.OfType<SystemRecord>().AsNoTracking().Where(s => systemIds.Contains(s.Id))
            .Select(s => new { s.Id, s.Name, s.ClassCode })
            .ToDictionaryAsync(s => s.Id, cancellationToken);
        return systems
            .Concat(components.Select(c => new OtherInfo(c.Id, c.Name, RecordKind.Component, c.IsArchived, c.SystemId, parents.GetValueOrDefault(c.SystemId)?.Name, parents.GetValueOrDefault(c.SystemId)?.ClassCode, c.TemplateId)))
            .ToDictionary(o => o.Id);
    }

    /// <summary>Filter before projecting: EF cannot translate a filter on the constructed record.</summary>
```

- [ ] **Step 4: Run the tests**

```bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\("
dotnet test Vitals.slnx --no-build 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+" | sort
```

Expected:

```text
    0 Warning(s)
    0 Error(s)
Passed!  - Failed:     0, Passed:   444, Skipped:     0, Total:   444
Passed!  - Failed:     0, Passed:   604, Skipped:     0, Total:   604
Passed!  - Failed:     0, Passed:   674, Skipped:     0, Total:   674
```

- [ ] **Step 5: Regenerate the client's API types, and run the client's tests**

The client's link fixtures use the new members, so they compile once the types have them.

```bash
(cd client && npm run generate:api > /dev/null && npm run check:api 2>&1 | tail -1)
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests ")
```

Expected:

```text
src/app/api/schema.d.ts matches the API.
      Tests  494 passed (494)
```

- [ ] **Step 6: Commit**

```bash
git add client/src/app/api/schema.d.ts \
  client/src/app/records/testing.ts \
  src/Vitals.Api/Contracts/ReviewAndLinkContracts.cs \
  src/Vitals.Api/Endpoints/LinkEndpoints.cs \
  src/Vitals.Data/Links/LinkService.cs \
  tests/Vitals.Api.Tests/LinkEndpointsTests.cs \
  tests/Vitals.Data.Tests/Links/LinkServiceTests.cs
git commit -m "feat(api): links name the other record's system, class and template, and a system can list its components' links

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

## Sub-project 2c-1 exit criteria

Run, with ports 5180 and 4200 free:

```bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\("
dotnet test Vitals.slnx --no-build 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+" | sort
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error" && npm run check:api 2>&1 | tail -1 && npm run build 2>&1 | grep -E "index.html|eval|WARNING")
(cd client && npm run e2e 2>&1 | grep -E "^ +[0-9]+ (passed|failed)" | sed -E "s/ \([0-9.]+m?s?\)//")
```

Expected:

```text
    0 Warning(s)
    0 Error(s)
Passed!  - Failed:     0, Passed:   444, Skipped:     0, Total:   444
Passed!  - Failed:     0, Passed:   604, Skipped:     0, Total:   604
Passed!  - Failed:     0, Passed:   674, Skipped:     0, Total:   674
      Tests  494 passed (494)
All files pass linting.
src/app/api/schema.d.ts matches the API.
index.html has no inline scripts or event handlers.
No script uses eval or new Function.
  40 passed
```

- `dotnet build` reports 0 warnings; Core 444, Data 604 and Api 674 tests pass (Core +15, Data +16, Api +8); the client's 494 unit tests pass, lint is clean, the types match the API (`check:api`), `index.html` has no inline script and no script uses `eval` or `new Function`; Playwright passes its 40 tests on the new sample data.
- `dotnet build` and `dotnet test` still work without Node.js.
- No migration: `dotnet ef migrations list` is unchanged (nothing in `src/Vitals.Data.Sqlite/Migrations` or `src/Vitals.Data.SqlServer/Migrations` changed).
- No independent review round and no screenshot sign-off (Michael, 2026-10-05): these checks are the exit criteria. The plan's code was reviewed while it was written, with a security lens on the lookup and host matching.
- [ ] "Status at merge" below is filled in; then a "ready to merge" message with the PR link. (The design log's 2c section comes with plan 2c-3's last task.)

## Status at merge (recorded after execution)

- **Delivery:** `feature/2c` from main `21e266f`, the code base the plan expected. This plan is its own pull request.
- **Final counts:** Core 444, Data 604, Api 674, with 0 warnings. The client has 494 tests, lint is clean, and `check:api` and the build checks pass. Playwright passes 40 tests. There are no migrations.
- **Divergences:** none. Every block was applied verbatim, and every fails-first step failed as written. Commit trailers name the model that wrote each commit.
- **Reviews:** none, as Michael chose on 2026-10-05.
- **Still open:** see "Next".

## Next: 2c-2 (links, the record picker and database pages)

- **Plan 2c-2** (`docs/superpowers/plans/2026-10-06-sub-project-2c-2-links-picker-databases.md`) builds on this: the server columns, DNS aliases and platform on the record and edit pages; the record picker over `GET records/lookup`; Add link and Remove link; the "Link to a system" field with the picker; and the database server's and database's pages (the rack, "Systems that need it", "Required by", where to connect), using `includeComponents` and the links' new members.
- **Plan 2c-3** uses `GET attachments/limits` for its uploads.
- **Carried:** an internationalised host name is indexed as typed, so its `xn--` form and its Unicode form don't find each other; the lookup reads every active record's name and aliases (search, sub-project 4, takes over at scale); a re-declared core list's settings other than its item settings are checked and then left out; the lookup's escaping of LIKE wildcards is tested on SQLite only. Everything carried from 2b ("Next: 2c" of plan 2b-2) stays carried.
