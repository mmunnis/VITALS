# VITALS Foundation, Phase 1: Core model and field registry. Implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Build a .NET 10 solution with the complete flexible-field engine in `Vitals.Core`: all 17 field types, the template and record-document model, the save pipeline, projections, template upgrades and review scheduling. Add a minimal API that serves OpenAPI and Scalar and lists the field types.

**Architecture:** `Vitals.Core` has no dependency on EF Core or ASP.NET. Field values are `System.Text.Json.Nodes` trees. Each field type is one class implementing `IFieldType`, registered in `FieldTypeRegistry`. `DocumentProcessor` normalizes and validates a record document against its template's effective layout. `RecordProjector` extracts watched dates, index terms and search text. `TemplateUpgrader` moves a record to a newer template version without losing data. `Vitals.Api` is a thin ASP.NET Core host. Persistence arrives in Phase 2.

**Tech Stack:** .NET 10 (SDK 10.0.401 installed at `~/.dotnet`), C# latest, xUnit 2.9.3, HtmlSanitizer 9.2.1039 (MIT, brings AngleSharp), Microsoft.AspNetCore.OpenApi 10.0.12, Scalar.AspNetCore 2.17.13, Microsoft.AspNetCore.Mvc.Testing 10.0.12.

**Spec:** `docs/superpowers/specs/2026-10-03-vitals-foundation-design.md` (sections 3, 4.2–4.4, 4.6 and the NextReviewDue rule). This plan is Phase 1 of the five phases listed in spec section 2.

---

## Conventions for every task

- Run all commands from the repo root `/Users/blackmetallic/Development/VITALS`, on branch `feature/foundation`.
- On this Mac, `dotnet` is not on PATH. Prefix shell sessions with `export PATH="$HOME/.dotnet:$PATH" DOTNET_CLI_TELEMETRY_OPTOUT=1`.
- `TreatWarningsAsErrors` is on. A warning fails the build, so fix it; never suppress it.
- Commit messages end with the trailer line `Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>`.
- The Core project uses these namespaces:
  - `Vitals.Core.Fields` for primitives, the registry and the base class
  - `Vitals.Core.Fields.Types` for the concrete types
  - `Vitals.Core.RichText`
  - `Vitals.Core.Templates`
  - `Vitals.Core.Records`
  - `Vitals.Core.Reviews`
- The test namespaces mirror these with the prefix `Vitals.Core.Tests`.

## File map (created in this phase)

```
global.json, .gitignore, Directory.Build.props, Directory.Packages.props, Vitals.slnx, README.md
src/Vitals.Core/Vitals.Core.csproj
src/Vitals.Core/VitalsJson.cs                         shared JsonSerializerOptions
src/Vitals.Core/Fields/FieldPath.cs                   validation paths: values.environments[<id>].ips[1]
src/Vitals.Core/Fields/FieldError.cs
src/Vitals.Core/Fields/FieldDefinition.cs             one field: key, section, label, type, settings, help, required, order, pinned
src/Vitals.Core/Fields/SectionDefinition.cs
src/Vitals.Core/Fields/Projections.cs                 SearchText, WatchedDate, IndexTerm (+ enums)
src/Vitals.Core/Fields/IFieldType.cs
src/Vitals.Core/Fields/IFieldValidationContext.cs     lookups that need the database (environments, attachments, records, link types)
src/Vitals.Core/Fields/KeyRules.cs                    key format + unique-key generation
src/Vitals.Core/Fields/Validators.cs                  IP, host, URL, email, date
src/Vitals.Core/Fields/JsonRead.cs                    internal JSON helpers
src/Vitals.Core/Fields/ObjectValue.cs                 internal helpers for object-shaped values (ids, trimming)
src/Vitals.Core/Fields/FieldTypeBase.cs               base class + NoSettings
src/Vitals.Core/Fields/FieldTypeRegistry.cs
src/Vitals.Core/Fields/FieldShape.cs                  "same type?" comparison used by templates and upgrades
src/Vitals.Core/Fields/Types/*.cs                     17 field types
src/Vitals.Core/RichText/RichTextSanitizer.cs
src/Vitals.Core/Templates/TemplateDefinition.cs
src/Vitals.Core/Templates/CoreFields.cs               locked core sections and fields
src/Vitals.Core/Templates/FieldDefinitionRules.cs     shared definition checks
src/Vitals.Core/Templates/TemplateDefinitionValidator.cs
src/Vitals.Core/Templates/TemplateUpgrader.cs
src/Vitals.Core/Records/RecordDocument.cs
src/Vitals.Core/Records/EffectiveLayout.cs
src/Vitals.Core/Records/DocumentProcessor.cs
src/Vitals.Core/Records/RecordProjector.cs
src/Vitals.Core/Reviews/ReviewSchedule.cs
src/Vitals.Api/Vitals.Api.csproj, Program.cs, appsettings*.json, Properties/launchSettings.json
tests/Vitals.Core.Tests/...                           one test file per unit above
tests/Vitals.Api.Tests/FoundationEndpointsTests.cs
```

---

### Task 1: Solution scaffold

**Files:**
- Create: `global.json`, `.gitignore`, `Directory.Build.props`, `Directory.Packages.props`, `Vitals.slnx`
- Create: `src/Vitals.Core/Vitals.Core.csproj`, `tests/Vitals.Core.Tests/Vitals.Core.Tests.csproj`

- [ ] **Step 1: Generate the solution, projects, global.json and .gitignore**

```bash
export PATH="$HOME/.dotnet:$PATH" DOTNET_CLI_TELEMETRY_OPTOUT=1
dotnet new gitignore
dotnet new globaljson --sdk-version 10.0.100 --roll-forward latestFeature
dotnet new sln -n Vitals
dotnet new classlib -o src/Vitals.Core
dotnet new xunit -o tests/Vitals.Core.Tests
rm src/Vitals.Core/Class1.cs tests/Vitals.Core.Tests/UnitTest1.cs
dotnet sln Vitals.slnx add src/Vitals.Core/Vitals.Core.csproj tests/Vitals.Core.Tests/Vitals.Core.Tests.csproj
```

Expected: `Vitals.slnx` exists. The .NET 10 SDK creates `.slnx`, the new XML solution format; VS Code and Visual Studio 2022 17.13+ open it.

- [ ] **Step 2: Write `Directory.Build.props`**

```xml
<Project>
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <LangVersion>latest</LangVersion>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
  </PropertyGroup>
</Project>
```

- [ ] **Step 3: Write `Directory.Packages.props` (central package versions)**

```xml
<Project>
  <PropertyGroup>
    <ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally>
  </PropertyGroup>
  <ItemGroup>
    <PackageVersion Include="HtmlSanitizer" Version="9.2.1039" />
    <PackageVersion Include="Microsoft.AspNetCore.OpenApi" Version="10.0.12" />
    <PackageVersion Include="Scalar.AspNetCore" Version="2.17.13" />
    <PackageVersion Include="Microsoft.AspNetCore.Mvc.Testing" Version="10.0.12" />
    <PackageVersion Include="coverlet.collector" Version="6.0.4" />
    <PackageVersion Include="Microsoft.NET.Test.Sdk" Version="17.14.1" />
    <PackageVersion Include="xunit" Version="2.9.3" />
    <PackageVersion Include="xunit.runner.visualstudio" Version="3.1.4" />
  </ItemGroup>
</Project>
```

- [ ] **Step 4: Replace `src/Vitals.Core/Vitals.Core.csproj`**

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <ItemGroup>
    <InternalsVisibleTo Include="Vitals.Core.Tests" />
  </ItemGroup>
</Project>
```

- [ ] **Step 5: Replace `tests/Vitals.Core.Tests/Vitals.Core.Tests.csproj`**

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <IsPackable>false</IsPackable>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="coverlet.collector" />
    <PackageReference Include="Microsoft.NET.Test.Sdk" />
    <PackageReference Include="xunit" />
    <PackageReference Include="xunit.runner.visualstudio" />
  </ItemGroup>
  <ItemGroup>
    <Using Include="Xunit" />
  </ItemGroup>
  <ItemGroup>
    <ProjectReference Include="..\..\src\Vitals.Core\Vitals.Core.csproj" />
  </ItemGroup>
</Project>
```

- [ ] **Step 6: Build and test**

Run: `dotnet build Vitals.slnx && dotnet test Vitals.slnx`
Expected: `Build succeeded` with 0 warnings. The test run reports that no tests were found, with exit code 0.

- [ ] **Step 7: Commit**

```bash
git add -A
git commit -m "build: scaffold Vitals solution with Core and Core.Tests

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 2: Field primitives and key rules

**Files:**
- Create: `src/Vitals.Core/VitalsJson.cs`, `src/Vitals.Core/Fields/FieldPath.cs`, `FieldError.cs`, `FieldDefinition.cs`, `SectionDefinition.cs`, `Projections.cs`, `IFieldType.cs`, `IFieldValidationContext.cs`, `KeyRules.cs`, `JsonRead.cs`
- Test: `tests/Vitals.Core.Tests/Fields/FieldPathTests.cs`, `tests/Vitals.Core.Tests/Fields/KeyRulesTests.cs`

- [ ] **Step 1: Write the failing tests**

`tests/Vitals.Core.Tests/Fields/FieldPathTests.cs`:
```csharp
using Vitals.Core.Fields;

namespace Vitals.Core.Tests.Fields;

public class FieldPathTests
{
    [Fact]
    public void Builds_value_paths_with_item_ids_and_indexes()
    {
        var id = Guid.Parse("6f1c2a52-0000-0000-0000-000000000001");
        var path = FieldPath.ForValue("environments").Item(id).Property("ips").Index(1);
        Assert.Equal("values.environments[6f1c2a52-0000-0000-0000-000000000001].ips[1]", path.Value);
    }

    [Fact]
    public void Root_paths_have_no_values_prefix()
    {
        Assert.Equal("fields[2].type", FieldPath.Root("fields").Index(2).Property("type").Value);
    }
}
```

`tests/Vitals.Core.Tests/Fields/KeyRulesTests.cs`:
```csharp
using Vitals.Core.Fields;

namespace Vitals.Core.Tests.Fields;

public class KeyRulesTests
{
    [Theory]
    [InlineData("a")]
    [InlineData("serviceNowCi")]
    [InlineData("x1")]
    public void Accepts_valid_keys(string key) => Assert.True(KeyRules.IsValid(key));

    [Theory]
    [InlineData("")]
    [InlineData("1abc")]
    [InlineData("Abc")]
    [InlineData("has_underscore")]
    [InlineData("has-dash")]
    public void Rejects_invalid_keys(string key) => Assert.False(KeyRules.IsValid(key));

    [Fact]
    public void Enforces_maximum_length()
    {
        Assert.True(KeyRules.IsValid("a" + new string('b', 63)));
        Assert.False(KeyRules.IsValid("a" + new string('b', 64)));
    }

    [Fact]
    public void MakeUnique_appends_suffix_then_counter()
    {
        Assert.Equal("vendorRecord", KeyRules.MakeUnique("vendor", "Record", new HashSet<string>()));
        Assert.Equal("vendorRecord2", KeyRules.MakeUnique("vendor", "Record", new HashSet<string> { "vendorRecord" }));
    }

    [Fact]
    public void MakeUnique_trims_long_keys_to_fit()
    {
        var key = KeyRules.MakeUnique("a" + new string('b', 63), "Record", new HashSet<string>());
        Assert.Equal(64, key.Length);
        Assert.EndsWith("Record", key);
        Assert.True(KeyRules.IsValid(key));
    }
}
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test tests/Vitals.Core.Tests --filter "FullyQualifiedName~FieldPathTests|FullyQualifiedName~KeyRulesTests"`
Expected: build FAILS with `The type or namespace name 'FieldPath' could not be found`.

- [ ] **Step 3: Write the primitives**

`src/Vitals.Core/VitalsJson.cs`:
```csharp
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Vitals.Core;

/// <summary>JSON options shared by every stored VITALS document (camelCase, nulls omitted).</summary>
public static class VitalsJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };
}
```

`src/Vitals.Core/Fields/FieldPath.cs`:
```csharp
namespace Vitals.Core.Fields;

/// <summary>
/// Address of a value inside a request, used as the key of a validation error.
/// Object values and table rows are addressed by id; arrays of primitives by index.
/// </summary>
public readonly record struct FieldPath(string Value)
{
    public static FieldPath Root(string name) => new(name);

    public static FieldPath ForValue(string fieldKey) => new($"values.{fieldKey}");

    public FieldPath Property(string name) => new($"{Value}.{name}");

    public FieldPath Item(Guid id) => new($"{Value}[{id}]");

    public FieldPath Index(int index) => new($"{Value}[{index}]");

    public override string ToString() => Value;
}
```

`src/Vitals.Core/Fields/FieldError.cs`:
```csharp
namespace Vitals.Core.Fields;

public sealed record FieldError(string Path, string Message)
{
    public FieldError(FieldPath path, string message) : this(path.Value, message)
    {
    }
}
```

`src/Vitals.Core/Fields/FieldDefinition.cs`:
```csharp
using System.Text.Json.Nodes;

namespace Vitals.Core.Fields;

/// <summary>One field in a template or added to a single record.</summary>
public sealed record FieldDefinition
{
    public required string Key { get; init; }
    public required string Section { get; init; }
    public required string Label { get; init; }
    public required string Type { get; init; }
    public JsonObject? Settings { get; init; }
    public string? Help { get; init; }
    public bool Required { get; init; }
    public int Order { get; init; }
    public bool Pinned { get; init; }
}
```

`src/Vitals.Core/Fields/SectionDefinition.cs`:
```csharp
namespace Vitals.Core.Fields;

public sealed record SectionDefinition
{
    public required string Key { get; init; }
    public required string Title { get; init; }
    public int Order { get; init; }
}
```

`src/Vitals.Core/Fields/Projections.cs`:
```csharp
namespace Vitals.Core.Fields;

public enum SearchWeight
{
    Short,
    Long,
}

public sealed record SearchText(string Text, SearchWeight Weight);

public enum WatchKind
{
    Certificate,
    Secret,
    Date,
}

/// <summary>A date the dashboard and reminder job watch, wherever it lives in a record.</summary>
public sealed record WatchedDate(string FieldKey, Guid? ValueId, WatchKind Kind, string Name, DateOnly ExpiresOn);

public enum IndexTermKind
{
    Host,
    Ip,
    Environment,
    ExternalId,
}

public sealed record IndexTerm(IndexTermKind Kind, string Value)
{
    public static IndexTerm Of(IndexTermKind kind, string value) => new(kind, value.Trim().ToLowerInvariant());
}
```

`src/Vitals.Core/Fields/IFieldValidationContext.cs`:
```csharp
namespace Vitals.Core.Fields;

/// <summary>Checks that need data outside the record. Phase 2 implements this against the database.</summary>
public interface IFieldValidationContext
{
    bool IsKnownEnvironment(string code);

    bool IsRecordAttachment(Guid attachmentId);

    bool RecordExists(Guid recordId);

    bool IsKnownLinkType(string code);
}
```

`src/Vitals.Core/Fields/IFieldType.cs`:
```csharp
using System.Text.Json.Nodes;

namespace Vitals.Core.Fields;

/// <summary>
/// One kind of field. Adding a type means adding one class (and later one Angular editor).
/// Callers always <see cref="Normalize"/> a value before calling the other methods.
/// </summary>
public interface IFieldType
{
    string Key { get; }

    string DisplayName { get; }

    /// <summary>Shown in the "Add field" picker.</summary>
    string Description { get; }

    /// <summary>Governs exports and value display only; sensitive types still contribute non-secret text to search.</summary>
    bool IsSensitive { get; }

    /// <summary>True when the type may be a table column.</summary>
    bool IsScalar { get; }

    Type SettingsType { get; }

    IEnumerable<FieldError> ValidateSettings(JsonObject? settings, FieldPath path);

    /// <summary>Returns a new, detached node: trimmed, unknown properties removed, ids assigned. Null means "no value".</summary>
    JsonNode? Normalize(JsonNode? value, FieldDefinition definition);

    IEnumerable<FieldError> Validate(JsonNode? value, FieldDefinition definition, FieldPath path, IFieldValidationContext context);

    /// <summary>Used for the required flag (a completeness rule, never a save blocker).</summary>
    bool HasValue(JsonNode? value, FieldDefinition definition);

    IEnumerable<SearchText> GetSearchText(JsonNode? value, FieldDefinition definition);

    IEnumerable<WatchedDate> GetWatchedDates(JsonNode? value, FieldDefinition definition);

    IEnumerable<IndexTerm> GetIndexTerms(JsonNode? value, FieldDefinition definition);
}
```

`src/Vitals.Core/Fields/KeyRules.cs`:
```csharp
using System.Globalization;
using System.Text.RegularExpressions;

namespace Vitals.Core.Fields;

/// <summary>Field, section and column keys appear in URLs and error paths, so they are deliberately plain.</summary>
public static partial class KeyRules
{
    public const int MaxLength = 64;

    public const string InvalidMessage = "Use 1–64 letters and digits, starting with a lower-case letter.";

    [GeneratedRegex("^[a-z][A-Za-z0-9]{0,63}$")]
    private static partial Regex KeyPattern();

    public static bool IsValid(string? key) => key is not null && KeyPattern().IsMatch(key);

    /// <summary>Returns baseKey + suffix (then suffix2, suffix3…), trimming baseKey so the result fits.</summary>
    public static string MakeUnique(string baseKey, string suffix, IReadOnlySet<string> taken)
    {
        for (var n = 1; ; n++)
        {
            var tail = n == 1 ? suffix : suffix + n.ToString(CultureInfo.InvariantCulture);
            var stem = baseKey.Length + tail.Length > MaxLength ? baseKey[..(MaxLength - tail.Length)] : baseKey;
            var candidate = stem + tail;
            if (!taken.Contains(candidate))
            {
                return candidate;
            }
        }
    }
}
```

`src/Vitals.Core/Fields/JsonRead.cs`:
```csharp
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Vitals.Core.Fields;

internal static class JsonRead
{
    public static bool IsString(JsonNode? node) => node is JsonValue v && v.GetValueKind() == JsonValueKind.String;

    public static string? String(JsonNode? node) => IsString(node) ? node!.GetValue<string>() : null;

    public static string? TrimmedString(JsonNode? node)
    {
        var s = String(node)?.Trim();
        return string.IsNullOrEmpty(s) ? null : s;
    }

    public static Guid? Guid(JsonNode? node) => System.Guid.TryParse(String(node), out var g) ? g : null;

    public static decimal? Decimal(JsonNode? node) =>
        node is JsonValue v
        && v.GetValueKind() == JsonValueKind.Number
        && decimal.TryParse(v.ToJsonString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var d)
            ? d
            : null;

    public static bool IsBoolean(JsonNode? node) =>
        node is JsonValue v && v.GetValueKind() is JsonValueKind.True or JsonValueKind.False;
}
```

- [ ] **Step 4: Run the tests to verify they pass**

Run: `dotnet test tests/Vitals.Core.Tests --filter "FullyQualifiedName~FieldPathTests|FullyQualifiedName~KeyRulesTests"`
Expected: PASS (13 tests).

- [ ] **Step 5: Commit**

```bash
git add -A
git commit -m "feat(core): field primitives, paths and key rules

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 3: Value validators

**Files:**
- Create: `src/Vitals.Core/Fields/Validators.cs`
- Test: `tests/Vitals.Core.Tests/Fields/ValidatorsTests.cs`

- [ ] **Step 1: Write the failing tests**

```csharp
using Vitals.Core.Fields;

namespace Vitals.Core.Tests.Fields;

public class ValidatorsTests
{
    [Theory]
    [InlineData("10.20.4.11")]
    [InlineData("0.0.0.0")]
    [InlineData("255.255.255.255")]
    [InlineData("fe80::1")]
    [InlineData("2001:db8::8a2e:370:7334")]
    public void Accepts_ip_addresses(string ip) => Assert.True(Validators.IsIpAddress(ip));

    [Theory]
    [InlineData("10.20.4.311")]
    [InlineData("10.20.4")]
    [InlineData("10.20.4.11.5")]
    [InlineData("1")]
    [InlineData("abc")]
    [InlineData("10.20.4.-1")]
    public void Rejects_bad_ip_addresses(string ip) => Assert.False(Validators.IsIpAddress(ip));

    [Fact]
    public void Ip_error_names_ipv4_for_dotted_numbers()
    {
        Assert.Equal("10.20.4.311 is not a valid IPv4 address.", Validators.IpAddressError("10.20.4.311"));
        Assert.Equal("abc is not a valid IP address.", Validators.IpAddressError("abc"));
    }

    [Theory]
    [InlineData("hrapp-p01.corp.riverton.gov")]
    [InlineData("localhost")]
    [InlineData("münchen.example")]
    [InlineData("a")]
    public void Accepts_host_names(string host) => Assert.True(Validators.IsHostName(host));

    [Theory]
    [InlineData("")]
    [InlineData("-bad.example")]
    [InlineData("bad-.example")]
    [InlineData("has space.example")]
    [InlineData("under_score.example")]
    [InlineData("a..b")]
    public void Rejects_bad_host_names(string host) => Assert.False(Validators.IsHostName(host));

    [Fact]
    public void Rejects_host_names_longer_than_253_characters()
    {
        var host = string.Join('.', Enumerable.Repeat(new string('a', 50), 6));
        Assert.False(Validators.IsHostName(host));
    }

    [Theory]
    [InlineData("https://harbor.riverton.gov", true)]
    [InlineData("http://x.example/path?q=1", true)]
    [InlineData("ftp://x.example", false)]
    [InlineData("harbor.riverton.gov", false)]
    [InlineData("javascript:alert(1)", false)]
    public void Checks_http_urls(string url, bool valid) => Assert.Equal(valid, Validators.IsHttpUrl(url));

    [Theory]
    [InlineData("dana.whitfield@riverton.gov", true)]
    [InlineData("Dana <dana@riverton.gov>", false)]
    [InlineData("not-an-email", false)]
    public void Checks_emails(string email, bool valid) => Assert.Equal(valid, Validators.IsEmail(email));

    [Theory]
    [InlineData("2026-10-15", true)]
    [InlineData("10/15/2026", false)]
    [InlineData("2026-13-01", false)]
    [InlineData("2026-02-30", false)]
    public void Checks_dates(string date, bool valid) => Assert.Equal(valid, Validators.TryParseDate(date, out _));
}
```

- [ ] **Step 2: Run to verify failure**

Run: `dotnet test tests/Vitals.Core.Tests --filter FullyQualifiedName~ValidatorsTests`
Expected: build FAILS with `The name 'Validators' does not exist`.

- [ ] **Step 3: Implement `src/Vitals.Core/Fields/Validators.cs`**

```csharp
using System.Globalization;
using System.Net;
using System.Net.Mail;
using System.Net.Sockets;
using System.Text.RegularExpressions;

namespace Vitals.Core.Fields;

public static partial class Validators
{
    public const string HttpUrlMessage = "Enter a full address starting with http:// or https://.";
    public const string DateMessage = "Enter a date as YYYY-MM-DD.";

    [GeneratedRegex("^[A-Za-z0-9](?:[A-Za-z0-9-]{0,61}[A-Za-z0-9])?$")]
    private static partial Regex HostLabel();

    public static bool IsIPv4(string value)
    {
        var parts = value.Split('.');
        if (parts.Length != 4)
        {
            return false;
        }

        foreach (var part in parts)
        {
            if (part.Length is 0 or > 3 || !part.All(char.IsAsciiDigit))
            {
                return false;
            }

            if (int.Parse(part, CultureInfo.InvariantCulture) > 255)
            {
                return false;
            }
        }

        return true;
    }

    public static bool IsIPv6(string value) =>
        value.Contains(':', StringComparison.Ordinal)
        && IPAddress.TryParse(value, out var address)
        && address.AddressFamily == AddressFamily.InterNetworkV6;

    public static bool IsIpAddress(string value) => IsIPv4(value) || IsIPv6(value);

    public static string IpAddressError(string value) =>
        value.All(c => char.IsAsciiDigit(c) || c == '.')
            ? $"{value} is not a valid IPv4 address."
            : $"{value} is not a valid IP address.";

    /// <summary>RFC 1123 host name; internationalized names are checked in their ASCII (punycode) form.</summary>
    public static bool IsHostName(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > 253)
        {
            return false;
        }

        string ascii;
        try
        {
            ascii = new IdnMapping().GetAscii(value);
        }
        catch (ArgumentException)
        {
            return false;
        }

        return ascii.Length <= 253 && ascii.Split('.').All(label => HostLabel().IsMatch(label));
    }

    public static bool IsHttpUrl(string value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
        && !string.IsNullOrEmpty(uri.Host);

    public static bool IsEmail(string value) =>
        MailAddress.TryCreate(value, out var address)
        && string.Equals(address.Address, value, StringComparison.OrdinalIgnoreCase);

    public static bool TryParseDate(string? value, out DateOnly date) =>
        DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
}
```

- [ ] **Step 4: Run to verify pass**

Run: `dotnet test tests/Vitals.Core.Tests --filter FullyQualifiedName~ValidatorsTests`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add -A
git commit -m "feat(core): IP, host, URL, email and date validators

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 4: Field type base, registry and simple types (text, number, date, checkbox)

**Files:**
- Create: `src/Vitals.Core/Fields/FieldTypeBase.cs`, `src/Vitals.Core/Fields/ObjectValue.cs`, `src/Vitals.Core/Fields/FieldTypeRegistry.cs`
- Create: `src/Vitals.Core/Fields/Types/TextFieldType.cs`, `NumberFieldType.cs`, `DateFieldType.cs`, `CheckboxFieldType.cs`
- Create (test support): `tests/Vitals.Core.Tests/Support/F.cs`, `tests/Vitals.Core.Tests/Support/FakeContext.cs`
- Test: `tests/Vitals.Core.Tests/Fields/Types/SimpleTypesTests.cs`, `tests/Vitals.Core.Tests/Fields/FieldTypeRegistryTests.cs`

- [ ] **Step 1: Write test support**

`tests/Vitals.Core.Tests/Support/F.cs`:
```csharp
using System.Text.Json.Nodes;
using Vitals.Core.Fields;

namespace Vitals.Core.Tests.Support;

/// <summary>Short helpers so tests read like the data they check.</summary>
internal static class F
{
    public static FieldTypeRegistry Registry { get; } = FieldTypeRegistry.CreateDefault();

    public static FieldPath P { get; } = FieldPath.ForValue("f");

    public static JsonNode? J(string json) => JsonNode.Parse(json);

    public static JsonObject Obj(string json) => JsonNode.Parse(json)!.AsObject();

    public static FieldDefinition Def(
        string type,
        string? settingsJson = null,
        string key = "f",
        string label = "Field",
        bool required = false,
        string section = "overview") => new()
    {
        Key = key,
        Section = section,
        Label = label,
        Type = type,
        Required = required,
        Settings = settingsJson is null ? null : Obj(settingsJson),
    };
}
```

`tests/Vitals.Core.Tests/Support/FakeContext.cs`:
```csharp
using Vitals.Core.Fields;

namespace Vitals.Core.Tests.Support;

internal sealed class FakeContext : IFieldValidationContext
{
    public static FakeContext Default => new();

    public HashSet<string> Environments { get; } = new(StringComparer.OrdinalIgnoreCase) { "Development", "Integration", "Production" };

    public HashSet<Guid> Attachments { get; } = [];

    public HashSet<Guid> Records { get; } = [];

    public HashSet<string> LinkTypes { get; } = new(StringComparer.OrdinalIgnoreCase) { "depends-on", "integrates-with", "replaced-by" };

    public bool IsKnownEnvironment(string code) => Environments.Contains(code);

    public bool IsRecordAttachment(Guid attachmentId) => Attachments.Contains(attachmentId);

    public bool RecordExists(Guid recordId) => Records.Contains(recordId);

    public bool IsKnownLinkType(string code) => LinkTypes.Contains(code);
}
```

- [ ] **Step 2: Write the failing tests**

`tests/Vitals.Core.Tests/Fields/Types/SimpleTypesTests.cs`:
```csharp
using System.Text.Json.Nodes;
using Vitals.Core.Fields;
using Vitals.Core.Fields.Types;
using Vitals.Core.Tests.Support;

namespace Vitals.Core.Tests.Fields.Types;

public class TextFieldTypeTests
{
    private readonly TextFieldType _type = new();

    [Fact]
    public void Normalize_trims_and_drops_blank_text()
    {
        Assert.Equal("hi", _type.Normalize(F.J("\"  hi  \""), F.Def("text"))!.GetValue<string>());
        Assert.Null(_type.Normalize(F.J("\"   \""), F.Def("text")));
    }

    [Fact]
    public void Validate_rejects_non_text()
    {
        var error = Assert.Single(_type.Validate(F.J("5"), F.Def("text"), F.P, FakeContext.Default));
        Assert.Equal("values.f", error.Path);
        Assert.Equal("Expected text.", error.Message);
    }

    [Fact]
    public void Validate_enforces_max_length()
    {
        var def = F.Def("text", """{"maxLength":5}""");
        var error = Assert.Single(_type.Validate(F.J("\"toolong\""), def, F.P, FakeContext.Default));
        Assert.Equal("Must be 5 characters or fewer.", error.Message);
    }

    [Fact]
    public void HasValue_is_false_for_missing_text()
    {
        Assert.False(_type.HasValue(null, F.Def("text")));
        Assert.True(_type.HasValue(F.J("\"x\""), F.Def("text")));
    }

    [Fact]
    public void Search_weight_depends_on_length()
    {
        Assert.Equal(SearchWeight.Short, Assert.Single(_type.GetSearchText(F.J("\"short\""), F.Def("text"))).Weight);
        var longText = JsonValue.Create(new string('x', 201));
        Assert.Equal(SearchWeight.Long, Assert.Single(_type.GetSearchText(longText, F.Def("text"))).Weight);
    }

    [Fact]
    public void Settings_are_validated()
    {
        var path = FieldPath.Root("settings");
        Assert.Single(_type.ValidateSettings(F.Obj("""{"maxLength":0}"""), path));
        Assert.Contains("Invalid settings", Assert.Single(_type.ValidateSettings(F.Obj("""{"bogus":1}"""), path)).Message);
        Assert.Empty(_type.ValidateSettings(F.Obj("""{"maxLength":10,"multiline":true}"""), path));
    }
}

public class NumberFieldTypeTests
{
    private readonly NumberFieldType _type = new();

    [Fact]
    public void Validate_rejects_text()
    {
        Assert.Equal("Expected a number.", Assert.Single(_type.Validate(F.J("\"5\""), F.Def("number"), F.P, FakeContext.Default)).Message);
    }

    [Fact]
    public void Validate_enforces_limits()
    {
        var def = F.Def("number", """{"min":1,"max":10}""");
        Assert.Equal("Must be at least 1.", Assert.Single(_type.Validate(F.J("0"), def, F.P, FakeContext.Default)).Message);
        Assert.Equal("Must be at most 10.", Assert.Single(_type.Validate(F.J("11"), def, F.P, FakeContext.Default)).Message);
        Assert.Empty(_type.Validate(F.J("5.5"), def, F.P, FakeContext.Default));
    }

    [Fact]
    public void Settings_min_cannot_exceed_max()
    {
        Assert.Single(_type.ValidateSettings(F.Obj("""{"min":5,"max":1}"""), FieldPath.Root("settings")));
    }

    [Fact]
    public void HasValue_only_for_numbers()
    {
        Assert.True(_type.HasValue(F.J("0"), F.Def("number")));
        Assert.False(_type.HasValue(F.J("\"0\""), F.Def("number")));
    }
}

public class DateFieldTypeTests
{
    private readonly DateFieldType _type = new();

    [Fact]
    public void Validate_requires_iso_dates()
    {
        Assert.Empty(_type.Validate(F.J("\"2026-10-15\""), F.Def("date"), F.P, FakeContext.Default));
        Assert.Equal(Validators.DateMessage, Assert.Single(_type.Validate(F.J("\"10/15/2026\""), F.Def("date"), F.P, FakeContext.Default)).Message);
    }

    [Fact]
    public void Watched_dates_only_when_the_field_is_watched()
    {
        var watched = F.Def("date", """{"watch":true}""", key: "renewalDate", label: "Renewal date");
        var date = Assert.Single(_type.GetWatchedDates(F.J("\"2027-06-30\""), watched));
        Assert.Equal(new WatchedDate("renewalDate", null, WatchKind.Date, "Renewal date", new DateOnly(2027, 6, 30)), date);
        Assert.Empty(_type.GetWatchedDates(F.J("\"2027-06-30\""), F.Def("date")));
    }
}

public class CheckboxFieldTypeTests
{
    private readonly CheckboxFieldType _type = new();

    [Fact]
    public void Validate_requires_a_boolean()
    {
        Assert.Empty(_type.Validate(F.J("true"), F.Def("checkbox"), F.P, FakeContext.Default));
        Assert.Equal("Expected true or false.", Assert.Single(_type.Validate(F.J("\"yes\""), F.Def("checkbox"), F.P, FakeContext.Default)).Message);
    }

    [Fact]
    public void False_counts_as_a_value()
    {
        Assert.True(_type.HasValue(F.J("false"), F.Def("checkbox")));
    }
}
```

`tests/Vitals.Core.Tests/Fields/FieldTypeRegistryTests.cs`:
```csharp
using Vitals.Core.Fields;
using Vitals.Core.Fields.Types;

namespace Vitals.Core.Tests.Fields;

public class FieldTypeRegistryTests
{
    [Fact]
    public void Resolves_registered_types()
    {
        Assert.IsType<TextFieldType>(FieldTypeRegistry.CreateDefault().Get("text"));
    }

    [Fact]
    public void Unknown_type_throws()
    {
        Assert.Throws<KeyNotFoundException>(() => FieldTypeRegistry.CreateDefault().Get("hologram"));
    }

    [Fact]
    public void Duplicate_registration_throws()
    {
        var registry = FieldTypeRegistry.CreateDefault();
        Assert.Throws<InvalidOperationException>(() => registry.Add(new TextFieldType()));
    }
}
```

- [ ] **Step 3: Run to verify failure**

Run: `dotnet test tests/Vitals.Core.Tests`
Expected: build FAILS (`TextFieldType`, `FieldTypeRegistry` not found).

- [ ] **Step 4: Implement the base class and helpers**

`src/Vitals.Core/Fields/FieldTypeBase.cs`:
```csharp
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Vitals.Core.Fields;

/// <summary>Base for field types with strongly typed settings.</summary>
public abstract class FieldTypeBase<TSettings> : IFieldType
    where TSettings : class, new()
{
    private static readonly JsonSerializerOptions SettingsOptions = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    public abstract string Key { get; }

    public abstract string DisplayName { get; }

    public abstract string Description { get; }

    public virtual bool IsSensitive => false;

    public virtual bool IsScalar => true;

    public Type SettingsType => typeof(TSettings);

    public IEnumerable<FieldError> ValidateSettings(JsonObject? settings, FieldPath path)
    {
        TSettings parsed;
        try
        {
            parsed = Parse(settings);
        }
        catch (JsonException ex)
        {
            return [new FieldError(path, $"Invalid settings: {ex.Message}")];
        }

        return ValidateParsedSettings(parsed, path);
    }

    public virtual JsonNode? Normalize(JsonNode? value, FieldDefinition definition) => value?.DeepClone();

    public abstract IEnumerable<FieldError> Validate(JsonNode? value, FieldDefinition definition, FieldPath path, IFieldValidationContext context);

    public abstract bool HasValue(JsonNode? value, FieldDefinition definition);

    public virtual IEnumerable<SearchText> GetSearchText(JsonNode? value, FieldDefinition definition) => [];

    public virtual IEnumerable<WatchedDate> GetWatchedDates(JsonNode? value, FieldDefinition definition) => [];

    public virtual IEnumerable<IndexTerm> GetIndexTerms(JsonNode? value, FieldDefinition definition) => [];

    protected virtual IEnumerable<FieldError> ValidateParsedSettings(TSettings settings, FieldPath path) => [];

    /// <summary>Settings for a definition; invalid settings fall back to defaults (they are reported on template save).</summary>
    protected TSettings SettingsOf(FieldDefinition definition)
    {
        try
        {
            return Parse(definition.Settings);
        }
        catch (JsonException)
        {
            return new TSettings();
        }
    }

    /// <summary>Trims a string value; blank becomes null; non-strings are cloned so validation can report them.</summary>
    protected static JsonNode? NormalizeString(JsonNode? value)
    {
        if (!JsonRead.IsString(value))
        {
            return value?.DeepClone();
        }

        var s = JsonRead.TrimmedString(value);
        return s is null ? null : JsonValue.Create(s);
    }

    protected static FieldError Error(FieldPath path, string message) => new(path, message);

    private static TSettings Parse(JsonObject? settings) =>
        settings is null ? new TSettings() : settings.Deserialize<TSettings>(SettingsOptions) ?? new TSettings();
}

public sealed class NoSettings
{
}
```

`src/Vitals.Core/Fields/ObjectValue.cs`:
```csharp
using System.Text.Json.Nodes;

namespace Vitals.Core.Fields;

/// <summary>Helpers for object-shaped values (contact, server, secret…). Every object value carries an "id".</summary>
internal static class ObjectValue
{
    public const string IdProperty = "id";

    /// <summary>
    /// Rebuilds an object keeping only known properties. Strings are trimmed (blank strings dropped).
    /// <paramref name="copyOther"/> copies non-string properties and returns true if it added content.
    /// Returns null when nothing meaningful remains. Non-object input is cloned so validation can report it.
    /// </summary>
    public static JsonNode? Normalize(
        JsonNode? value,
        IReadOnlyList<string> stringProperties,
        Func<JsonObject, JsonObject, bool>? copyOther = null)
    {
        if (value is null)
        {
            return null;
        }

        if (value is not JsonObject source)
        {
            return value.DeepClone();
        }

        var result = new JsonObject();
        var hasContent = false;
        foreach (var name in stringProperties)
        {
            var node = source[name];
            if (JsonRead.TrimmedString(node) is { } s)
            {
                result[name] = s;
                hasContent = true;
            }
            else if (node is not null && !JsonRead.IsString(node))
            {
                result[name] = node.DeepClone();
                hasContent = true;
            }
        }

        if (copyOther is not null && copyOther(source, result))
        {
            hasContent = true;
        }

        if (!hasContent)
        {
            return null;
        }

        result[IdProperty] = (JsonRead.Guid(source[IdProperty]) ?? Guid.NewGuid()).ToString();
        return result;
    }

    public static Guid? IdOf(JsonNode? value) => value is JsonObject o ? JsonRead.Guid(o[IdProperty]) : null;

    public static string? Str(JsonNode? value, string property) => value is JsonObject o ? JsonRead.String(o[property]) : null;

    public static IEnumerable<FieldError> WrongTypeErrors(JsonObject value, IEnumerable<string> stringProperties, FieldPath path)
    {
        foreach (var name in stringProperties)
        {
            if (value[name] is { } node && !JsonRead.IsString(node))
            {
                yield return new FieldError(path.Property(name), "Expected text.");
            }
        }
    }

    public static IEnumerable<SearchText> Short(JsonNode? value, params string[] properties)
    {
        foreach (var name in properties)
        {
            if (Str(value, name) is { Length: > 0 } s)
            {
                yield return new SearchText(s, SearchWeight.Short);
            }
        }
    }
}
```

`src/Vitals.Core/Fields/FieldTypeRegistry.cs`:
```csharp
using System.Diagnostics.CodeAnalysis;
using Vitals.Core.Fields.Types;

namespace Vitals.Core.Fields;

public sealed class FieldTypeRegistry
{
    private readonly Dictionary<string, IFieldType> _types = new(StringComparer.Ordinal);

    public IReadOnlyCollection<IFieldType> All => _types.Values;

    public static FieldTypeRegistry CreateDefault()
    {
        var registry = new FieldTypeRegistry();
        registry.Add(new TextFieldType());
        registry.Add(new NumberFieldType());
        registry.Add(new DateFieldType());
        registry.Add(new CheckboxFieldType());
        return registry;
    }

    public void Add(IFieldType type)
    {
        if (!_types.TryAdd(type.Key, type))
        {
            throw new InvalidOperationException($"A field type with key '{type.Key}' is already registered.");
        }
    }

    public bool TryGet(string key, [NotNullWhen(true)] out IFieldType? type) => _types.TryGetValue(key, out type);

    public IFieldType Get(string key) =>
        TryGet(key, out var type) ? type : throw new KeyNotFoundException($"Unknown field type '{key}'.");
}
```

- [ ] **Step 5: Implement the four simple types**

`src/Vitals.Core/Fields/Types/TextFieldType.cs`:
```csharp
using System.Text.Json.Nodes;

namespace Vitals.Core.Fields.Types;

public sealed class TextSettings
{
    public int? MaxLength { get; init; }

    public bool Multiline { get; init; }
}

public sealed class TextFieldType : FieldTypeBase<TextSettings>
{
    public const int DefaultMaxLength = 4000;
    public const int ShortTextLimit = 200;

    public override string Key => "text";

    public override string DisplayName => "Text";

    public override string Description => "Plain text, on one line or several.";

    public override JsonNode? Normalize(JsonNode? value, FieldDefinition definition) => NormalizeString(value);

    public override IEnumerable<FieldError> Validate(JsonNode? value, FieldDefinition definition, FieldPath path, IFieldValidationContext context)
    {
        if (value is null)
        {
            yield break;
        }

        var s = JsonRead.String(value);
        if (s is null)
        {
            yield return Error(path, "Expected text.");
            yield break;
        }

        var max = SettingsOf(definition).MaxLength ?? DefaultMaxLength;
        if (s.Length > max)
        {
            yield return Error(path, $"Must be {max} characters or fewer.");
        }
    }

    public override bool HasValue(JsonNode? value, FieldDefinition definition) => !string.IsNullOrWhiteSpace(JsonRead.String(value));

    public override IEnumerable<SearchText> GetSearchText(JsonNode? value, FieldDefinition definition)
    {
        if (JsonRead.String(value) is { Length: > 0 } s)
        {
            yield return new SearchText(s, s.Length <= ShortTextLimit ? SearchWeight.Short : SearchWeight.Long);
        }
    }

    protected override IEnumerable<FieldError> ValidateParsedSettings(TextSettings settings, FieldPath path)
    {
        if (settings.MaxLength is < 1)
        {
            yield return Error(path.Property("maxLength"), "Must be at least 1.");
        }
    }
}
```

`src/Vitals.Core/Fields/Types/NumberFieldType.cs`:
```csharp
using System.Globalization;
using System.Text.Json.Nodes;

namespace Vitals.Core.Fields.Types;

public sealed class NumberSettings
{
    public decimal? Min { get; init; }

    public decimal? Max { get; init; }
}

public sealed class NumberFieldType : FieldTypeBase<NumberSettings>
{
    public override string Key => "number";

    public override string DisplayName => "Number";

    public override string Description => "A whole or decimal number, with optional limits.";

    public override IEnumerable<FieldError> Validate(JsonNode? value, FieldDefinition definition, FieldPath path, IFieldValidationContext context)
    {
        if (value is null)
        {
            yield break;
        }

        if (JsonRead.Decimal(value) is not { } number)
        {
            yield return Error(path, "Expected a number.");
            yield break;
        }

        var settings = SettingsOf(definition);
        if (settings.Min is { } min && number < min)
        {
            yield return Error(path, $"Must be at least {min.ToString(CultureInfo.InvariantCulture)}.");
        }

        if (settings.Max is { } max && number > max)
        {
            yield return Error(path, $"Must be at most {max.ToString(CultureInfo.InvariantCulture)}.");
        }
    }

    public override bool HasValue(JsonNode? value, FieldDefinition definition) => JsonRead.Decimal(value) is not null;

    protected override IEnumerable<FieldError> ValidateParsedSettings(NumberSettings settings, FieldPath path)
    {
        if (settings is { Min: { } min, Max: { } max } && min > max)
        {
            yield return Error(path.Property("min"), "The minimum must not be greater than the maximum.");
        }
    }
}
```

`src/Vitals.Core/Fields/Types/DateFieldType.cs`:
```csharp
using System.Text.Json.Nodes;

namespace Vitals.Core.Fields.Types;

public sealed class DateSettings
{
    /// <summary>Watched dates appear on the dashboard and in reminders.</summary>
    public bool Watch { get; init; }
}

public sealed class DateFieldType : FieldTypeBase<DateSettings>
{
    public override string Key => "date";

    public override string DisplayName => "Date";

    public override string Description => "A calendar date. Watched dates appear on the dashboard and in reminders.";

    public override JsonNode? Normalize(JsonNode? value, FieldDefinition definition) => NormalizeString(value);

    public override IEnumerable<FieldError> Validate(JsonNode? value, FieldDefinition definition, FieldPath path, IFieldValidationContext context)
    {
        if (value is not null && !Validators.TryParseDate(JsonRead.String(value), out _))
        {
            yield return Error(path, Validators.DateMessage);
        }
    }

    public override bool HasValue(JsonNode? value, FieldDefinition definition) => Validators.TryParseDate(JsonRead.String(value), out _);

    public override IEnumerable<WatchedDate> GetWatchedDates(JsonNode? value, FieldDefinition definition)
    {
        if (SettingsOf(definition).Watch && Validators.TryParseDate(JsonRead.String(value), out var date))
        {
            yield return new WatchedDate(definition.Key, null, WatchKind.Date, definition.Label, date);
        }
    }
}
```

`src/Vitals.Core/Fields/Types/CheckboxFieldType.cs`:
```csharp
using System.Text.Json.Nodes;

namespace Vitals.Core.Fields.Types;

public sealed class CheckboxFieldType : FieldTypeBase<NoSettings>
{
    public override string Key => "checkbox";

    public override string DisplayName => "Checkbox";

    public override string Description => "A yes-or-no value.";

    public override IEnumerable<FieldError> Validate(JsonNode? value, FieldDefinition definition, FieldPath path, IFieldValidationContext context)
    {
        if (value is not null && !JsonRead.IsBoolean(value))
        {
            yield return Error(path, "Expected true or false.");
        }
    }

    public override bool HasValue(JsonNode? value, FieldDefinition definition) => JsonRead.IsBoolean(value);
}
```

- [ ] **Step 6: Run to verify pass**

Run: `dotnet test tests/Vitals.Core.Tests`
Expected: PASS (all tests, 0 failures).

- [ ] **Step 7: Commit**

```bash
git add -A
git commit -m "feat(core): field type base, registry, text/number/date/checkbox

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 5: Link, IP address and host name types

**Files:**
- Create: `src/Vitals.Core/Fields/Types/UrlFieldType.cs`, `IpAddressFieldType.cs`, `HostNameFieldType.cs`
- Modify: `src/Vitals.Core/Fields/FieldTypeRegistry.cs` (register the three types)
- Test: `tests/Vitals.Core.Tests/Fields/Types/NetworkTypesTests.cs`

- [ ] **Step 1: Write the failing tests**

```csharp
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
```

- [ ] **Step 2: Run to verify failure**

Run: `dotnet test tests/Vitals.Core.Tests --filter "FullyQualifiedName~UrlFieldType|FullyQualifiedName~IpAddressFieldType|FullyQualifiedName~HostNameFieldType"`
Expected: build FAILS (types not found).

- [ ] **Step 3: Implement**

`src/Vitals.Core/Fields/Types/UrlFieldType.cs`:
```csharp
using System.Text.Json.Nodes;

namespace Vitals.Core.Fields.Types;

/// <summary>Value: { id, url, label }. A plain string is accepted as the url.</summary>
public sealed class UrlFieldType : FieldTypeBase<NoSettings>
{
    private static readonly string[] Strings = ["url", "label"];

    public override string Key => "url";

    public override string DisplayName => "Link";

    public override string Description => "A web address with an optional label.";

    public override JsonNode? Normalize(JsonNode? value, FieldDefinition definition)
    {
        if (JsonRead.IsString(value))
        {
            value = new JsonObject { ["url"] = JsonRead.String(value) };
        }

        return ObjectValue.Normalize(value, Strings);
    }

    public override IEnumerable<FieldError> Validate(JsonNode? value, FieldDefinition definition, FieldPath path, IFieldValidationContext context)
    {
        if (value is null)
        {
            yield break;
        }

        if (value is not JsonObject link)
        {
            yield return Error(path, "Expected a link.");
            yield break;
        }

        foreach (var error in ObjectValue.WrongTypeErrors(link, Strings, path))
        {
            yield return error;
        }

        var url = JsonRead.String(link["url"]);
        if (url is null && JsonRead.String(link["label"]) is not null)
        {
            yield return Error(path.Property("url"), "Enter the address for this link.");
        }
        else if (url is not null && !Validators.IsHttpUrl(url))
        {
            yield return Error(path.Property("url"), Validators.HttpUrlMessage);
        }
    }

    public override bool HasValue(JsonNode? value, FieldDefinition definition) => !string.IsNullOrWhiteSpace(ObjectValue.Str(value, "url"));

    public override IEnumerable<SearchText> GetSearchText(JsonNode? value, FieldDefinition definition) => ObjectValue.Short(value, "label", "url");
}
```

`src/Vitals.Core/Fields/Types/IpAddressFieldType.cs`:
```csharp
using System.Text.Json.Nodes;

namespace Vitals.Core.Fields.Types;

public sealed class IpAddressFieldType : FieldTypeBase<NoSettings>
{
    public override string Key => "ipAddress";

    public override string DisplayName => "IP address";

    public override string Description => "An IPv4 or IPv6 address.";

    public override JsonNode? Normalize(JsonNode? value, FieldDefinition definition) => NormalizeString(value);

    public override IEnumerable<FieldError> Validate(JsonNode? value, FieldDefinition definition, FieldPath path, IFieldValidationContext context)
    {
        if (value is null)
        {
            yield break;
        }

        var s = JsonRead.String(value);
        if (s is null)
        {
            yield return Error(path, "Expected text.");
        }
        else if (!Validators.IsIpAddress(s))
        {
            yield return Error(path, Validators.IpAddressError(s));
        }
    }

    public override bool HasValue(JsonNode? value, FieldDefinition definition) => !string.IsNullOrWhiteSpace(JsonRead.String(value));

    public override IEnumerable<SearchText> GetSearchText(JsonNode? value, FieldDefinition definition)
    {
        if (JsonRead.String(value) is { Length: > 0 } s)
        {
            yield return new SearchText(s, SearchWeight.Short);
        }
    }

    public override IEnumerable<IndexTerm> GetIndexTerms(JsonNode? value, FieldDefinition definition)
    {
        if (JsonRead.String(value) is { Length: > 0 } s)
        {
            yield return IndexTerm.Of(IndexTermKind.Ip, s);
        }
    }
}
```

`src/Vitals.Core/Fields/Types/HostNameFieldType.cs`:
```csharp
using System.Text.Json.Nodes;

namespace Vitals.Core.Fields.Types;

public sealed class HostNameFieldType : FieldTypeBase<NoSettings>
{
    public override string Key => "hostName";

    public override string DisplayName => "Host name";

    public override string Description => "A server or DNS name, such as app01.corp.example.org.";

    public override JsonNode? Normalize(JsonNode? value, FieldDefinition definition) => NormalizeString(value);

    public override IEnumerable<FieldError> Validate(JsonNode? value, FieldDefinition definition, FieldPath path, IFieldValidationContext context)
    {
        if (value is null)
        {
            yield break;
        }

        var s = JsonRead.String(value);
        if (s is null)
        {
            yield return Error(path, "Expected text.");
        }
        else if (!Validators.IsHostName(s))
        {
            yield return Error(path, $"{s} is not a valid host name.");
        }
    }

    public override bool HasValue(JsonNode? value, FieldDefinition definition) => !string.IsNullOrWhiteSpace(JsonRead.String(value));

    public override IEnumerable<SearchText> GetSearchText(JsonNode? value, FieldDefinition definition)
    {
        if (JsonRead.String(value) is { Length: > 0 } s)
        {
            yield return new SearchText(s, SearchWeight.Short);
        }
    }

    public override IEnumerable<IndexTerm> GetIndexTerms(JsonNode? value, FieldDefinition definition)
    {
        if (JsonRead.String(value) is { Length: > 0 } s)
        {
            yield return IndexTerm.Of(IndexTermKind.Host, s);
        }
    }
}
```

- [ ] **Step 4: Register the types.** In `FieldTypeRegistry.CreateDefault()`, add these lines immediately before `return registry;`:

```csharp
        registry.Add(new UrlFieldType());
        registry.Add(new IpAddressFieldType());
        registry.Add(new HostNameFieldType());
```

- [ ] **Step 5: Run to verify pass**

Run: `dotnet test tests/Vitals.Core.Tests`
Expected: PASS.

- [ ] **Step 6: Commit**

```bash
git add -A
git commit -m "feat(core): link, IP address and host name field types

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 6: Rich text and the sanitizer

**Files:**
- Modify: `src/Vitals.Core/Vitals.Core.csproj` (add HtmlSanitizer)
- Create: `src/Vitals.Core/RichText/RichTextSanitizer.cs`, `src/Vitals.Core/Fields/Types/RichTextFieldType.cs`
- Modify: `src/Vitals.Core/Fields/FieldTypeRegistry.cs`
- Test: `tests/Vitals.Core.Tests/RichText/RichTextSanitizerTests.cs`, `tests/Vitals.Core.Tests/Fields/Types/RichTextFieldTypeTests.cs`

- [ ] **Step 1: Add the package.** Replace `src/Vitals.Core/Vitals.Core.csproj` with:

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <ItemGroup>
    <PackageReference Include="HtmlSanitizer" />
  </ItemGroup>
  <ItemGroup>
    <InternalsVisibleTo Include="Vitals.Core.Tests" />
  </ItemGroup>
</Project>
```

- [ ] **Step 2: Write the failing tests**

`tests/Vitals.Core.Tests/RichText/RichTextSanitizerTests.cs`:
```csharp
using Vitals.Core.RichText;

namespace Vitals.Core.Tests.RichText;

public class RichTextSanitizerTests
{
    [Fact]
    public void Removes_scripts()
    {
        var html = RichTextSanitizer.Sanitize("<p>Hi</p><script>alert(1)</script>");
        Assert.DoesNotContain("<script", html, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("<p>Hi</p>", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Removes_event_handlers()
    {
        Assert.Equal("<p>Hi</p>", RichTextSanitizer.Sanitize("<p onclick=\"steal()\">Hi</p>"));
    }

    [Fact]
    public void Removes_javascript_links_but_keeps_https_links()
    {
        Assert.DoesNotContain("javascript:", RichTextSanitizer.Sanitize("<a href=\"javascript:alert(1)\">x</a>"), StringComparison.OrdinalIgnoreCase);
        Assert.Contains("href=\"https://example.org\"", RichTextSanitizer.Sanitize("<a href=\"https://example.org\">x</a>"), StringComparison.Ordinal);
    }

    [Fact]
    public void Unwraps_disallowed_containers_and_keeps_their_text()
    {
        Assert.Equal("<p>Hi</p>", RichTextSanitizer.Sanitize("<div><p>Hi</p></div>"));
    }

    [Fact]
    public void Images_may_only_point_at_attachments()
    {
        var id = Guid.NewGuid();
        Assert.DoesNotContain("evil.example", RichTextSanitizer.Sanitize("<img src=\"https://evil.example/x.png\">"), StringComparison.Ordinal);
        Assert.Contains($"src=\"attachment:{id}\"", RichTextSanitizer.Sanitize($"<img src=\"attachment:{id}\">"), StringComparison.Ordinal);
    }

    [Fact]
    public void Plain_text_separates_blocks_and_collapses_whitespace()
    {
        var text = RichTextSanitizer.ToPlainText("<p>Re-apply <strong>RIV-HR-SFTP</strong></p><p>then   test</p>");
        Assert.Equal("Re-apply RIV-HR-SFTP then test", text);
    }
}
```

`tests/Vitals.Core.Tests/Fields/Types/RichTextFieldTypeTests.cs`:
```csharp
using Vitals.Core.Fields;
using Vitals.Core.Fields.Types;
using Vitals.Core.Tests.Support;

namespace Vitals.Core.Tests.Fields.Types;

public class RichTextFieldTypeTests
{
    private readonly RichTextFieldType _type = new();

    [Fact]
    public void Normalize_sanitizes()
    {
        var value = _type.Normalize(F.J("\"<p onclick=\\\"x()\\\">Hi</p>\""), F.Def("richText"));
        Assert.Equal("<p>Hi</p>", value!.GetValue<string>());
    }

    [Fact]
    public void Empty_markup_is_no_value()
    {
        Assert.Null(_type.Normalize(F.J("\"<p> </p>\""), F.Def("richText")));
    }

    [Fact]
    public void Search_text_is_plain_and_long()
    {
        var text = Assert.Single(_type.GetSearchText(F.J("\"<p>Northwind hosts the application.</p>\""), F.Def("richText")));
        Assert.Equal(new SearchText("Northwind hosts the application.", SearchWeight.Long), text);
    }

    [Fact]
    public void Non_text_is_rejected()
    {
        Assert.Equal("Expected formatted text.", Assert.Single(_type.Validate(F.J("5"), F.Def("richText"), F.P, FakeContext.Default)).Message);
    }
}
```

- [ ] **Step 3: Run to verify failure**

Run: `dotnet test tests/Vitals.Core.Tests --filter "FullyQualifiedName~RichText"`
Expected: build FAILS (`RichTextSanitizer` not found).

- [ ] **Step 4: Implement the sanitizer**

`src/Vitals.Core/RichText/RichTextSanitizer.cs`:
```csharp
using System.Text;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using Ganss.Xss;

namespace Vitals.Core.RichText;

/// <summary>
/// Rich text is stored as a restricted HTML subset (spec 4.4). Everything else is removed on save.
/// Images may only reference VITALS attachments ("attachment:{id}").
/// </summary>
public static partial class RichTextSanitizer
{
    public const string AttachmentScheme = "attachment";

    private static readonly string[] Tags =
        ["p", "h3", "h4", "strong", "em", "code", "pre", "ul", "ol", "li", "a", "blockquote", "table", "thead", "tbody", "tr", "th", "td", "br", "img"];

    private static readonly HtmlSanitizer Sanitizer = Create();

    public static IReadOnlyList<string> AllowedTags => Tags;

    public static string Sanitize(string html) => Sanitizer.Sanitize(html).Trim();

    public static string ToPlainText(string html)
    {
        var document = new HtmlParser().ParseDocument(html);
        var builder = new StringBuilder();
        if (document.Body is not null)
        {
            Collect(document.Body, builder);
        }

        return Whitespace().Replace(builder.ToString(), " ").Trim();
    }

    public static bool HasImage(string html) => new HtmlParser().ParseDocument(html).QuerySelector("img[src]") is not null;

    private static HtmlSanitizer Create()
    {
        var sanitizer = new HtmlSanitizer { KeepChildNodes = true };
        sanitizer.AllowedTags.Clear();
        foreach (var tag in Tags)
        {
            sanitizer.AllowedTags.Add(tag);
        }

        sanitizer.AllowedAttributes.Clear();
        sanitizer.AllowedAttributes.Add("href");
        sanitizer.AllowedAttributes.Add("src");
        sanitizer.AllowedAttributes.Add("alt");
        sanitizer.AllowedSchemes.Clear();
        sanitizer.AllowedSchemes.Add("http");
        sanitizer.AllowedSchemes.Add("https");
        sanitizer.AllowedSchemes.Add("mailto");
        sanitizer.AllowedSchemes.Add(AttachmentScheme);
        sanitizer.AllowedCssProperties.Clear();
        sanitizer.AllowedAtRules.Clear();
        sanitizer.FilterUrl += (_, e) =>
        {
            if (string.Equals(e.Tag.NodeName, "IMG", StringComparison.OrdinalIgnoreCase)
                && !e.OriginalUrl.StartsWith(AttachmentScheme + ":", StringComparison.OrdinalIgnoreCase))
            {
                e.SanitizedUrl = null;
            }
        };
        return sanitizer;
    }

    private static void Collect(INode node, StringBuilder builder)
    {
        if (node is IText text)
        {
            builder.Append(text.Data).Append(' ');
        }

        foreach (var child in node.ChildNodes)
        {
            Collect(child, builder);
        }
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
```

> Note for the implementer: if the installed HtmlSanitizer version exposes `FilterUrlEventArgs` differently, keep the behaviour of the code above: an `<img>` whose `src` is not `attachment:` loses its `src`. The `Images_may_only_point_at_attachments` test checks that behaviour.

- [ ] **Step 5: Implement the type**

`src/Vitals.Core/Fields/Types/RichTextFieldType.cs`:
```csharp
using System.Text.Json.Nodes;
using Vitals.Core.RichText;

namespace Vitals.Core.Fields.Types;

public sealed class RichTextFieldType : FieldTypeBase<NoSettings>
{
    public const int MaxLength = 200_000;

    public override string Key => "richText";

    public override string DisplayName => "Rich text";

    public override string Description => "Formatted notes and procedures with headings, lists, links, code and tables.";

    public override bool IsScalar => false;

    public override JsonNode? Normalize(JsonNode? value, FieldDefinition definition)
    {
        if (!JsonRead.IsString(value))
        {
            return value?.DeepClone();
        }

        var html = RichTextSanitizer.Sanitize(JsonRead.String(value)!);
        var empty = RichTextSanitizer.ToPlainText(html).Length == 0 && !RichTextSanitizer.HasImage(html);
        return empty ? null : JsonValue.Create(html);
    }

    public override IEnumerable<FieldError> Validate(JsonNode? value, FieldDefinition definition, FieldPath path, IFieldValidationContext context)
    {
        if (value is null)
        {
            yield break;
        }

        var html = JsonRead.String(value);
        if (html is null)
        {
            yield return Error(path, "Expected formatted text.");
        }
        else if (html.Length > MaxLength)
        {
            yield return Error(path, "This text is too long.");
        }
    }

    public override bool HasValue(JsonNode? value, FieldDefinition definition) => JsonRead.String(value) is { Length: > 0 };

    public override IEnumerable<SearchText> GetSearchText(JsonNode? value, FieldDefinition definition)
    {
        if (JsonRead.String(value) is { Length: > 0 } html && RichTextSanitizer.ToPlainText(html) is { Length: > 0 } text)
        {
            yield return new SearchText(text, SearchWeight.Long);
        }
    }
}
```

- [ ] **Step 6: Register the type.** In `CreateDefault()` before `return registry;` add `registry.Add(new RichTextFieldType());`

- [ ] **Step 7: Run to verify pass**

Run: `dotnet test tests/Vitals.Core.Tests`
Expected: PASS.

- [ ] **Step 8: Commit**

```bash
git add -A
git commit -m "feat(core): rich text field type with allowlist sanitizer

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 7: Contact and server types

**Files:**
- Create: `src/Vitals.Core/Fields/Types/ContactFieldType.cs`, `ServerFieldType.cs`
- Modify: `src/Vitals.Core/Fields/FieldTypeRegistry.cs`
- Test: `tests/Vitals.Core.Tests/Fields/Types/ContactAndServerTests.cs`

- [ ] **Step 1: Write the failing tests**

```csharp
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
    public void Index_terms_cover_host_ips_and_environment()
    {
        var value = _type.Normalize(F.J("""{"host":"HRAPP-P01.corp.riverton.gov","ips":["10.20.4.11"],"environment":"Production"}"""), F.Def("server"));
        var terms = _type.GetIndexTerms(value, F.Def("server")).ToList();
        Assert.Contains(IndexTerm.Of(IndexTermKind.Host, "hrapp-p01.corp.riverton.gov"), terms);
        Assert.Contains(IndexTerm.Of(IndexTermKind.Ip, "10.20.4.11"), terms);
        Assert.Contains(IndexTerm.Of(IndexTermKind.Environment, "production"), terms);
    }
}
```

- [ ] **Step 2: Run to verify failure**

Run: `dotnet test tests/Vitals.Core.Tests --filter "FullyQualifiedName~ContactFieldType|FullyQualifiedName~ServerFieldType"`
Expected: build FAILS.

- [ ] **Step 3: Implement**

`src/Vitals.Core/Fields/Types/ContactFieldType.cs`:
```csharp
using System.Text.Json.Nodes;

namespace Vitals.Core.Fields.Types;

/// <summary>Value: { id, name, role, phone, email, directoryUrl, isInternal }. Missing isInternal means external.</summary>
public sealed class ContactFieldType : FieldTypeBase<NoSettings>
{
    private static readonly string[] Strings = ["name", "role", "phone", "email", "directoryUrl"];

    public override string Key => "contact";

    public override string DisplayName => "Contact";

    public override string Description => "A person or team with role, phone, email, directory link and whether they are internal.";

    public override bool IsScalar => false;

    public override JsonNode? Normalize(JsonNode? value, FieldDefinition definition) =>
        ObjectValue.Normalize(value, Strings, static (source, result) =>
        {
            if (source["isInternal"] is { } flag)
            {
                result["isInternal"] = flag.DeepClone();
            }

            return false;
        });

    public override IEnumerable<FieldError> Validate(JsonNode? value, FieldDefinition definition, FieldPath path, IFieldValidationContext context)
    {
        if (value is null)
        {
            yield break;
        }

        if (value is not JsonObject contact)
        {
            yield return Error(path, "Expected a contact.");
            yield break;
        }

        foreach (var error in ObjectValue.WrongTypeErrors(contact, Strings, path))
        {
            yield return error;
        }

        if (JsonRead.String(contact["name"]) is null)
        {
            yield return Error(path.Property("name"), "Enter a name for this contact.");
        }

        if (JsonRead.String(contact["email"]) is { } email && !Validators.IsEmail(email))
        {
            yield return Error(path.Property("email"), "Enter a valid email address.");
        }

        if (JsonRead.String(contact["directoryUrl"]) is { } url && !Validators.IsHttpUrl(url))
        {
            yield return Error(path.Property("directoryUrl"), Validators.HttpUrlMessage);
        }

        if (contact["isInternal"] is { } flag && !JsonRead.IsBoolean(flag))
        {
            yield return Error(path.Property("isInternal"), "Expected true or false.");
        }
    }

    public override bool HasValue(JsonNode? value, FieldDefinition definition) => !string.IsNullOrWhiteSpace(ObjectValue.Str(value, "name"));

    public override IEnumerable<SearchText> GetSearchText(JsonNode? value, FieldDefinition definition) => ObjectValue.Short(value, "name", "role", "email");
}
```

`src/Vitals.Core/Fields/Types/ServerFieldType.cs`:
```csharp
using System.Text.Json.Nodes;

namespace Vitals.Core.Fields.Types;

/// <summary>Value: { id, host, ips[], role, environment, url, notes }.</summary>
public sealed class ServerFieldType : FieldTypeBase<NoSettings>
{
    private static readonly string[] Strings = ["host", "role", "environment", "url", "notes"];
    private static readonly char[] IpSeparators = [',', ' ', ';', '\n', '\r', '\t'];

    public override string Key => "server";

    public override string DisplayName => "Server";

    public override string Description => "A host with its IP addresses, role, environment, URL and notes.";

    public override bool IsScalar => false;

    public override JsonNode? Normalize(JsonNode? value, FieldDefinition definition) =>
        ObjectValue.Normalize(value, Strings, static (source, result) =>
        {
            var ips = source["ips"];
            if (ips is null)
            {
                return false;
            }

            JsonArray list;
            if (JsonRead.IsString(ips))
            {
                list = new JsonArray(JsonRead.String(ips)!
                    .Split(IpSeparators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .Select(ip => (JsonNode?)JsonValue.Create(ip))
                    .ToArray());
            }
            else if (ips is JsonArray array)
            {
                list = new JsonArray(array
                    .Select(item => JsonRead.IsString(item) ? JsonRead.TrimmedString(item) is { } s ? JsonValue.Create(s) : null : item?.DeepClone())
                    .Where(item => item is not null)
                    .ToArray());
            }
            else
            {
                result["ips"] = ips.DeepClone();
                return true;
            }

            if (list.Count == 0)
            {
                return false;
            }

            result["ips"] = list;
            return true;
        });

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

        foreach (var error in ObjectValue.WrongTypeErrors(server, Strings, path))
        {
            yield return error;
        }

        var host = JsonRead.String(server["host"]);
        if (host is null)
        {
            yield return Error(path.Property("host"), "Enter a host name.");
        }
        else if (!Validators.IsHostName(host))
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

        foreach (var ip in Ips(value))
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

        foreach (var ip in Ips(value))
        {
            yield return IndexTerm.Of(IndexTermKind.Ip, ip);
        }

        if (ObjectValue.Str(value, "environment") is { Length: > 0 } environment)
        {
            yield return IndexTerm.Of(IndexTermKind.Environment, environment);
        }
    }

    private static IEnumerable<string> Ips(JsonNode? value) =>
        value is JsonObject { } server && server["ips"] is JsonArray ips
            ? ips.Select(JsonRead.String).OfType<string>()
            : [];
}
```

- [ ] **Step 4: Register.** In `CreateDefault()` add `registry.Add(new ContactFieldType());` and `registry.Add(new ServerFieldType());` before `return registry;`.

- [ ] **Step 5: Run to verify pass**

Run: `dotnet test tests/Vitals.Core.Tests`
Expected: PASS.

- [ ] **Step 6: Commit**

```bash
git add -A
git commit -m "feat(core): contact and server field types

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 8: Secret and certificate types

**Files:**
- Create: `src/Vitals.Core/Fields/Types/SecretFieldType.cs`, `CertificateFieldType.cs`
- Modify: `src/Vitals.Core/Fields/FieldTypeRegistry.cs`
- Test: `tests/Vitals.Core.Tests/Fields/Types/SecretAndCertificateTests.cs`

- [ ] **Step 1: Write the failing tests**

```csharp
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
```

- [ ] **Step 2: Run to verify failure**

Run: `dotnet test tests/Vitals.Core.Tests --filter "FullyQualifiedName~SecretFieldType|FullyQualifiedName~CertificateFieldType"`
Expected: build FAILS.

- [ ] **Step 3: Implement**

`src/Vitals.Core/Fields/Types/SecretFieldType.cs`:
```csharp
using System.Text.Json.Nodes;

namespace Vitals.Core.Fields.Types;

/// <summary>
/// Value: { id, name, usedBy, location, owner, expiresOn }. The secret itself is never in the document;
/// stored values live in the encrypted SecretValues table, and hasStoredValue exists only in read models.
/// </summary>
public sealed class SecretFieldType : FieldTypeBase<NoSettings>
{
    private static readonly string[] Strings = ["name", "usedBy", "location", "owner", "expiresOn"];

    public override string Key => "secret";

    public override string DisplayName => "Secret";

    public override string Description => "A password, key or token: where it is used, where it lives and when it expires.";

    public override bool IsSensitive => true;

    public override bool IsScalar => false;

    public override JsonNode? Normalize(JsonNode? value, FieldDefinition definition) => ObjectValue.Normalize(value, Strings);

    public override IEnumerable<FieldError> Validate(JsonNode? value, FieldDefinition definition, FieldPath path, IFieldValidationContext context)
    {
        if (value is null)
        {
            yield break;
        }

        if (value is not JsonObject secret)
        {
            yield return Error(path, "Expected a secret.");
            yield break;
        }

        foreach (var error in ObjectValue.WrongTypeErrors(secret, Strings, path))
        {
            yield return error;
        }

        if (JsonRead.String(secret["name"]) is null)
        {
            yield return Error(path.Property("name"), "Enter a name for this secret.");
        }

        if (JsonRead.String(secret["expiresOn"]) is { } expires && !Validators.TryParseDate(expires, out _))
        {
            yield return Error(path.Property("expiresOn"), Validators.DateMessage);
        }
    }

    public override bool HasValue(JsonNode? value, FieldDefinition definition) => !string.IsNullOrWhiteSpace(ObjectValue.Str(value, "name"));

    public override IEnumerable<SearchText> GetSearchText(JsonNode? value, FieldDefinition definition) => ObjectValue.Short(value, "name", "usedBy", "location");

    public override IEnumerable<WatchedDate> GetWatchedDates(JsonNode? value, FieldDefinition definition)
    {
        if (Validators.TryParseDate(ObjectValue.Str(value, "expiresOn"), out var date))
        {
            yield return new WatchedDate(definition.Key, ObjectValue.IdOf(value), WatchKind.Secret, ObjectValue.Str(value, "name") ?? definition.Label, date);
        }
    }
}
```

`src/Vitals.Core/Fields/Types/CertificateFieldType.cs`:
```csharp
using System.Text.Json.Nodes;

namespace Vitals.Core.Fields.Types;

/// <summary>Value: { id, subject, issuer, thumbprint, expiresOn, installedOn, renewalNotes }.</summary>
public sealed class CertificateFieldType : FieldTypeBase<NoSettings>
{
    private static readonly string[] Strings = ["subject", "issuer", "thumbprint", "expiresOn", "installedOn", "renewalNotes"];

    public override string Key => "certificate";

    public override string DisplayName => "Certificate";

    public override string Description => "A TLS or signing certificate: subject, issuer, thumbprint, where it is installed and when it expires.";

    public override bool IsScalar => false;

    public override JsonNode? Normalize(JsonNode? value, FieldDefinition definition) => ObjectValue.Normalize(value, Strings);

    public override IEnumerable<FieldError> Validate(JsonNode? value, FieldDefinition definition, FieldPath path, IFieldValidationContext context)
    {
        if (value is null)
        {
            yield break;
        }

        if (value is not JsonObject certificate)
        {
            yield return Error(path, "Expected a certificate.");
            yield break;
        }

        foreach (var error in ObjectValue.WrongTypeErrors(certificate, Strings, path))
        {
            yield return error;
        }

        if (JsonRead.String(certificate["subject"]) is null)
        {
            yield return Error(path.Property("subject"), "Enter the certificate subject.");
        }

        var expires = JsonRead.String(certificate["expiresOn"]);
        if (expires is null)
        {
            yield return Error(path.Property("expiresOn"), "Enter the expiry date.");
        }
        else if (!Validators.TryParseDate(expires, out _))
        {
            yield return Error(path.Property("expiresOn"), Validators.DateMessage);
        }
    }

    public override bool HasValue(JsonNode? value, FieldDefinition definition) => !string.IsNullOrWhiteSpace(ObjectValue.Str(value, "subject"));

    public override IEnumerable<SearchText> GetSearchText(JsonNode? value, FieldDefinition definition)
    {
        foreach (var text in ObjectValue.Short(value, "subject", "issuer", "thumbprint", "installedOn"))
        {
            yield return text;
        }

        if (ObjectValue.Str(value, "renewalNotes") is { Length: > 0 } notes)
        {
            yield return new SearchText(notes, SearchWeight.Long);
        }
    }

    public override IEnumerable<WatchedDate> GetWatchedDates(JsonNode? value, FieldDefinition definition)
    {
        if (Validators.TryParseDate(ObjectValue.Str(value, "expiresOn"), out var date))
        {
            yield return new WatchedDate(definition.Key, ObjectValue.IdOf(value), WatchKind.Certificate, ObjectValue.Str(value, "subject") ?? definition.Label, date);
        }
    }

    public override IEnumerable<IndexTerm> GetIndexTerms(JsonNode? value, FieldDefinition definition)
    {
        if (ObjectValue.Str(value, "installedOn") is { Length: > 0 } host && Validators.IsHostName(host))
        {
            yield return IndexTerm.Of(IndexTermKind.Host, host);
        }
    }
}
```

- [ ] **Step 4: Register.** Add `registry.Add(new SecretFieldType());` and `registry.Add(new CertificateFieldType());` before `return registry;`.

- [ ] **Step 5: Run to verify pass**

Run: `dotnet test tests/Vitals.Core.Tests`
Expected: PASS.

- [ ] **Step 6: Commit**

```bash
git add -A
git commit -m "feat(core): secret and certificate field types with watched expiry

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 9: Attachment, record link and external reference types

**Files:**
- Create: `src/Vitals.Core/Fields/Types/AttachmentFieldType.cs`, `RecordLinkFieldType.cs`, `ExternalReferenceFieldType.cs`
- Modify: `src/Vitals.Core/Fields/FieldTypeRegistry.cs`
- Test: `tests/Vitals.Core.Tests/Fields/Types/ReferenceTypesTests.cs`

- [ ] **Step 1: Write the failing tests**

```csharp
using System.Text.Json.Nodes;
using Vitals.Core.Fields;
using Vitals.Core.Fields.Types;
using Vitals.Core.Tests.Support;

namespace Vitals.Core.Tests.Fields.Types;

public class AttachmentFieldTypeTests
{
    private readonly AttachmentFieldType _type = new();

    [Fact]
    public void Attachments_must_belong_to_the_record()
    {
        var mine = Guid.NewGuid();
        var other = Guid.NewGuid();
        var context = FakeContext.Default;
        context.Attachments.Add(mine);
        var value = _type.Normalize(F.J($$"""{"attachmentIds":["{{mine}}","{{other}}","{{mine}}"]}"""), F.Def("attachment"));
        Assert.Equal(2, value!["attachmentIds"]!.AsArray().Count);
        var error = Assert.Single(_type.Validate(value, F.Def("attachment"), F.P, context));
        Assert.Equal("values.f.attachmentIds[1]", error.Path);
    }

    [Fact]
    public void No_attachments_is_no_value()
    {
        Assert.Null(_type.Normalize(F.J("""{"attachmentIds":[]}"""), F.Def("attachment")));
    }
}

public class RecordLinkFieldTypeTests
{
    private readonly RecordLinkFieldType _type = new();

    [Fact]
    public void Linked_record_must_exist()
    {
        var value = _type.Normalize(F.J($$"""{"recordId":"{{Guid.NewGuid()}}"}"""), F.Def("recordLink"));
        var error = Assert.Single(_type.Validate(value, F.Def("recordLink"), F.P, FakeContext.Default));
        Assert.Equal("values.f.recordId", error.Path);
        Assert.Equal("The linked system or component no longer exists.", error.Message);
    }

    [Fact]
    public void Link_type_must_be_known()
    {
        var target = Guid.NewGuid();
        var context = FakeContext.Default;
        context.Records.Add(target);
        var value = _type.Normalize(F.J($$"""{"recordId":"{{target}}","linkType":"haunts"}"""), F.Def("recordLink"));
        Assert.Equal("values.f.linkType", Assert.Single(_type.Validate(value, F.Def("recordLink"), F.P, context)).Path);
    }
}

public class ExternalReferenceFieldTypeTests
{
    private readonly ExternalReferenceFieldType _type = new();
    private readonly FieldDefinition _ci = F.Def("externalReference", """{"source":"ServiceNow CI"}""", key: "serviceNowCi");

    [Fact]
    public void Source_is_filled_from_settings_and_does_not_count_as_a_value()
    {
        Assert.Null(_type.Normalize(F.J("""{"source":"ServiceNow CI"}"""), _ci));
        var value = Assert.IsType<JsonObject>(_type.Normalize(F.J("""{"externalId":"CI0004127","name":"Harbor HR Production"}"""), _ci));
        Assert.Equal("ServiceNow CI", value["source"]!.GetValue<string>());
        Assert.True(_type.HasValue(value, _ci));
    }

    [Fact]
    public void Id_is_required_once_name_or_url_is_filled()
    {
        var value = _type.Normalize(F.J("""{"name":"Harbor HR Production"}"""), _ci);
        var error = Assert.Single(_type.Validate(value, _ci, F.P, FakeContext.Default));
        Assert.Equal("values.f.externalId", error.Path);
    }

    [Fact]
    public void External_id_is_indexed()
    {
        var value = _type.Normalize(F.J("""{"externalId":"CI0004127"}"""), _ci);
        Assert.Equal(IndexTerm.Of(IndexTermKind.ExternalId, "CI0004127"), Assert.Single(_type.GetIndexTerms(value, _ci)));
    }
}
```

- [ ] **Step 2: Run to verify failure**

Run: `dotnet test tests/Vitals.Core.Tests --filter "FullyQualifiedName~AttachmentFieldType|FullyQualifiedName~RecordLinkFieldType|FullyQualifiedName~ExternalReferenceFieldType"`
Expected: build FAILS.

- [ ] **Step 3: Implement**

`src/Vitals.Core/Fields/Types/AttachmentFieldType.cs`:
```csharp
using System.Text.Json.Nodes;

namespace Vitals.Core.Fields.Types;

/// <summary>Value: { attachmentIds: [guid…] }. Files themselves live in the Attachments table and on disk.</summary>
public sealed class AttachmentFieldType : FieldTypeBase<NoSettings>
{
    public override string Key => "attachment";

    public override string DisplayName => "Attachment";

    public override string Description => "Files such as diagrams, PDFs and images. Images show inline.";

    public override bool IsScalar => false;

    public override JsonNode? Normalize(JsonNode? value, FieldDefinition definition)
    {
        if (value is not JsonObject source || source["attachmentIds"] is not JsonArray ids)
        {
            return value?.DeepClone();
        }

        var distinct = ids.Select(JsonRead.TrimmedString).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (distinct.Count == 0)
        {
            return null;
        }

        return new JsonObject
        {
            ["attachmentIds"] = new JsonArray(distinct.Select(id => (JsonNode?)JsonValue.Create(id)).ToArray()),
        };
    }

    public override IEnumerable<FieldError> Validate(JsonNode? value, FieldDefinition definition, FieldPath path, IFieldValidationContext context)
    {
        if (value is null)
        {
            yield break;
        }

        if (value is not JsonObject attachment || attachment["attachmentIds"] is not JsonArray ids)
        {
            yield return Error(path, "Expected a list of attachments.");
            yield break;
        }

        for (var i = 0; i < ids.Count; i++)
        {
            var itemPath = path.Property("attachmentIds").Index(i);
            if (JsonRead.Guid(ids[i]) is not { } id)
            {
                yield return Error(itemPath, "Expected an attachment id.");
            }
            else if (!context.IsRecordAttachment(id))
            {
                yield return Error(itemPath, "This attachment does not belong to this record.");
            }
        }
    }

    public override bool HasValue(JsonNode? value, FieldDefinition definition) =>
        value is JsonObject attachment && attachment["attachmentIds"] is JsonArray { Count: > 0 };
}
```

`src/Vitals.Core/Fields/Types/RecordLinkFieldType.cs`:
```csharp
using System.Text.Json.Nodes;

namespace Vitals.Core.Fields.Types;

/// <summary>
/// Value: { id, recordId, linkType }. A one-way reference inside a record's own content.
/// System-to-system relationships shown on both records use the RecordLinks table instead.
/// </summary>
public sealed class RecordLinkFieldType : FieldTypeBase<NoSettings>
{
    private static readonly string[] Strings = ["recordId", "linkType"];

    public override string Key => "recordLink";

    public override string DisplayName => "Link to a system";

    public override string Description => "A reference to another system or component in VITALS.";

    public override bool IsScalar => false;

    public override JsonNode? Normalize(JsonNode? value, FieldDefinition definition) => ObjectValue.Normalize(value, Strings);

    public override IEnumerable<FieldError> Validate(JsonNode? value, FieldDefinition definition, FieldPath path, IFieldValidationContext context)
    {
        if (value is null)
        {
            yield break;
        }

        if (value is not JsonObject link)
        {
            yield return Error(path, "Expected a link to a system.");
            yield break;
        }

        if (JsonRead.Guid(link["recordId"]) is not { } recordId)
        {
            yield return Error(path.Property("recordId"), "Choose a system or component.");
        }
        else if (!context.RecordExists(recordId))
        {
            yield return Error(path.Property("recordId"), "The linked system or component no longer exists.");
        }

        if (JsonRead.String(link["linkType"]) is { } linkType && !context.IsKnownLinkType(linkType))
        {
            yield return Error(path.Property("linkType"), $"{linkType} is not a known link type.");
        }
    }

    public override bool HasValue(JsonNode? value, FieldDefinition definition) =>
        value is JsonObject link && JsonRead.Guid(link["recordId"]) is not null;
}
```

`src/Vitals.Core/Fields/Types/ExternalReferenceFieldType.cs`:
```csharp
using System.Text.Json.Nodes;

namespace Vitals.Core.Fields.Types;

public sealed class ExternalReferenceSettings
{
    /// <summary>Name of the other system, for example "ServiceNow CI". Prefills the value's source.</summary>
    public string? Source { get; init; }
}

/// <summary>Value: { id, source, externalId, name, url }. Used for ServiceNow CIs and similar IDs.</summary>
public sealed class ExternalReferenceFieldType : FieldTypeBase<ExternalReferenceSettings>
{
    private static readonly string[] Strings = ["source", "externalId", "name", "url"];

    public override string Key => "externalReference";

    public override string DisplayName => "External reference";

    public override string Description => "An ID in another system, such as a ServiceNow configuration item.";

    public override JsonNode? Normalize(JsonNode? value, FieldDefinition definition)
    {
        var normalized = ObjectValue.Normalize(value, Strings);
        if (normalized is not JsonObject reference)
        {
            return normalized;
        }

        if (reference["externalId"] is null && reference["name"] is null && reference["url"] is null)
        {
            return null;
        }

        if (reference["source"] is null && SettingsOf(definition).Source is { Length: > 0 } source)
        {
            reference["source"] = source;
        }

        return reference;
    }

    public override IEnumerable<FieldError> Validate(JsonNode? value, FieldDefinition definition, FieldPath path, IFieldValidationContext context)
    {
        if (value is null)
        {
            yield break;
        }

        if (value is not JsonObject reference)
        {
            yield return Error(path, "Expected an external reference.");
            yield break;
        }

        foreach (var error in ObjectValue.WrongTypeErrors(reference, Strings, path))
        {
            yield return error;
        }

        if (JsonRead.String(reference["externalId"]) is null)
        {
            yield return Error(path.Property("externalId"), "Enter the ID.");
        }

        if (JsonRead.String(reference["url"]) is { } url && !Validators.IsHttpUrl(url))
        {
            yield return Error(path.Property("url"), Validators.HttpUrlMessage);
        }
    }

    public override bool HasValue(JsonNode? value, FieldDefinition definition) => !string.IsNullOrWhiteSpace(ObjectValue.Str(value, "externalId"));

    public override IEnumerable<SearchText> GetSearchText(JsonNode? value, FieldDefinition definition) => ObjectValue.Short(value, "source", "externalId", "name");

    public override IEnumerable<IndexTerm> GetIndexTerms(JsonNode? value, FieldDefinition definition)
    {
        if (ObjectValue.Str(value, "externalId") is { Length: > 0 } id)
        {
            yield return IndexTerm.Of(IndexTermKind.ExternalId, id);
        }
    }
}
```

Note: after normalization a non-null reference always has `externalId`, `name` or `url`. So "externalId missing" can only happen when `name` or `url` is filled, which is the spec rule.

- [ ] **Step 4: Register.** Add `registry.Add(new AttachmentFieldType());`, `registry.Add(new RecordLinkFieldType());`, `registry.Add(new ExternalReferenceFieldType());` before `return registry;`.

- [ ] **Step 5: Run to verify pass**

Run: `dotnet test tests/Vitals.Core.Tests`
Expected: PASS.

- [ ] **Step 6: Commit**

```bash
git add -A
git commit -m "feat(core): attachment, record link and external reference field types

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 10: List and table types

**Files:**
- Create: `src/Vitals.Core/Fields/Types/ListFieldType.cs`, `TableFieldType.cs`
- Modify: `src/Vitals.Core/Fields/FieldTypeRegistry.cs`
- Test: `tests/Vitals.Core.Tests/Fields/Types/RepeatingTypesTests.cs`, add a test to `tests/Vitals.Core.Tests/Fields/FieldTypeRegistryTests.cs`

- [ ] **Step 1: Write the failing tests**

`tests/Vitals.Core.Tests/Fields/Types/RepeatingTypesTests.cs`:
```csharp
using System.Text.Json.Nodes;
using Vitals.Core.Fields;
using Vitals.Core.Tests.Support;

namespace Vitals.Core.Tests.Fields.Types;

public class ListFieldTypeTests
{
    private readonly IFieldType _type = F.Registry.Get("list");
    private readonly FieldDefinition _servers = F.Def("list", """{"itemType":"server"}""", key: "environments");

    [Fact]
    public void Items_are_normalized_and_empty_items_dropped()
    {
        var value = Assert.IsType<JsonArray>(_type.Normalize(F.J("""[{"host":"hrapp-p01"},{}]"""), _servers));
        var item = Assert.IsType<JsonObject>(Assert.Single(value));
        Assert.True(item.ContainsKey("id"));
    }

    [Fact]
    public void Item_errors_use_the_item_id()
    {
        var id = Guid.NewGuid();
        var value = _type.Normalize(F.J($$"""[{"id":"{{id}}","host":"hrapp-p01","ips":["10.20.4.311"]}]"""), _servers);
        var error = Assert.Single(_type.Validate(value, _servers, FieldPath.ForValue("environments"), FakeContext.Default));
        Assert.Equal($"values.environments[{id}].ips[0]", error.Path);
    }

    [Fact]
    public void Duplicate_item_ids_are_rejected()
    {
        var id = Guid.NewGuid();
        var value = _type.Normalize(F.J($$"""[{"id":"{{id}}","host":"a"},{"id":"{{id}}","host":"b"}]"""), _servers);
        Assert.Contains(_type.Validate(value, _servers, F.P, FakeContext.Default), e => e.Message == "Two items share the same id.");
    }

    [Theory]
    [InlineData("""{}""")]
    [InlineData("""{"itemType":"hologram"}""")]
    [InlineData("""{"itemType":"list"}""")]
    [InlineData("""{"itemType":"table"}""")]
    public void Invalid_item_types_are_rejected(string settings)
    {
        Assert.NotEmpty(_type.ValidateSettings(F.Obj(settings), FieldPath.Root("settings")));
    }

    [Fact]
    public void Watched_dates_come_from_every_item()
    {
        var certificates = F.Def("list", """{"itemType":"certificate"}""", key: "certificates");
        var value = _type.Normalize(F.J("""[{"subject":"a","expiresOn":"2026-10-15"},{"subject":"b","expiresOn":"2027-01-01"}]"""), certificates);
        Assert.Equal(2, _type.GetWatchedDates(value, certificates).Count());
    }
}

public class TableFieldTypeTests
{
    private readonly IFieldType _type = F.Registry.Get("table");

    private readonly FieldDefinition _ports = F.Def(
        "table",
        """{"columns":[{"key":"port","label":"Port","type":"number"},{"key":"protocol","label":"Protocol","type":"text"},{"key":"renewal","label":"Renewal","type":"date","settings":{"watch":true}}]}""",
        key: "ports");

    [Fact]
    public void Rows_keep_known_columns_and_get_ids()
    {
        var value = Assert.IsType<JsonArray>(_type.Normalize(F.J("""[{"port":443,"protocol":" tcp ","extra":"x"},{"protocol":"  "}]"""), _ports));
        var row = Assert.IsType<JsonObject>(Assert.Single(value));
        Assert.Equal("tcp", row["protocol"]!.GetValue<string>());
        Assert.False(row.ContainsKey("extra"));
        Assert.True(row.ContainsKey("id"));
    }

    [Fact]
    public void Cell_errors_use_row_id_and_column_key()
    {
        var id = Guid.NewGuid();
        var value = _type.Normalize(F.J($$"""[{"id":"{{id}}","port":"https"}]"""), _ports);
        var error = Assert.Single(_type.Validate(value, _ports, FieldPath.ForValue("ports"), FakeContext.Default));
        Assert.Equal($"values.ports[{id}].port", error.Path);
    }

    [Fact]
    public void Watched_cell_dates_carry_the_row_id()
    {
        var id = Guid.NewGuid();
        var value = _type.Normalize(F.J($$"""[{"id":"{{id}}","renewal":"2027-03-01"}]"""), _ports);
        Assert.Equal(id, Assert.Single(_type.GetWatchedDates(value, _ports)).ValueId);
    }

    [Theory]
    [InlineData("""{"columns":[]}""")]
    [InlineData("""{"columns":[{"key":"id","label":"Id","type":"text"}]}""")]
    [InlineData("""{"columns":[{"key":"a","label":"A","type":"secret"}]}""")]
    [InlineData("""{"columns":[{"key":"a","label":"A","type":"richText"}]}""")]
    [InlineData("""{"columns":[{"key":"a","label":"A","type":"text"},{"key":"a","label":"B","type":"text"}]}""")]
    public void Invalid_columns_are_rejected(string settings)
    {
        Assert.NotEmpty(_type.ValidateSettings(F.Obj(settings), FieldPath.Root("settings")));
    }
}
```

Add this test to `FieldTypeRegistryTests`:
```csharp
    [Fact]
    public void Default_registry_has_all_seventeen_types()
    {
        string[] expected =
        [
            "text", "richText", "number", "date", "checkbox", "url", "ipAddress", "hostName", "contact", "server",
            "secret", "certificate", "attachment", "list", "table", "recordLink", "externalReference",
        ];
        Assert.Equal(expected.Order(), FieldTypeRegistry.CreateDefault().All.Select(t => t.Key).Order());
    }
```

- [ ] **Step 2: Run to verify failure**

Run: `dotnet test tests/Vitals.Core.Tests --filter "FullyQualifiedName~ListFieldType|FullyQualifiedName~TableFieldType|FullyQualifiedName~FieldTypeRegistryTests"`
Expected: FAIL (`Unknown field type 'list'` and missing types).

- [ ] **Step 3: Implement**

`src/Vitals.Core/Fields/Types/ListFieldType.cs`:
```csharp
using System.Text.Json.Nodes;

namespace Vitals.Core.Fields.Types;

public sealed class ListSettings
{
    public string? ItemType { get; init; }

    public JsonObject? ItemSettings { get; init; }
}

/// <summary>A repeating list of one type. Lists cannot hold lists or tables (one level of repetition).</summary>
public sealed class ListFieldType(FieldTypeRegistry registry) : FieldTypeBase<ListSettings>
{
    public override string Key => "list";

    public override string DisplayName => "List";

    public override string Description => "A repeating list of one kind of value, such as servers or contacts.";

    public override bool IsScalar => false;

    public override JsonNode? Normalize(JsonNode? value, FieldDefinition definition)
    {
        if (value is not JsonArray array || Item(definition) is not { } item)
        {
            return value?.DeepClone();
        }

        var result = new JsonArray();
        foreach (var element in array)
        {
            if (item.Type.Normalize(element, item.Definition) is { } normalized)
            {
                result.Add(normalized);
            }
        }

        return result.Count == 0 ? null : result;
    }

    public override IEnumerable<FieldError> Validate(JsonNode? value, FieldDefinition definition, FieldPath path, IFieldValidationContext context)
    {
        if (value is null)
        {
            yield break;
        }

        if (value is not JsonArray array)
        {
            yield return Error(path, "Expected a list.");
            yield break;
        }

        if (Item(definition) is not { } item)
        {
            yield return Error(path, "This list's item type is not configured.");
            yield break;
        }

        var seen = new HashSet<Guid>();
        for (var i = 0; i < array.Count; i++)
        {
            var id = ObjectValue.IdOf(array[i]);
            var itemPath = id is { } itemId ? path.Item(itemId) : path.Index(i);
            if (id is { } duplicate && !seen.Add(duplicate))
            {
                yield return Error(itemPath, "Two items share the same id.");
            }

            foreach (var error in item.Type.Validate(array[i], item.Definition, itemPath, context))
            {
                yield return error;
            }
        }
    }

    public override bool HasValue(JsonNode? value, FieldDefinition definition) => value is JsonArray { Count: > 0 };

    public override IEnumerable<SearchText> GetSearchText(JsonNode? value, FieldDefinition definition) =>
        Each(value, definition, (type, element, itemDefinition) => type.GetSearchText(element, itemDefinition));

    public override IEnumerable<WatchedDate> GetWatchedDates(JsonNode? value, FieldDefinition definition) =>
        Each(value, definition, (type, element, itemDefinition) => type.GetWatchedDates(element, itemDefinition));

    public override IEnumerable<IndexTerm> GetIndexTerms(JsonNode? value, FieldDefinition definition) =>
        Each(value, definition, (type, element, itemDefinition) => type.GetIndexTerms(element, itemDefinition));

    protected override IEnumerable<FieldError> ValidateParsedSettings(ListSettings settings, FieldPath path)
    {
        var itemPath = path.Property("itemType");
        if (string.IsNullOrWhiteSpace(settings.ItemType))
        {
            yield return Error(itemPath, "Choose the type of item this list holds.");
            yield break;
        }

        if (!registry.TryGet(settings.ItemType, out var itemType))
        {
            yield return Error(itemPath, $"Unknown field type '{settings.ItemType}'.");
            yield break;
        }

        if (itemType is ListFieldType or TableFieldType)
        {
            yield return Error(itemPath, "A list cannot hold lists or tables.");
            yield break;
        }

        foreach (var error in itemType.ValidateSettings(settings.ItemSettings, path.Property("itemSettings")))
        {
            yield return error;
        }
    }

    private (IFieldType Type, FieldDefinition Definition)? Item(FieldDefinition definition)
    {
        var settings = SettingsOf(definition);
        if (settings.ItemType is null || !registry.TryGet(settings.ItemType, out var type) || type is ListFieldType or TableFieldType)
        {
            return null;
        }

        return (type, definition with { Type = settings.ItemType, Settings = settings.ItemSettings });
    }

    private IEnumerable<T> Each<T>(JsonNode? value, FieldDefinition definition, Func<IFieldType, JsonNode?, FieldDefinition, IEnumerable<T>> select) =>
        value is JsonArray array && Item(definition) is { } item
            ? array.SelectMany(element => select(item.Type, element, item.Definition))
            : [];
}
```

`src/Vitals.Core/Fields/Types/TableFieldType.cs`:
```csharp
using System.Text.Json.Nodes;

namespace Vitals.Core.Fields.Types;

public sealed class TableColumn
{
    public string Key { get; init; } = "";

    public string Label { get; init; } = "";

    public string Type { get; init; } = "";

    public JsonObject? Settings { get; init; }

    public bool Required { get; init; }
}

public sealed class TableSettings
{
    public List<TableColumn> Columns { get; init; } = [];
}

/// <summary>Rows of typed cells. Value: [{ id, &lt;columnKey&gt;: value… }]. Columns must be scalar types.</summary>
public sealed class TableFieldType(FieldTypeRegistry registry) : FieldTypeBase<TableSettings>
{
    public override string Key => "table";

    public override string DisplayName => "Table";

    public override string Description => "Rows with typed columns, such as a table of ports.";

    public override bool IsScalar => false;

    public override JsonNode? Normalize(JsonNode? value, FieldDefinition definition)
    {
        if (value is not JsonArray array)
        {
            return value?.DeepClone();
        }

        var columns = Columns(definition);
        var result = new JsonArray();
        foreach (var element in array)
        {
            if (element is null)
            {
                continue;
            }

            if (element is not JsonObject row)
            {
                result.Add(element.DeepClone());
                continue;
            }

            var normalized = new JsonObject();
            foreach (var column in columns)
            {
                if (column.Type.Normalize(row[column.Column.Key], column.Definition) is { } cell)
                {
                    normalized[column.Column.Key] = cell;
                }
            }

            if (normalized.Count > 0)
            {
                normalized[ObjectValue.IdProperty] = (JsonRead.Guid(row[ObjectValue.IdProperty]) ?? Guid.NewGuid()).ToString();
                result.Add(normalized);
            }
        }

        return result.Count == 0 ? null : result;
    }

    public override IEnumerable<FieldError> Validate(JsonNode? value, FieldDefinition definition, FieldPath path, IFieldValidationContext context)
    {
        if (value is null)
        {
            yield break;
        }

        if (value is not JsonArray array)
        {
            yield return Error(path, "Expected a table.");
            yield break;
        }

        var columns = Columns(definition);
        var seen = new HashSet<Guid>();
        for (var i = 0; i < array.Count; i++)
        {
            if (array[i] is not JsonObject row)
            {
                yield return Error(path.Index(i), "Expected a row.");
                continue;
            }

            var id = JsonRead.Guid(row[ObjectValue.IdProperty]);
            var rowPath = id is { } rowId ? path.Item(rowId) : path.Index(i);
            if (id is { } duplicate && !seen.Add(duplicate))
            {
                yield return Error(rowPath, "Two rows share the same id.");
            }

            foreach (var column in columns)
            {
                foreach (var error in column.Type.Validate(row[column.Column.Key], column.Definition, rowPath.Property(column.Column.Key), context))
                {
                    yield return error;
                }
            }
        }
    }

    public override bool HasValue(JsonNode? value, FieldDefinition definition) => value is JsonArray { Count: > 0 };

    public override IEnumerable<SearchText> GetSearchText(JsonNode? value, FieldDefinition definition) =>
        Cells(value, definition).SelectMany(c => c.Type.GetSearchText(c.Value, c.Definition));

    public override IEnumerable<WatchedDate> GetWatchedDates(JsonNode? value, FieldDefinition definition) =>
        Cells(value, definition).SelectMany(c => c.Type.GetWatchedDates(c.Value, c.Definition).Select(w => w with { ValueId = c.RowId }));

    public override IEnumerable<IndexTerm> GetIndexTerms(JsonNode? value, FieldDefinition definition) =>
        Cells(value, definition).SelectMany(c => c.Type.GetIndexTerms(c.Value, c.Definition));

    protected override IEnumerable<FieldError> ValidateParsedSettings(TableSettings settings, FieldPath path)
    {
        var columnsPath = path.Property("columns");
        if (settings.Columns.Count == 0)
        {
            yield return Error(columnsPath, "Add at least one column.");
            yield break;
        }

        var keys = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < settings.Columns.Count; i++)
        {
            var column = settings.Columns[i];
            var columnPath = columnsPath.Index(i);
            if (!KeyRules.IsValid(column.Key))
            {
                yield return Error(columnPath.Property("key"), KeyRules.InvalidMessage);
            }
            else if (column.Key == ObjectValue.IdProperty)
            {
                yield return Error(columnPath.Property("key"), "\"id\" is reserved.");
            }
            else if (!keys.Add(column.Key))
            {
                yield return Error(columnPath.Property("key"), "Two columns share this key.");
            }

            if (string.IsNullOrWhiteSpace(column.Label))
            {
                yield return Error(columnPath.Property("label"), "Enter a column label.");
            }

            if (!registry.TryGet(column.Type, out var type))
            {
                yield return Error(columnPath.Property("type"), $"Unknown field type '{column.Type}'.");
            }
            else if (!type.IsScalar)
            {
                yield return Error(columnPath.Property("type"), $"{type.DisplayName} cannot be used as a table column.");
            }
            else
            {
                foreach (var error in type.ValidateSettings(column.Settings, columnPath.Property("settings")))
                {
                    yield return error;
                }
            }
        }
    }

    private List<(TableColumn Column, IFieldType Type, FieldDefinition Definition)> Columns(FieldDefinition definition) =>
        SettingsOf(definition).Columns
            .Where(c => registry.TryGet(c.Type, out var t) && t.IsScalar)
            .Select(c => (c, registry.Get(c.Type), definition with { Type = c.Type, Settings = c.Settings, Label = c.Label, Required = c.Required }))
            .ToList();

    private IEnumerable<(Guid? RowId, IFieldType Type, JsonNode? Value, FieldDefinition Definition)> Cells(JsonNode? value, FieldDefinition definition)
    {
        if (value is not JsonArray array)
        {
            yield break;
        }

        var columns = Columns(definition);
        foreach (var row in array.OfType<JsonObject>())
        {
            var rowId = JsonRead.Guid(row[ObjectValue.IdProperty]);
            foreach (var column in columns)
            {
                yield return (rowId, column.Type, row[column.Column.Key], column.Definition);
            }
        }
    }
}
```

- [ ] **Step 4: Register.** Add these before `return registry;`:

```csharp
        registry.Add(new ListFieldType(registry));
        registry.Add(new TableFieldType(registry));
```

- [ ] **Step 5: Run to verify pass**

Run: `dotnet test tests/Vitals.Core.Tests`
Expected: PASS, including `Default_registry_has_all_seventeen_types`.

- [ ] **Step 6: Commit**

```bash
git add -A
git commit -m "feat(core): list and table field types; registry complete with 17 types

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 11: Template definitions, core fields and template validation

**Files:**
- Create: `src/Vitals.Core/Templates/TemplateDefinition.cs`, `CoreFields.cs`, `FieldDefinitionRules.cs`, `TemplateDefinitionValidator.cs`, `src/Vitals.Core/Fields/FieldShape.cs`
- Create (test support): `tests/Vitals.Core.Tests/Support/SampleTemplates.cs`
- Test: `tests/Vitals.Core.Tests/Templates/TemplateDefinitionValidatorTests.cs`, `tests/Vitals.Core.Tests/Templates/CoreFieldsTests.cs`

- [ ] **Step 1: Write test support and failing tests**

`tests/Vitals.Core.Tests/Support/SampleTemplates.cs`:
```csharp
using System.Text.Json.Nodes;
using Vitals.Core.Fields;
using Vitals.Core.Templates;

namespace Vitals.Core.Tests.Support;

internal static class SampleTemplates
{
    /// <summary>A trimmed "Vended System" template shaped like the seeded one.</summary>
    public static TemplateDefinition Vended() => new()
    {
        Sections =
        [
            new SectionDefinition { Key = "vendor", Title = "Vendor", Order = 40 },
            new SectionDefinition { Key = "certificatesAndSecrets", Title = "Certificates and secrets", Order = 50 },
        ],
        Fields =
        [
            new FieldDefinition { Key = "serviceNowCi", Section = "overview", Label = "ServiceNow CI", Type = "externalReference", Settings = new JsonObject { ["source"] = "ServiceNow CI" }, Order = 5, Pinned = true },
            new FieldDefinition { Key = "vendorName", Section = "vendor", Label = "Vendor name", Type = "text", Required = true, Order = 10 },
            new FieldDefinition { Key = "renewalDate", Section = "vendor", Label = "Renewal date", Type = "date", Settings = new JsonObject { ["watch"] = true }, Order = 20 },
            new FieldDefinition { Key = "certificates", Section = "certificatesAndSecrets", Label = "Certificates", Type = "list", Settings = new JsonObject { ["itemType"] = "certificate" }, Order = 10 },
            new FieldDefinition { Key = "secrets", Section = "certificatesAndSecrets", Label = "Secrets", Type = "list", Settings = new JsonObject { ["itemType"] = "secret" }, Order = 20 },
        ],
    };

    public static FieldDefinition Field(string key, string type, string section = "vendor", string? settingsJson = null) => new()
    {
        Key = key,
        Section = section,
        Label = key,
        Type = type,
        Settings = settingsJson is null ? null : F.Obj(settingsJson),
    };

    public static TemplateDefinition WithVendorSection(params FieldDefinition[] fields) => new()
    {
        Sections = [new SectionDefinition { Key = "vendor", Title = "Vendor", Order = 40 }],
        Fields = fields,
    };
}
```

`tests/Vitals.Core.Tests/Templates/CoreFieldsTests.cs`:
```csharp
using Vitals.Core.Fields;
using Vitals.Core.Templates;
using Vitals.Core.Tests.Support;

namespace Vitals.Core.Tests.Templates;

public class CoreFieldsTests
{
    [Fact]
    public void Every_template_gets_the_core_sections_and_fields()
    {
        var withCore = CoreFields.WithCore(new TemplateDefinition());
        Assert.Equal(new[] { "overview", "environments", "supportContacts" }, withCore.Sections.Select(s => s.Key));
        Assert.Equal(new[] { "longDescription", "environments", "supportContacts" }, withCore.Fields.Select(f => f.Key));
    }

    [Fact]
    public void Templates_may_relabel_core_fields_but_not_retype_them()
    {
        var template = new TemplateDefinition
        {
            Fields = [new FieldDefinition { Key = "environments", Section = "environments", Label = "Servers and hosts", Type = "text", Required = true, Order = 3 }],
        };
        var field = CoreFields.WithCore(template).Fields.Single(f => f.Key == "environments");
        Assert.Equal("Servers and hosts", field.Label);
        Assert.True(field.Required);
        Assert.Equal("list", field.Type);
    }
}
```

`tests/Vitals.Core.Tests/Templates/TemplateDefinitionValidatorTests.cs`:
```csharp
using Vitals.Core.Fields;
using Vitals.Core.Templates;
using Vitals.Core.Tests.Support;

namespace Vitals.Core.Tests.Templates;

public class TemplateDefinitionValidatorTests
{
    private readonly TemplateDefinitionValidator _validator = new(F.Registry);

    [Fact]
    public void Sample_template_is_valid()
    {
        Assert.Empty(_validator.Validate(SampleTemplates.Vended()));
    }

    [Fact]
    public void Unknown_types_bad_keys_and_missing_sections_are_reported()
    {
        var template = SampleTemplates.WithVendorSection(
            SampleTemplates.Field("hologram", "hologram"),
            SampleTemplates.Field("Bad_Key", "text"),
            SampleTemplates.Field("orphan", "text", section: "nowhere"));
        var paths = _validator.Validate(template).Select(e => e.Path).ToList();
        Assert.Contains("fields[0].type", paths);
        Assert.Contains("fields[1].key", paths);
        Assert.Contains("fields[2].section", paths);
    }

    [Fact]
    public void Duplicate_field_keys_are_reported()
    {
        var template = SampleTemplates.WithVendorSection(SampleTemplates.Field("a", "text"), SampleTemplates.Field("a", "text"));
        Assert.Equal("fields[1].key", Assert.Single(_validator.Validate(template)).Path);
    }

    [Fact]
    public void Field_settings_are_validated()
    {
        var template = SampleTemplates.WithVendorSection(SampleTemplates.Field("servers", "list", settingsJson: """{"itemType":"table"}"""));
        Assert.Equal("fields[0].settings.itemType", Assert.Single(_validator.Validate(template)).Path);
    }

    [Fact]
    public void Core_field_types_cannot_change()
    {
        var template = new TemplateDefinition { Fields = [SampleTemplates.Field("supportContacts", "text", section: "supportContacts")] };
        Assert.Equal("fields[0].type", Assert.Single(_validator.Validate(template)).Path);
    }

    [Fact]
    public void A_key_cannot_change_type_against_any_earlier_version()
    {
        var v1 = SampleTemplates.WithVendorSection(SampleTemplates.Field("foo", "text"));
        var v2 = SampleTemplates.WithVendorSection();
        var v3 = SampleTemplates.WithVendorSection(SampleTemplates.Field("foo", "number"));
        var error = Assert.Single(_validator.Validate(v3, [v1, v2]));
        Assert.Equal("fields[0].type", error.Path);
        Assert.Equal(TemplateDefinitionValidator.TypeChangeMessage, error.Message);
    }

    [Fact]
    public void List_item_type_changes_are_type_changes()
    {
        var v1 = SampleTemplates.WithVendorSection(SampleTemplates.Field("people", "list", settingsJson: """{"itemType":"contact"}"""));
        var v2 = SampleTemplates.WithVendorSection(SampleTemplates.Field("people", "list", settingsJson: """{"itemType":"text"}"""));
        Assert.Single(_validator.Validate(v2, [v1]));
    }

    [Fact]
    public void Tables_may_add_columns_but_not_retype_them()
    {
        const string v1Columns = """{"columns":[{"key":"port","label":"Port","type":"number"}]}""";
        const string added = """{"columns":[{"key":"port","label":"Port","type":"number"},{"key":"protocol","label":"Protocol","type":"text"}]}""";
        const string retyped = """{"columns":[{"key":"port","label":"Port","type":"text"}]}""";
        var v1 = SampleTemplates.WithVendorSection(SampleTemplates.Field("ports", "table", settingsJson: v1Columns));
        Assert.Empty(_validator.Validate(SampleTemplates.WithVendorSection(SampleTemplates.Field("ports", "table", settingsJson: added)), [v1]));
        Assert.Single(_validator.Validate(SampleTemplates.WithVendorSection(SampleTemplates.Field("ports", "table", settingsJson: retyped)), [v1]));
    }
}
```

- [ ] **Step 2: Run to verify failure**

Run: `dotnet test tests/Vitals.Core.Tests --filter "FullyQualifiedName~Templates"`
Expected: build FAILS (`TemplateDefinition` not found).

- [ ] **Step 3: Implement**

`src/Vitals.Core/Templates/TemplateDefinition.cs`:
```csharp
using Vitals.Core.Fields;

namespace Vitals.Core.Templates;

/// <summary>The JSON definition stored in TemplateVersions.Definition.</summary>
public sealed record TemplateDefinition
{
    public IReadOnlyList<SectionDefinition> Sections { get; init; } = [];

    public IReadOnlyList<FieldDefinition> Fields { get; init; } = [];
}
```

`src/Vitals.Core/Templates/CoreFields.cs`:
```csharp
using System.Text.Json.Nodes;
using Vitals.Core.Fields;

namespace Vitals.Core.Templates;

/// <summary>
/// Sections and fields every template has (spec 4.2). Templates may override label, help, order,
/// required and pinned for core fields, but never their type, section or settings.
/// </summary>
public static class CoreFields
{
    public const string LongDescription = "longDescription";
    public const string Environments = "environments";
    public const string SupportContacts = "supportContacts";

    public const string OverviewSection = "overview";
    public const string EnvironmentsSection = "environments";
    public const string SupportContactsSection = "supportContacts";

    public static IReadOnlyList<SectionDefinition> CreateSections() =>
    [
        new SectionDefinition { Key = OverviewSection, Title = "Overview", Order = 10 },
        new SectionDefinition { Key = EnvironmentsSection, Title = "Environments", Order = 20 },
        new SectionDefinition { Key = SupportContactsSection, Title = "Support contacts", Order = 30 },
    ];

    public static IReadOnlyList<FieldDefinition> CreateFields() =>
    [
        new FieldDefinition { Key = LongDescription, Section = OverviewSection, Label = "Long description", Type = "richText", Order = 10 },
        new FieldDefinition { Key = Environments, Section = EnvironmentsSection, Label = "Servers", Type = "list", Settings = new JsonObject { ["itemType"] = "server" }, Order = 10 },
        new FieldDefinition { Key = SupportContacts, Section = SupportContactsSection, Label = "Support contacts", Type = "list", Settings = new JsonObject { ["itemType"] = "contact" }, Order = 10 },
    ];

    public static bool IsCoreField(string key) => key is LongDescription or Environments or SupportContacts;

    public static TemplateDefinition WithCore(TemplateDefinition template)
    {
        var sections = template.Sections.ToList();
        foreach (var core in CreateSections())
        {
            if (!sections.Any(s => s.Key == core.Key))
            {
                sections.Add(core);
            }
        }

        var coreFields = CreateFields().ToDictionary(f => f.Key, StringComparer.Ordinal);
        var fields = new List<FieldDefinition>();
        foreach (var field in template.Fields)
        {
            fields.Add(coreFields.Remove(field.Key, out var core)
                ? core with { Label = field.Label, Help = field.Help, Order = field.Order, Required = field.Required, Pinned = field.Pinned }
                : field);
        }

        fields.AddRange(CreateFields().Where(f => coreFields.ContainsKey(f.Key)));
        return new TemplateDefinition { Sections = sections, Fields = fields };
    }
}
```

`src/Vitals.Core/Fields/FieldShape.cs`:
```csharp
using System.Text.Json.Nodes;

namespace Vitals.Core.Fields;

/// <summary>Whether two definitions store values of the same shape (same type, list item type, shared table column types).</summary>
public static class FieldShape
{
    public static bool SameShape(FieldDefinition a, FieldDefinition b)
    {
        if (!string.Equals(a.Type, b.Type, StringComparison.Ordinal))
        {
            return false;
        }

        return a.Type switch
        {
            "list" => string.Equals(ItemType(a), ItemType(b), StringComparison.Ordinal),
            "table" => SharedColumnsMatch(Columns(a), Columns(b)),
            _ => true,
        };
    }

    private static string? ItemType(FieldDefinition definition) => JsonRead.String(definition.Settings?["itemType"]);

    private static bool SharedColumnsMatch(Dictionary<string, string> a, Dictionary<string, string> b) =>
        a.Keys.Intersect(b.Keys, StringComparer.Ordinal).All(key => a[key] == b[key]);

    private static Dictionary<string, string> Columns(FieldDefinition definition)
    {
        var columns = new Dictionary<string, string>(StringComparer.Ordinal);
        if (definition.Settings?["columns"] is JsonArray array)
        {
            foreach (var column in array.OfType<JsonObject>())
            {
                if (JsonRead.String(column["key"]) is { } key && JsonRead.String(column["type"]) is { } type)
                {
                    columns[key] = type;
                }
            }
        }

        return columns;
    }
}
```

`src/Vitals.Core/Templates/FieldDefinitionRules.cs`:
```csharp
using Vitals.Core.Fields;

namespace Vitals.Core.Templates;

/// <summary>Checks shared by template fields and record-only fields.</summary>
public static class FieldDefinitionRules
{
    public static IEnumerable<FieldError> Validate(
        FieldDefinition field,
        FieldPath path,
        IReadOnlySet<string> sectionKeys,
        FieldTypeRegistry registry,
        bool allowUnknownType = false)
    {
        if (!KeyRules.IsValid(field.Key))
        {
            yield return new FieldError(path.Property("key"), KeyRules.InvalidMessage);
        }

        if (string.IsNullOrWhiteSpace(field.Label))
        {
            yield return new FieldError(path.Property("label"), "Enter a label.");
        }

        if (!sectionKeys.Contains(field.Section))
        {
            yield return new FieldError(path.Property("section"), "Choose an existing section.");
        }

        if (registry.TryGet(field.Type, out var type))
        {
            foreach (var error in type.ValidateSettings(field.Settings, path.Property("settings")))
            {
                yield return error;
            }
        }
        else if (!allowUnknownType)
        {
            yield return new FieldError(path.Property("type"), $"Unknown field type '{field.Type}'.");
        }
    }
}
```

`src/Vitals.Core/Templates/TemplateDefinitionValidator.cs`:
```csharp
using Vitals.Core.Fields;

namespace Vitals.Core.Templates;

public sealed class TemplateDefinitionValidator(FieldTypeRegistry registry)
{
    public const string TypeChangeMessage = "Add a new field instead of changing the type of an existing one.";

    /// <param name="earlierVersions">Every earlier version of this template (a key may never change type, spec 4.4).</param>
    public IReadOnlyList<FieldError> Validate(TemplateDefinition definition, IEnumerable<TemplateDefinition>? earlierVersions = null)
    {
        var errors = new List<FieldError>();
        var sectionKeys = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < definition.Sections.Count; i++)
        {
            var section = definition.Sections[i];
            var path = FieldPath.Root("sections").Index(i);
            if (!KeyRules.IsValid(section.Key))
            {
                errors.Add(new FieldError(path.Property("key"), KeyRules.InvalidMessage));
            }
            else if (!sectionKeys.Add(section.Key))
            {
                errors.Add(new FieldError(path.Property("key"), "Two sections share this key."));
            }

            if (string.IsNullOrWhiteSpace(section.Title))
            {
                errors.Add(new FieldError(path.Property("title"), "Enter a section title."));
            }
        }

        foreach (var core in CoreFields.CreateSections())
        {
            sectionKeys.Add(core.Key);
        }

        var coreFields = CoreFields.CreateFields().ToDictionary(f => f.Key, StringComparer.Ordinal);
        var earlierFields = (earlierVersions ?? [])
            .SelectMany(version => CoreFields.WithCore(version).Fields)
            .ToLookup(f => f.Key, StringComparer.Ordinal);
        var fieldKeys = new HashSet<string>(StringComparer.Ordinal);

        for (var i = 0; i < definition.Fields.Count; i++)
        {
            var field = definition.Fields[i];
            var path = FieldPath.Root("fields").Index(i);
            errors.AddRange(FieldDefinitionRules.Validate(field, path, sectionKeys, registry));

            if (KeyRules.IsValid(field.Key) && !fieldKeys.Add(field.Key))
            {
                errors.Add(new FieldError(path.Property("key"), "Two fields share this key."));
            }

            if (coreFields.TryGetValue(field.Key, out var core) && !FieldShape.SameShape(core, field))
            {
                errors.Add(new FieldError(path.Property("type"), "The type of a core field cannot change."));
            }
            else if (earlierFields[field.Key].Any(earlier => !FieldShape.SameShape(earlier, field)))
            {
                errors.Add(new FieldError(path.Property("type"), TypeChangeMessage));
            }
        }

        return errors;
    }
}
```

- [ ] **Step 4: Run to verify pass**

Run: `dotnet test tests/Vitals.Core.Tests`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add -A
git commit -m "feat(core): template definitions, core fields and template validation

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 12: Record document and effective layout

**Files:**
- Create: `src/Vitals.Core/Records/RecordDocument.cs`, `src/Vitals.Core/Records/EffectiveLayout.cs`
- Test: `tests/Vitals.Core.Tests/Records/RecordDocumentTests.cs`, `tests/Vitals.Core.Tests/Records/EffectiveLayoutTests.cs`

- [ ] **Step 1: Write the failing tests**

`tests/Vitals.Core.Tests/Records/RecordDocumentTests.cs`:
```csharp
using System.Text.Json.Nodes;
using Vitals.Core.Fields;
using Vitals.Core.Records;

namespace Vitals.Core.Tests.Records;

public class RecordDocumentTests
{
    [Fact]
    public void Round_trips_through_json()
    {
        var document = new RecordDocument
        {
            Values = new JsonObject { ["longDescription"] = "<p>Northwind hosts the application.</p>" },
            ExtraSections = [new SectionDefinition { Key = "operations", Title = "Operations", Order = 90 }],
            ExtraFields = [new FieldDefinition { Key = "maintenanceWindow", Section = "operations", Label = "Maintenance window", Type = "text" }],
        };

        var json = document.ToJson();
        var copy = RecordDocument.FromJson(json);

        Assert.Contains("\"schemaVersion\":1", json, StringComparison.Ordinal);
        Assert.DoesNotContain("\"settings\":null", json, StringComparison.Ordinal);
        Assert.Equal("<p>Northwind hosts the application.</p>", copy.Values["longDescription"]!.GetValue<string>());
        Assert.Equal("maintenanceWindow", Assert.Single(copy.ExtraFields).Key);
    }

    [Fact]
    public void Clone_is_independent()
    {
        var document = new RecordDocument { Values = new JsonObject { ["a"] = "1" } };
        var clone = document.Clone();
        clone.Values["a"] = "2";
        Assert.Equal("1", document.Values["a"]!.GetValue<string>());
    }
}
```

`tests/Vitals.Core.Tests/Records/EffectiveLayoutTests.cs`:
```csharp
using Vitals.Core.Fields;
using Vitals.Core.Records;
using Vitals.Core.Templates;
using Vitals.Core.Tests.Support;

namespace Vitals.Core.Tests.Records;

public class EffectiveLayoutTests
{
    [Fact]
    public void Includes_core_sections_and_fields_for_an_empty_template()
    {
        var layout = EffectiveLayout.Build(new TemplateDefinition(), new RecordDocument());
        Assert.Equal(new[] { "overview", "environments", "supportContacts" }, layout.Sections.Select(s => s.Section.Key));
        Assert.Equal("list", layout.Find("environments")!.Definition.Type);
    }

    [Fact]
    public void Orders_sections_and_fields()
    {
        var layout = EffectiveLayout.Build(SampleTemplates.Vended(), new RecordDocument());
        Assert.Equal(new[] { "overview", "environments", "supportContacts", "vendor", "certificatesAndSecrets" }, layout.Sections.Select(s => s.Section.Key));
        Assert.Equal(new[] { "serviceNowCi", "longDescription" }, layout.Sections[0].Fields.Select(f => f.Definition.Key));
    }

    [Fact]
    public void Record_only_sections_and_fields_are_marked()
    {
        var document = new RecordDocument
        {
            ExtraSections = [new SectionDefinition { Key = "operations", Title = "Operations", Order = 90 }],
            ExtraFields = [new FieldDefinition { Key = "maintenanceWindow", Section = "operations", Label = "Maintenance window", Type = "text" }],
        };
        var layout = EffectiveLayout.Build(SampleTemplates.Vended(), document);
        Assert.Equal(FieldSource.Record, layout.Sections[^1].Source);
        Assert.Equal(FieldSource.Record, layout.Find("maintenanceWindow")!.Source);
        Assert.Equal(FieldSource.Template, layout.Find("vendorName")!.Source);
    }

    [Fact]
    public void Record_only_field_that_collides_with_a_template_key_is_ignored()
    {
        var document = new RecordDocument
        {
            ExtraFields = [new FieldDefinition { Key = "vendorName", Section = "overview", Label = "Other", Type = "number" }],
        };
        Assert.Equal("text", EffectiveLayout.Build(SampleTemplates.Vended(), document).Find("vendorName")!.Definition.Type);
    }

    [Fact]
    public void Fields_in_missing_sections_fall_back_to_overview()
    {
        var document = new RecordDocument
        {
            ExtraFields = [new FieldDefinition { Key = "stray", Section = "gone", Label = "Stray", Type = "text" }],
        };
        var layout = EffectiveLayout.Build(new TemplateDefinition(), document);
        Assert.Contains(layout.Sections.Single(s => s.Section.Key == "overview").Fields, f => f.Definition.Key == "stray");
    }
}
```

- [ ] **Step 2: Run to verify failure**

Run: `dotnet test tests/Vitals.Core.Tests --filter "FullyQualifiedName~Records"`
Expected: build FAILS.

- [ ] **Step 3: Implement**

`src/Vitals.Core/Records/RecordDocument.cs`:
```csharp
using System.Text.Json;
using System.Text.Json.Nodes;
using Vitals.Core.Fields;

namespace Vitals.Core.Records;

/// <summary>The JSON stored in Records.Document (spec 4.3).</summary>
public sealed class RecordDocument
{
    public int SchemaVersion { get; init; } = 1;

    public JsonObject Values { get; init; } = new();

    public List<SectionDefinition> ExtraSections { get; init; } = [];

    public List<FieldDefinition> ExtraFields { get; init; } = [];

    public static RecordDocument FromJson(string json) =>
        JsonSerializer.Deserialize<RecordDocument>(json, VitalsJson.Options) ?? new RecordDocument();

    public string ToJson() => JsonSerializer.Serialize(this, VitalsJson.Options);

    public RecordDocument Clone() => FromJson(ToJson());
}
```

`src/Vitals.Core/Records/EffectiveLayout.cs`:
```csharp
using Vitals.Core.Fields;
using Vitals.Core.Templates;

namespace Vitals.Core.Records;

public enum FieldSource
{
    Template,
    Record,
}

public sealed record EffectiveField(FieldDefinition Definition, FieldSource Source);

public sealed record EffectiveSection(SectionDefinition Section, FieldSource Source, IReadOnlyList<EffectiveField> Fields);

/// <summary>Template sections and fields (with core) plus the record's own, in display order.</summary>
public sealed class EffectiveLayout
{
    private readonly Dictionary<string, EffectiveField> _fields;

    private EffectiveLayout(IReadOnlyList<EffectiveSection> sections)
    {
        Sections = sections;
        _fields = sections.SelectMany(s => s.Fields).ToDictionary(f => f.Definition.Key, StringComparer.Ordinal);
    }

    public IReadOnlyList<EffectiveSection> Sections { get; }

    public IEnumerable<EffectiveField> AllFields => Sections.SelectMany(s => s.Fields);

    public static EffectiveLayout Build(TemplateDefinition template, RecordDocument document)
    {
        var withCore = CoreFields.WithCore(template);

        var sections = withCore.Sections.Select(s => (Definition: s, Source: FieldSource.Template)).ToList();
        foreach (var section in document.ExtraSections)
        {
            if (!sections.Any(s => s.Definition.Key == section.Key))
            {
                sections.Add((section, FieldSource.Record));
            }
        }

        var fields = withCore.Fields.Select(f => new EffectiveField(f, FieldSource.Template)).ToList();
        var usedKeys = withCore.Fields.Select(f => f.Key).ToHashSet(StringComparer.Ordinal);
        foreach (var field in document.ExtraFields)
        {
            if (usedKeys.Add(field.Key))
            {
                fields.Add(new EffectiveField(field, FieldSource.Record));
            }
        }

        var sectionKeys = sections.Select(s => s.Definition.Key).ToHashSet(StringComparer.Ordinal);
        var bySection = fields
            .GroupBy(f => sectionKeys.Contains(f.Definition.Section) ? f.Definition.Section : CoreFields.OverviewSection)
            .ToDictionary(
                g => g.Key,
                g => (IReadOnlyList<EffectiveField>)g
                    .OrderBy(f => f.Definition.Order)
                    .ThenBy(f => f.Definition.Label, StringComparer.OrdinalIgnoreCase)
                    .ToList());

        var ordered = sections
            .OrderBy(s => s.Definition.Order)
            .ThenBy(s => s.Definition.Title, StringComparer.OrdinalIgnoreCase)
            .Select(s => new EffectiveSection(s.Definition, s.Source, bySection.GetValueOrDefault(s.Definition.Key) ?? []))
            .ToList();

        return new EffectiveLayout(ordered);
    }

    public EffectiveField? Find(string key) => _fields.GetValueOrDefault(key);
}
```

- [ ] **Step 4: Run to verify pass**

Run: `dotnet test tests/Vitals.Core.Tests`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add -A
git commit -m "feat(core): record document and effective layout

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 13: Document processor (the save pipeline)

**Files:**
- Create: `src/Vitals.Core/Records/DocumentProcessor.cs`
- Test: `tests/Vitals.Core.Tests/Records/DocumentProcessorTests.cs`

- [ ] **Step 1: Write the failing tests**

```csharp
using System.Text.Json.Nodes;
using Vitals.Core.Fields;
using Vitals.Core.Records;
using Vitals.Core.Tests.Support;

namespace Vitals.Core.Tests.Records;

public class DocumentProcessorTests
{
    private readonly DocumentProcessor _processor = new(F.Registry);

    private static RecordDocument Doc(string valuesJson, List<FieldDefinition>? extraFields = null) => new()
    {
        Values = F.Obj(valuesJson),
        ExtraFields = extraFields ?? [],
    };

    [Fact]
    public void Valid_values_are_normalized()
    {
        var result = _processor.Process(Doc("""{"vendorName":"  Northwind Cloud Systems  ","renewalDate":"2027-06-30"}"""), SampleTemplates.Vended(), FakeContext.Default);
        Assert.True(result.IsValid);
        Assert.Equal("Northwind Cloud Systems", result.Document.Values["vendorName"]!.GetValue<string>());
    }

    [Fact]
    public void Unknown_value_keys_are_errors()
    {
        var result = _processor.Process(Doc("""{"bogus":"x"}"""), SampleTemplates.Vended(), FakeContext.Default);
        Assert.Equal("values.bogus", Assert.Single(result.Errors).Path);
    }

    [Fact]
    public void Malformed_ip_is_reported_at_its_item_path()
    {
        var id = Guid.NewGuid();
        var document = Doc($$"""{"environments":[{"id":"{{id}}","host":"hrapp-p01.corp.riverton.gov","ips":["10.20.4.311"],"environment":"Production"}]}""");
        var error = Assert.Single(_processor.Process(document, SampleTemplates.Vended(), FakeContext.Default).Errors);
        Assert.Equal($"values.environments[{id}].ips[0]", error.Path);
        Assert.Equal("10.20.4.311 is not a valid IPv4 address.", error.Message);
    }

    [Fact]
    public void Empty_required_fields_do_not_block_saving()
    {
        var result = _processor.Process(Doc("{}"), SampleTemplates.Vended(), FakeContext.Default);
        Assert.True(result.IsValid);
        Assert.Contains("vendorName", result.MissingRequired);
    }

    [Fact]
    public void Blank_values_are_dropped()
    {
        var result = _processor.Process(Doc("""{"vendorName":"   "}"""), SampleTemplates.Vended(), FakeContext.Default);
        Assert.False(result.Document.Values.ContainsKey("vendorName"));
    }

    [Fact]
    public void Record_only_fields_are_validated_and_kept()
    {
        List<FieldDefinition> extra = [new() { Key = "maintenanceWindow", Section = "overview", Label = "Maintenance window", Type = "text" }];
        var result = _processor.Process(Doc("""{"maintenanceWindow":"Sundays 02:00–04:00 Central"}""", extra), SampleTemplates.Vended(), FakeContext.Default);
        Assert.True(result.IsValid);
        Assert.Equal("maintenanceWindow", Assert.Single(result.Document.ExtraFields).Key);
    }

    [Fact]
    public void Record_only_field_cannot_reuse_a_template_key()
    {
        List<FieldDefinition> extra = [new() { Key = "vendorName", Section = "overview", Label = "Vendor", Type = "text" }];
        var result = _processor.Process(Doc("{}", extra), SampleTemplates.Vended(), FakeContext.Default);
        Assert.Equal("extraFields[0].key", Assert.Single(result.Errors).Path);
    }

    [Fact]
    public void Record_only_field_needs_an_existing_section()
    {
        List<FieldDefinition> extra = [new() { Key = "note", Section = "nowhere", Label = "Note", Type = "text" }];
        Assert.Equal("extraFields[0].section", Assert.Single(_processor.Process(Doc("{}", extra), SampleTemplates.Vended(), FakeContext.Default).Errors).Path);
    }

    [Fact]
    public void New_record_only_field_with_unknown_type_is_rejected()
    {
        List<FieldDefinition> extra = [new() { Key = "legacy", Section = "overview", Label = "Legacy", Type = "hologram" }];
        Assert.Equal("extraFields[0].type", Assert.Single(_processor.Process(Doc("{}", extra), SampleTemplates.Vended(), FakeContext.Default).Errors).Path);
    }

    [Fact]
    public void Existing_unknown_type_values_pass_through()
    {
        List<FieldDefinition> extra = [new() { Key = "legacy", Section = "overview", Label = "Legacy", Type = "hologram" }];
        var previous = Doc("{}", extra);
        var result = _processor.Process(Doc("""{"legacy":{"beam":1}}""", extra), SampleTemplates.Vended(), FakeContext.Default, previous);
        Assert.True(result.IsValid);
        Assert.Equal(1, result.Document.Values["legacy"]!["beam"]!.GetValue<int>());
    }

    [Fact]
    public void Record_only_section_cannot_reuse_a_template_section_key()
    {
        var document = new RecordDocument { ExtraSections = [new SectionDefinition { Key = "vendor", Title = "Mine" }] };
        Assert.Equal("extraSections[0].key", Assert.Single(_processor.Process(document, SampleTemplates.Vended(), FakeContext.Default).Errors).Path);
    }

    [Fact]
    public void Input_document_is_not_modified()
    {
        var input = Doc("""{"vendorName":"  spaced  "}""");
        _processor.Process(input, SampleTemplates.Vended(), FakeContext.Default);
        Assert.Equal("  spaced  ", input.Values["vendorName"]!.GetValue<string>());
    }
}
```

- [ ] **Step 2: Run to verify failure**

Run: `dotnet test tests/Vitals.Core.Tests --filter FullyQualifiedName~DocumentProcessorTests`
Expected: build FAILS.

- [ ] **Step 3: Implement `src/Vitals.Core/Records/DocumentProcessor.cs`**

```csharp
using System.Text.Json.Nodes;
using Vitals.Core.Fields;
using Vitals.Core.Templates;

namespace Vitals.Core.Records;

public sealed record DocumentResult(RecordDocument Document, IReadOnlyList<FieldError> Errors, IReadOnlyList<string> MissingRequired)
{
    public bool IsValid => Errors.Count == 0;
}

/// <summary>
/// The save pipeline for a record document: checks record-only sections and fields, normalizes every value
/// (trim, sanitize, assign ids), validates it, and reports empty required fields without blocking the save.
/// </summary>
public sealed class DocumentProcessor(FieldTypeRegistry registry)
{
    public DocumentResult Process(
        RecordDocument incoming,
        TemplateDefinition template,
        IFieldValidationContext context,
        RecordDocument? previous = null)
    {
        var errors = new List<FieldError>();
        var withCore = CoreFields.WithCore(template);
        var templateSectionKeys = withCore.Sections.Select(s => s.Key).ToHashSet(StringComparer.Ordinal);
        var templateFieldKeys = withCore.Fields.Select(f => f.Key).ToHashSet(StringComparer.Ordinal);

        var sectionKeys = new HashSet<string>(templateSectionKeys, StringComparer.Ordinal);
        for (var i = 0; i < incoming.ExtraSections.Count; i++)
        {
            var section = incoming.ExtraSections[i];
            var path = FieldPath.Root("extraSections").Index(i);
            if (!KeyRules.IsValid(section.Key))
            {
                errors.Add(new FieldError(path.Property("key"), KeyRules.InvalidMessage));
            }
            else if (templateSectionKeys.Contains(section.Key))
            {
                errors.Add(new FieldError(path.Property("key"), "The template already has a section with this key."));
            }
            else if (!sectionKeys.Add(section.Key))
            {
                errors.Add(new FieldError(path.Property("key"), "Two sections share this key."));
            }

            if (string.IsNullOrWhiteSpace(section.Title))
            {
                errors.Add(new FieldError(path.Property("title"), "Enter a section title."));
            }
        }

        var previousExtra = (previous?.ExtraFields ?? [])
            .GroupBy(f => f.Key, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        var extraKeys = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < incoming.ExtraFields.Count; i++)
        {
            var field = incoming.ExtraFields[i];
            var path = FieldPath.Root("extraFields").Index(i);
            var existedBefore = previousExtra.TryGetValue(field.Key, out var before) && before.Type == field.Type;
            errors.AddRange(FieldDefinitionRules.Validate(field, path, sectionKeys, registry, allowUnknownType: existedBefore));

            if (templateFieldKeys.Contains(field.Key))
            {
                errors.Add(new FieldError(path.Property("key"), "A template field already uses this key."));
            }
            else if (KeyRules.IsValid(field.Key) && !extraKeys.Add(field.Key))
            {
                errors.Add(new FieldError(path.Property("key"), "Two fields share this key."));
            }
        }

        var layout = EffectiveLayout.Build(template, incoming);
        var values = new JsonObject();
        foreach (var (key, value) in incoming.Values)
        {
            var path = FieldPath.ForValue(key);
            var field = layout.Find(key);
            if (field is null)
            {
                errors.Add(new FieldError(path, "This field is not part of the template or the record's added fields."));
                continue;
            }

            if (!registry.TryGet(field.Definition.Type, out var type))
            {
                if (value is not null)
                {
                    values[key] = value.DeepClone();
                }

                continue;
            }

            if (type.Normalize(value, field.Definition) is not { } normalized)
            {
                continue;
            }

            errors.AddRange(type.Validate(normalized, field.Definition, path, context));
            values[key] = normalized;
        }

        var missingRequired = layout.AllFields
            .Where(f => f.Definition.Required && !HasValue(f.Definition, values[f.Definition.Key]))
            .Select(f => f.Definition.Key)
            .ToList();

        var document = new RecordDocument
        {
            SchemaVersion = incoming.SchemaVersion,
            Values = values,
            ExtraSections = incoming.ExtraSections.ToList(),
            ExtraFields = incoming.ExtraFields.ToList(),
        }.Clone();

        return new DocumentResult(document, errors, missingRequired);
    }

    private bool HasValue(FieldDefinition definition, JsonNode? value) =>
        registry.TryGet(definition.Type, out var type) ? type.HasValue(value, definition) : value is not null;
}
```

The final `.Clone()` detaches the result from any settings `JsonObject` shared with `incoming`, so later changes to one document can never affect the other.

- [ ] **Step 4: Run to verify pass**

Run: `dotnet test tests/Vitals.Core.Tests`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add -A
git commit -m "feat(core): document processor normalizes, validates and reports missing required fields

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 14: Record projector

**Files:**
- Create: `src/Vitals.Core/Records/RecordProjector.cs`
- Test: `tests/Vitals.Core.Tests/Records/RecordProjectorTests.cs`

- [ ] **Step 1: Write the failing tests**

```csharp
using Vitals.Core.Fields;
using Vitals.Core.Records;
using Vitals.Core.Tests.Support;

namespace Vitals.Core.Tests.Records;

public class RecordProjectorTests
{
    private readonly RecordProjector _projector = new(F.Registry);

    [Fact]
    public void Collects_watched_dates_wherever_they_live()
    {
        var certificateId = Guid.NewGuid();
        var secretId = Guid.NewGuid();
        var document = new RecordDocument
        {
            Values = F.Obj($$"""{"renewalDate":"2027-06-30","certificates":[{"id":"{{certificateId}}","subject":"harbor.riverton.gov","expiresOn":"2026-10-15"}],"secrets":[{"id":"{{secretId}}","name":"svc_harbor_sftp","expiresOn":"2026-10-31"}]}"""),
        };

        var projection = _projector.Project(document, SampleTemplates.Vended());

        Assert.Contains(new WatchedDate("certificates", certificateId, WatchKind.Certificate, "harbor.riverton.gov", new DateOnly(2026, 10, 15)), projection.WatchedDates);
        Assert.Contains(new WatchedDate("secrets", secretId, WatchKind.Secret, "svc_harbor_sftp", new DateOnly(2026, 10, 31)), projection.WatchedDates);
        Assert.Contains(new WatchedDate("renewalDate", null, WatchKind.Date, "Renewal date", new DateOnly(2027, 6, 30)), projection.WatchedDates);
    }

    [Fact]
    public void Collects_index_terms_with_their_field()
    {
        var document = new RecordDocument
        {
            Values = F.Obj("""{"environments":[{"host":"HRAPP-P01.corp.riverton.gov","ips":["10.20.4.11"],"environment":"Production"}],"serviceNowCi":{"externalId":"CI0004127"}}"""),
        };

        var terms = _projector.Project(document, SampleTemplates.Vended()).IndexTerms;

        Assert.Contains(new FieldIndexTerm("environments", IndexTermKind.Host, "hrapp-p01.corp.riverton.gov"), terms);
        Assert.Contains(new FieldIndexTerm("environments", IndexTermKind.Ip, "10.20.4.11"), terms);
        Assert.Contains(new FieldIndexTerm("environments", IndexTermKind.Environment, "production"), terms);
        Assert.Contains(new FieldIndexTerm("serviceNowCi", IndexTermKind.ExternalId, "ci0004127"), terms);
    }

    [Fact]
    public void Search_text_carries_field_key_and_label()
    {
        var document = new RecordDocument { Values = F.Obj("""{"vendorName":"Northwind Cloud Systems","secrets":[{"name":"svc_harbor_sftp"}]}""") };
        var texts = _projector.Project(document, SampleTemplates.Vended()).SearchTexts;
        Assert.Contains(new FieldSearchText("vendorName", "Vendor name", "Northwind Cloud Systems", SearchWeight.Short), texts);
        Assert.Contains(texts, t => t.FieldKey == "secrets" && t.Text == "svc_harbor_sftp");
    }

    [Fact]
    public void Duplicate_index_terms_are_collapsed()
    {
        var document = new RecordDocument
        {
            Values = F.Obj("""{"environments":[{"host":"a","environment":"Production"},{"host":"b","environment":"Production"}]}"""),
        };
        Assert.Single(_projector.Project(document, SampleTemplates.Vended()).IndexTerms, t => t.Kind == IndexTermKind.Environment);
    }
}
```

- [ ] **Step 2: Run to verify failure**

Run: `dotnet test tests/Vitals.Core.Tests --filter FullyQualifiedName~RecordProjectorTests`
Expected: build FAILS.

- [ ] **Step 3: Implement `src/Vitals.Core/Records/RecordProjector.cs`**

```csharp
using Vitals.Core.Fields;
using Vitals.Core.Templates;

namespace Vitals.Core.Records;

public sealed record FieldIndexTerm(string FieldKey, IndexTermKind Kind, string Value);

public sealed record FieldSearchText(string FieldKey, string FieldLabel, string Text, SearchWeight Weight);

public sealed record RecordProjection(
    IReadOnlyList<WatchedDate> WatchedDates,
    IReadOnlyList<FieldIndexTerm> IndexTerms,
    IReadOnlyList<FieldSearchText> SearchTexts);

/// <summary>
/// Extracts what automation needs from a saved document: ExpiryWatches and FieldIndex rows (Phase 2)
/// and search text (sub-project 4). Run it on a document that DocumentProcessor has already normalized.
/// </summary>
public sealed class RecordProjector(FieldTypeRegistry registry)
{
    public RecordProjection Project(RecordDocument document, TemplateDefinition template)
    {
        var watched = new List<WatchedDate>();
        var terms = new List<FieldIndexTerm>();
        var texts = new List<FieldSearchText>();

        foreach (var field in EffectiveLayout.Build(template, document).AllFields)
        {
            var definition = field.Definition;
            var value = document.Values[definition.Key];
            if (value is null || !registry.TryGet(definition.Type, out var type))
            {
                continue;
            }

            watched.AddRange(type.GetWatchedDates(value, definition));
            terms.AddRange(type.GetIndexTerms(value, definition).Select(t => new FieldIndexTerm(definition.Key, t.Kind, t.Value)));
            texts.AddRange(type.GetSearchText(value, definition).Select(t => new FieldSearchText(definition.Key, definition.Label, t.Text, t.Weight)));
        }

        return new RecordProjection(watched, terms.Distinct().ToList(), texts);
    }
}
```

- [ ] **Step 4: Run to verify pass**

Run: `dotnet test tests/Vitals.Core.Tests`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add -A
git commit -m "feat(core): record projector for watched dates, index terms and search text

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 15: Template upgrader

**Files:**
- Create: `src/Vitals.Core/Templates/TemplateUpgrader.cs`
- Test: `tests/Vitals.Core.Tests/Templates/TemplateUpgraderTests.cs`

- [ ] **Step 1: Write the failing tests**

```csharp
using Vitals.Core.Fields;
using Vitals.Core.Records;
using Vitals.Core.Templates;
using Vitals.Core.Tests.Support;
using static Vitals.Core.Tests.Support.SampleTemplates;

namespace Vitals.Core.Tests.Templates;

public class TemplateUpgraderTests
{
    private static RecordDocument Doc(string valuesJson, params FieldDefinition[] extra) => new()
    {
        Values = F.Obj(valuesJson),
        ExtraFields = [.. extra],
    };

    [Fact]
    public void Removed_field_with_a_value_becomes_record_only_and_keeps_its_section()
    {
        var result = TemplateUpgrader.Upgrade(Doc("""{"escalation":"Tier 2 through the portal"}"""), WithVendorSection(Field("escalation", "text")), new TemplateDefinition());
        Assert.Equal("escalation", Assert.Single(result.Document.ExtraFields).Key);
        Assert.Equal("vendor", Assert.Single(result.Document.ExtraSections).Key);
        Assert.Equal("Tier 2 through the portal", result.Document.Values["escalation"]!.GetValue<string>());
    }

    [Fact]
    public void Removed_field_without_a_value_is_dropped()
    {
        var result = TemplateUpgrader.Upgrade(Doc("{}"), WithVendorSection(Field("escalation", "text")), new TemplateDefinition());
        Assert.Empty(result.Document.ExtraFields);
        Assert.Empty(result.Document.ExtraSections);
    }

    [Fact]
    public void Record_only_field_is_adopted_when_the_template_adds_the_same_key_and_type()
    {
        var extra = Field("maintenanceWindow", "text", section: "overview");
        var result = TemplateUpgrader.Upgrade(Doc("""{"maintenanceWindow":"Sundays"}""", extra), new TemplateDefinition(), WithVendorSection(Field("maintenanceWindow", "text")));
        Assert.Empty(result.Document.ExtraFields);
        Assert.Equal("Sundays", result.Document.Values["maintenanceWindow"]!.GetValue<string>());
        Assert.Empty(result.RenamedKeys);
    }

    [Fact]
    public void Record_only_field_with_a_conflicting_type_is_renamed()
    {
        var extra = Field("maintenanceWindow", "text", section: "overview");
        var result = TemplateUpgrader.Upgrade(Doc("""{"maintenanceWindow":"Sundays"}""", extra), new TemplateDefinition(), WithVendorSection(Field("maintenanceWindow", "date")));
        Assert.Equal("maintenanceWindowRecord", result.RenamedKeys["maintenanceWindow"]);
        Assert.False(result.Document.Values.ContainsKey("maintenanceWindow"));
        Assert.Equal("Sundays", result.Document.Values["maintenanceWindowRecord"]!.GetValue<string>());
        var renamed = Assert.Single(result.Document.ExtraFields);
        Assert.Equal(("maintenanceWindowRecord", "text"), (renamed.Key, renamed.Type));
    }

    [Fact]
    public void Template_field_whose_type_changed_is_renamed_defensively()
    {
        var result = TemplateUpgrader.Upgrade(Doc("""{"foo":"abc"}"""), WithVendorSection(Field("foo", "text")), WithVendorSection(Field("foo", "number")));
        Assert.Equal("fooRecord", result.RenamedKeys["foo"]);
        Assert.Equal("abc", result.Document.Values["fooRecord"]!.GetValue<string>());
    }

    [Fact]
    public void Upgrade_does_not_modify_the_original_document()
    {
        var original = Doc("""{"escalation":"x"}""");
        TemplateUpgrader.Upgrade(original, WithVendorSection(Field("escalation", "text")), new TemplateDefinition());
        Assert.Empty(original.ExtraFields);
    }
}
```

- [ ] **Step 2: Run to verify failure**

Run: `dotnet test tests/Vitals.Core.Tests --filter FullyQualifiedName~TemplateUpgraderTests`
Expected: build FAILS.

- [ ] **Step 3: Implement `src/Vitals.Core/Templates/TemplateUpgrader.cs`**

```csharp
using Vitals.Core.Fields;
using Vitals.Core.Records;

namespace Vitals.Core.Templates;

/// <param name="RenamedKeys">old key → new key; the caller re-keys SecretValues rows in the same transaction.</param>
public sealed record UpgradeResult(RecordDocument Document, IReadOnlyDictionary<string, string> RenamedKeys);

/// <summary>Moves a record from one template version to another without losing data (spec 4.3).</summary>
public static class TemplateUpgrader
{
    public const string RenameSuffix = "Record";

    public static UpgradeResult Upgrade(RecordDocument document, TemplateDefinition from, TemplateDefinition to)
    {
        var result = document.Clone();
        var fromTemplate = CoreFields.WithCore(from);
        var toTemplate = CoreFields.WithCore(to);
        var toFields = toTemplate.Fields.ToDictionary(f => f.Key, StringComparer.Ordinal);
        var toSectionKeys = toTemplate.Sections.Select(s => s.Key).ToHashSet(StringComparer.Ordinal);
        var renamed = new Dictionary<string, string>(StringComparer.Ordinal);
        var taken = new HashSet<string>(
            toFields.Keys.Concat(fromTemplate.Fields.Select(f => f.Key)).Concat(result.ExtraFields.Select(f => f.Key)),
            StringComparer.Ordinal);

        foreach (var extra in result.ExtraFields.ToList())
        {
            if (!toFields.TryGetValue(extra.Key, out var target))
            {
                continue;
            }

            result.ExtraFields.Remove(extra);
            if (!FieldShape.SameShape(extra, target))
            {
                Rename(extra);
            }
        }

        foreach (var old in fromTemplate.Fields)
        {
            var hasValue = result.Values[old.Key] is not null;
            if (!toFields.TryGetValue(old.Key, out var target))
            {
                if (hasValue)
                {
                    result.ExtraFields.Add(old);
                    EnsureSection(old.Section);
                }

                continue;
            }

            if (hasValue && !FieldShape.SameShape(old, target))
            {
                Rename(old);
            }
        }

        return new UpgradeResult(result.Clone(), renamed);

        void Rename(FieldDefinition field)
        {
            var newKey = KeyRules.MakeUnique(field.Key, RenameSuffix, taken);
            taken.Add(newKey);
            var value = result.Values[field.Key];
            result.Values.Remove(field.Key);
            if (value is not null)
            {
                result.Values[newKey] = value;
            }

            result.ExtraFields.Add(field with { Key = newKey });
            EnsureSection(field.Section);
            renamed[field.Key] = newKey;
        }

        void EnsureSection(string key)
        {
            if (toSectionKeys.Contains(key) || result.ExtraSections.Any(s => s.Key == key))
            {
                return;
            }

            result.ExtraSections.Add(
                fromTemplate.Sections.FirstOrDefault(s => s.Key == key)
                ?? document.ExtraSections.FirstOrDefault(s => s.Key == key)
                ?? new SectionDefinition { Key = key, Title = key, Order = 1000 });
        }
    }
}
```

- [ ] **Step 4: Run to verify pass**

Run: `dotnet test tests/Vitals.Core.Tests`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add -A
git commit -m "feat(core): template upgrader keeps data and renames type conflicts

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 16: Review schedule

**Files:**
- Create: `src/Vitals.Core/Reviews/ReviewSchedule.cs`
- Test: `tests/Vitals.Core.Tests/Reviews/ReviewScheduleTests.cs`

- [ ] **Step 1: Write the failing tests**

```csharp
using Vitals.Core.Reviews;

namespace Vitals.Core.Tests.Reviews;

public class ReviewScheduleTests
{
    private static readonly DateTime Created = new(2026, 1, 1, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Uses_the_last_review_and_the_class_cycle()
    {
        var reviewed = new DateTime(2026, 8, 23, 15, 30, 0, DateTimeKind.Utc);
        Assert.Equal(new DateOnly(2026, 11, 21), ReviewSchedule.NextReviewDue(reviewed, Created, classCycleDays: 90, defaultCycleDays: 365));
    }

    [Fact]
    public void Falls_back_to_creation_date_when_never_reviewed()
    {
        Assert.Equal(new DateOnly(2026, 4, 1), ReviewSchedule.NextReviewDue(null, Created, classCycleDays: 90, defaultCycleDays: 365));
    }

    [Fact]
    public void Falls_back_to_the_default_cycle_without_a_class()
    {
        Assert.Equal(new DateOnly(2027, 1, 1), ReviewSchedule.NextReviewDue(null, Created, classCycleDays: null, defaultCycleDays: 365));
    }
}
```

- [ ] **Step 2: Run to verify failure**

Run: `dotnet test tests/Vitals.Core.Tests --filter FullyQualifiedName~ReviewScheduleTests`
Expected: build FAILS.

- [ ] **Step 3: Implement `src/Vitals.Core/Reviews/ReviewSchedule.cs`**

```csharp
namespace Vitals.Core.Reviews;

public static class ReviewSchedule
{
    /// <summary>
    /// NextReviewDue = (last review, or creation if never reviewed) + the class's review cycle,
    /// or the default cycle when the class has none. Components pass their system's class cycle.
    /// </summary>
    public static DateOnly NextReviewDue(DateTime? lastReviewedAtUtc, DateTime createdAtUtc, int? classCycleDays, int defaultCycleDays) =>
        DateOnly.FromDateTime(lastReviewedAtUtc ?? createdAtUtc).AddDays(classCycleDays ?? defaultCycleDays);
}
```

- [ ] **Step 4: Run to verify pass**

Run: `dotnet test tests/Vitals.Core.Tests`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add -A
git commit -m "feat(core): review schedule calculation

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 17: API host with OpenAPI, Scalar and the field-type catalog

**Files:**
- Create: `src/Vitals.Api/Vitals.Api.csproj`, `src/Vitals.Api/Program.cs`, `src/Vitals.Api/appsettings.json`, `src/Vitals.Api/appsettings.Development.json`, `src/Vitals.Api/Properties/launchSettings.json`
- Create: `tests/Vitals.Api.Tests/Vitals.Api.Tests.csproj`, `tests/Vitals.Api.Tests/FoundationEndpointsTests.cs`

- [ ] **Step 1: Generate projects**

```bash
dotnet new web -o src/Vitals.Api
dotnet new xunit -o tests/Vitals.Api.Tests
rm tests/Vitals.Api.Tests/UnitTest1.cs
dotnet sln Vitals.slnx add src/Vitals.Api/Vitals.Api.csproj tests/Vitals.Api.Tests/Vitals.Api.Tests.csproj
```

Expected: `dotnet new xunit` prints "Restore failed / Post action failed". Central package management is already on, and the template's package references carry versions. This message is harmless, because Step 4 replaces that csproj.

- [ ] **Step 2: Replace `src/Vitals.Api/Vitals.Api.csproj`**

```xml
<Project Sdk="Microsoft.NET.Sdk.Web">
  <ItemGroup>
    <PackageReference Include="Microsoft.AspNetCore.OpenApi" />
    <PackageReference Include="Scalar.AspNetCore" />
  </ItemGroup>
  <ItemGroup>
    <ProjectReference Include="..\Vitals.Core\Vitals.Core.csproj" />
  </ItemGroup>
</Project>
```

- [ ] **Step 3: Replace `src/Vitals.Api/Properties/launchSettings.json`**

```json
{
  "$schema": "https://json.schemastore.org/launchsettings.json",
  "profiles": {
    "https": {
      "commandName": "Project",
      "launchBrowser": true,
      "launchUrl": "scalar",
      "applicationUrl": "https://localhost:7180;http://localhost:5180",
      "environmentVariables": {
        "ASPNETCORE_ENVIRONMENT": "Development"
      }
    },
    "http": {
      "commandName": "Project",
      "launchBrowser": true,
      "launchUrl": "scalar",
      "applicationUrl": "http://localhost:5180",
      "environmentVariables": {
        "ASPNETCORE_ENVIRONMENT": "Development"
      }
    }
  }
}
```

- [ ] **Step 4: Replace `tests/Vitals.Api.Tests/Vitals.Api.Tests.csproj`**

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <IsPackable>false</IsPackable>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="coverlet.collector" />
    <PackageReference Include="Microsoft.AspNetCore.Mvc.Testing" />
    <PackageReference Include="Microsoft.NET.Test.Sdk" />
    <PackageReference Include="xunit" />
    <PackageReference Include="xunit.runner.visualstudio" />
  </ItemGroup>
  <ItemGroup>
    <Using Include="Xunit" />
  </ItemGroup>
  <ItemGroup>
    <ProjectReference Include="..\..\src\Vitals.Api\Vitals.Api.csproj" />
  </ItemGroup>
</Project>
```

- [ ] **Step 5: Write the failing tests** in `tests/Vitals.Api.Tests/FoundationEndpointsTests.cs`

```csharp
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Vitals.Api.Tests;

public class FoundationEndpointsTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task Health_reports_ok()
    {
        var health = await factory.CreateClient().GetFromJsonAsync<HealthResponse>("/api/v1/health");
        Assert.Equal("ok", health!.Status);
    }

    [Fact]
    public async Task Field_types_lists_every_registered_type()
    {
        var types = await factory.CreateClient().GetFromJsonAsync<List<FieldTypeSummary>>("/api/v1/field-types");
        Assert.Equal(17, types!.Count);
        Assert.Contains(types, t => t.Key == "secret" && t.IsSensitive);
        var list = types.Single(t => t.Key == "list");
        Assert.NotNull(list.SettingsSchema["properties"]?["itemType"]);
    }

    [Fact]
    public async Task OpenApi_document_is_published()
    {
        var response = await factory.CreateClient().GetAsync("/openapi/v1.json");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("/api/v1/field-types", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Scalar_reference_is_served_in_development()
    {
        var response = await factory.CreateClient().GetAsync("/scalar");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
```

- [ ] **Step 6: Run to verify failure**

Run: `dotnet test tests/Vitals.Api.Tests`
Expected: build FAILS (`HealthResponse`, `FieldTypeSummary` not found).

- [ ] **Step 7: Replace `src/Vitals.Api/Program.cs`**

```csharp
using System.Text.Json.Nodes;
using System.Text.Json.Schema;
using Scalar.AspNetCore;
using Vitals.Core.Fields;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddSingleton(FieldTypeRegistry.CreateDefault());

var app = builder.Build();

app.UseExceptionHandler();
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseHttpsRedirection();

// Phase 3 opens these to Administrators outside Development (spec section 3).
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

var api = app.MapGroup("/api/v1");

api.MapGet("/health", () => TypedResults.Ok(new HealthResponse("ok")))
    .WithName("GetHealth")
    .WithSummary("Reports that the API is running.");

api.MapGet("/field-types", (FieldTypeRegistry registry) => TypedResults.Ok(
        registry.All
            .OrderBy(t => t.DisplayName, StringComparer.OrdinalIgnoreCase)
            .Select(t => new FieldTypeSummary(
                t.Key,
                t.DisplayName,
                t.Description,
                t.IsSensitive,
                t.IsScalar,
                JsonSchemaExporter.GetJsonSchemaAsNode(FieldSettings.SerializerOptions, t.SettingsType)))
            .ToList()))
    .WithName("ListFieldTypes")
    .WithSummary("Lists the field types available to templates and records.");

app.Run();

public sealed record HealthResponse(string Status);

/// <param name="SettingsSchema">JSON Schema of the type's per-field settings (spec 4.4), for the template editor.</param>
public sealed record FieldTypeSummary(string Key, string DisplayName, string Description, bool IsSensitive, bool IsScalar, JsonNode SettingsSchema);

public partial class Program;
```

- [ ] **Step 8: Run to verify pass**

Run: `dotnet test Vitals.slnx`
Expected: PASS for both test projects.

- [ ] **Step 9: Smoke-test the running app**

```bash
dotnet run --project src/Vitals.Api --launch-profile http &
sleep 8
curl -s http://localhost:5180/api/v1/health
curl -s -o /dev/null -w "%{http_code}\n" http://localhost:5180/scalar
kill %1
```

Expected: `{"status":"ok"}`, then `200`.

- [ ] **Step 10: Commit**

```bash
git add -A
git commit -m "feat(api): API host with OpenAPI, Scalar, health and field-type catalog

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 18: README and final verification

**Files:**
- Create: `README.md`

- [ ] **Step 1: Write `README.md`**

````markdown
# VITALS

Vended and In-house Technology Asset Library System: one home for what an IT department knows about every system it runs.

## Requirements

- .NET 10 SDK (10.0.100 or later)
- Node.js 22+ (from Phase 5 of the Foundation, for the Angular client)

## Run

```bash
dotnet run --project src/Vitals.Api
```

The API reference (Scalar) opens at https://localhost:7180/scalar. The first time you use HTTPS on a machine, trust the development certificate:

```bash
dotnet dev-certs https --trust
```

## Test

```bash
dotnet test Vitals.slnx
```

## Layout

| Path | What it holds |
|---|---|
| `src/Vitals.Core` | Field types, templates, record documents, validation. No database or web code. |
| `src/Vitals.Api` | ASP.NET Core host and HTTP endpoints. |
| `tests/` | xUnit tests. |
| `docs/` | Build guide, design log, specs, plans and design samples. |

Design decisions are recorded in `docs/design-log.md`.
````

- [ ] **Step 2: Run the whole suite from clean**

```bash
dotnet clean Vitals.slnx && dotnet build Vitals.slnx && dotnet test Vitals.slnx
```

Expected: `Build succeeded` with 0 warnings and 0 errors, and all tests pass.

- [ ] **Step 3: Commit**

```bash
git add -A
git commit -m "docs: README with run and test commands

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

## Phase 1 exit criteria

- `dotnet build Vitals.slnx` reports 0 warnings and `dotnet test Vitals.slnx` is all green.
- The registry holds all 17 field types from spec 4.4. Each has tests for validation, plus normalization, search text, watched dates or index terms where the type has them.
- The document pipeline, projector, template validator, upgrader and review schedule match spec 4.2–4.4 and 4.6.
- `dotnet run --project src/Vitals.Api` serves `/api/v1/health`, `/api/v1/field-types`, `/openapi/v1.json` and `/scalar`.

## Next phases (separate plans, written when Phase 1 is merged)

2. **Persistence and projections:**
   - EF Core DbContext with the SQLite and SQL Server migration assemblies
   - the `Records`, `Templates`, `TemplateVersions`, lookups, settings, counters, `ExpiryWatches` and `FieldIndex` tables
   - the database implementation of `IFieldValidationContext`
   - the UTC converter
3. **API and local authentication:**
   - ASP.NET Core Identity, cookies and antiforgery
   - roles and policies
   - the record, template, knowledge-entry, review and link endpoints
   - concurrency stamps and ProblemDetails errors
   - build-time OpenAPI generation and Scalar gating
4. **Secrets, attachments and audit:**
   - AES-GCM secret values with the reveal audit
   - attachment storage with signature checks
   - the audit interceptor and explicit audit events
5. **Seeding and the Angular scaffold** (note: a seeded template may relabel a core field without restating its settings, but must keep the core type and section):
   - reference-data versioning, the admin account and sample data
   - the SpaProxy one-command start
   - an Angular standalone app with sign-in and an empty shell, using Direction A's tokens

## Divergences from this plan (recorded after execution)

Each batch was reviewed for code quality after implementation, and the reviews hardened the code beyond the samples above. The code in the repo is the source of truth. The main differences:

**Validation and keys**
- Key and host regexes end in `\z`, not `$`.
- IPv6 with brackets, ports or zone ids is rejected, and hosts whose last label is all digits are rejected.
- `Validators.CanonicalIp` is used for IP index terms.
- `MakeUnique` validates its inputs.

**Settings**
- Settings errors name the setting (`Unknown setting 'x'.` at `settings.x`).
- Options live in `FieldSettings.SerializerOptions`, with strict numbers and nullable annotations respected.
- `FieldTypeBase.TryGetSettings` exists.

**Rich text**
- Rich text goes through `RichTextSanitizer.Process`. It parses UTF-8 with a 2-second budget, checks depth exactly, and sanitizes the parsed document.
- Rejected input becomes a `{"rejected": ...}` marker, never raw HTML.
- URLs must use an allowed scheme, and `attachment:` must hold a GUID.
- The contents of script, style and similar elements are dropped.

**Field types**
- Object-shaped values have length limits (500, or 4,000 for notes).
- Attachment and record ids are canonical GUIDs.
- `TableColumn.Required` was removed.
- Tables may add columns but not remove them (`FieldShape` is directional).
- Unknown column or item types keep their data.

**Records and the upgrader**
- `RecordDocument` collections are null-safe, and `Clone` is a structural copy.
- `schemaVersion` is set by the server.
- Unknown-type values are read-only and carried forward.
- Record-only fields may not change type.
- The upgrader handles null entries, sections removed or added, and repeated upgrades.

**API**
- Contracts live in `Vitals.Api.Contracts`.
- Field-type summaries are built once at startup.
- `UseStatusCodePages` is on.
- The exception handler runs outside Development only.
- Production behaviour is tested.

## Carry-forward notes for Phases 2–5

- **Phase 2:** the `IFieldValidationContext` implementation is a preloaded snapshot. It covers environments, link types, the record's attachment ids, and the record ids the document references. Document whether code lookups ignore case.
- **Phase 2:** `ExpiryWatches` must not have a unique key on (RecordId, FieldKey, ItemId).
- **Phase 2/3:**
  - Validate `ReviewCycleDays` (1–3650) and the default review cycle.
  - `ReviewSchedule` expects UTC timestamps.
- **Phase 3:**
  - `upgrade-template` returns the upgraded record with its validation errors instead of refusing.
  - On upgrade, carry forward values of unknown types that become record-only.
  - Add a request body size limit and rate limiting on saves.
  - `VitalsJson.Options` needs a string-enum converter for read models.
  - Consider freezing `FieldTypeRegistry` after startup.
  - Use the 2 s rich text budget per document, not per value, if lists of rich text appear.
- **Phase 2:**
  - Cap labels, help text and section titles, or truncate `ExpiryWatches.Name`. A watched date's name can fall back to the field label.
  - Consider raising the 500-character limit for `url` and `contact.directoryUrl`; SharePoint and Teams links can be longer. Raising it later is safe.
- **Phase 2/3:** after a downgrade, a record-only list or table whose item or column type is unknown blocks saving that record with a 400. The stored values are still carried forward correctly. Fix: in `DocumentProcessor`, skip the settings check for a record-only field the stored record already had with the same type when `Understands` is false.
- **Phase 5:** a seeded template may relabel a core field without restating its settings, but must keep the core type and section.
