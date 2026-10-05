# VITALS Foundation, Phase 5b: the Angular client and one-command start. Implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ] `) syntax for tracking.

**Goal:** One command gives a running API that serves the Angular app (spec 2), and the app's foundation is in place for the record editor and viewer:
- `client/`: Angular 22 (the current major), standalone, signals, zoneless, strict TypeScript, no NgModules. A sign-in page and an empty signed-in shell (the rail with Dashboard, Systems, Knowledge and Search, and a top bar with the user and "Sign out"), styled with Direction A's tokens and self-hosted fonts. An auth guard, Angular's XSRF support with the API's cookie and header names, the antiforgery token fetched at startup and after signing in and out, and a 401 that sends the user to sign in.
- Types for the whole API generated with `openapi-typescript` from the build-time OpenAPI document, committed, with a check that they are up to date.
- `dotnet run --project src/Vitals.Api` starts the API and, through `Microsoft.AspNetCore.SpaProxy`, the Angular dev server, which sends `/api` to the API; the first run installs the client's packages. `dotnet publish` builds the client into `wwwroot`, where the API serves it, with `index.html` for the app's own routes but never for `/api`, `/openapi` or `/scalar`.
- Security headers on every response, and a Content-Security-Policy that allows no inline script in the app.
- `dotnet build` and `dotnet test` still need no Node.js.

**Architecture:**
- **API.** `SecurityHeaders` adds `nosniff`, `X-Frame-Options`, `Referrer-Policy` and a path-specific Content-Security-Policy to every response; Development stops redirecting to HTTPS, as spec 6 says (Task 1). `SpaHosting` serves `wwwroot` when it holds a built client and falls back to `index.html` through a route constraint that excludes the API and its reference (Task 2). The SpaProxy hosting startup comes from the launch profiles; `BuildTimeDocument.HostArguments` and the test factory keep it out of the build-time document run and the tests (Task 8). MSBuild targets run `npm ci` on the first `dotnet run` and build the client into the published `wwwroot` (Tasks 8–9).
- **Client.** `AuthService` holds the signed-in user in a signal and talks to `auth/antiforgery`, `auth/login`, `auth/logout` and `me`; `apiHttpProviders` configures `HttpClient` with the XSRF names and the 401 interceptor; guards protect the shell and keep signed-in users off the sign-in page (Tasks 5–7). `src/app/api/schema.d.ts` is generated (Task 4); `api/types.ts` names the schemas the app uses.
- **Tests.** API tests use a temporary `wwwroot` for the SPA. Client unit tests run with Vitest in Node (jsdom), the Angular 22 default: no browser needed.

**Tech Stack:**
- .NET side unchanged from Phase 5a (.NET 10, SDK 10.0.401, ASP.NET Core 10.0.12), plus `Microsoft.AspNetCore.SpaProxy` 10.0.12.
- Node.js 24.15 or later (or 22.22.3 or later; Angular 22's requirement), npm 11. Verified with Node 24.21.0 and npm 11.19.0.
- Angular 22.2.1 (`@angular/build`, `@angular/cli`, `@angular/common`, `@angular/compiler`, `@angular/compiler-cli`, `@angular/core`, `@angular/platform-browser`, `@angular/router`), TypeScript 6.0.3, RxJS 7.8.2, tslib 2.8.1.
- Vitest 5.0.3 with jsdom 30.1.2 (the Angular 22 default runner), ESLint 10.12.0 with angular-eslint 22.5.0, typescript-eslint 8.69.0, @eslint/js 10.0.1.
- openapi-typescript 7.13.0. Fonts: @fontsource/barlow-condensed, @fontsource/martian-mono, @fontsource/public-sans 5.3.0 (SIL Open Font License 1.1).
- Smoke tests use `curl`, `jq` and `openssl`.

**Spec:** `docs/superpowers/specs/2026-10-03-vitals-foundation-design.md`, sections 2, 3 (layout, one command, publish, first run, build-time OpenAPI, client types, scaffold), 5 (antiforgery), 6 (HTTPS outside Development) and 11. **Design:** `docs/design-samples/direction-a-nameplate.html` (approved; its token block and fonts), `docs/design-samples/content-brief.md` (voice). **Design log:** `docs/design-log.md` ("Visual design: Direction A … its token block is the starting point for the Angular theme"). **Previous plans (binding notes, mapped to tasks below):**
- `docs/superpowers/plans/2026-10-04-foundation-phase-3a-host-auth.md`: "Later phases" (Phase 5), "Deployment, deferred"
- `docs/superpowers/plans/2026-10-04-foundation-phase-3b-endpoints.md`: "Next: Phase 4" (Phase 5) and "Notes for Phase 4 and Phase 5"
- `docs/superpowers/plans/2026-10-04-foundation-phase-4a-audit-and-secrets.md`, `…-4b-attachments.md`: "Next: Phase 5"
- `docs/superpowers/plans/2026-10-04-foundation-phase-5a-seeding.md`: "Next: Phase 5b"

**Out of scope:** the record editor and viewer and every other screen (sub-project 2), Playwright end-to-end tests (sub-project 2), a theme switcher, exports, search, dashboard and reminders, SSO.

---

## Binding notes handled here

| Note (source) | Where |
|---|---|
| `client/`: Angular current major, standalone components, signals, no NgModules (spec 3) | Task 3, Decision 1 |
| Scaffold: standalone bootstrap, routing, a sign-in page and an empty shell (spec 3) | Tasks 3, 6, 7 |
| One command: `dotnet run --project src/Vitals.Api`; in Development SpaProxy starts the Angular dev server (`npm start`), which proxies `/api` to the API (spec 3) | Task 8, Decision 7 |
| SpaProxy skipped under `GetDocument.Insider` / `BuildTimeDocument.IsGenerating` (spec 3; 3a; 3b) and in Testing | Task 8 (`HostingStartupTests`), Decision 8 |
| First run: an MSBuild target runs `npm install` in `client/` when `node_modules` is missing (spec 3) | Task 8 (`npm ci`, under `dotnet run` only), Decision 9 |
| `dotnet publish` runs the Angular production build and copies it into `wwwroot` (spec 3) | Task 9 |
| `dotnet build` and `dotnet test` must not need Node.js or `client/node_modules` (this phase's brief) | Decision 9; Task 10 builds and tests with Node off the `PATH` |
| `openapi-typescript` from the build-time document `artifacts/openapi/Vitals.Api.json` into `client/src/app/api/schema.d.ts` by an npm script (spec 3; 3a; 3b) | Task 4, Decision 3 |
| Check that `values` and `settings` come out as open objects, and that 409s expose `currentConcurrencyStamp` and `currentVersion` (3b) | Task 4, Step 4 |
| Antiforgery: Angular's XSRF support, cookie `XSRF-TOKEN`, header `X-XSRF-TOKEN`; `GET auth/antiforgery` at startup and right after sign-in and sign-out (spec 5, 11; 3a) | Task 5 (`xsrf.spec.ts`, `auth.service.spec.ts`), Decision 4 |
| Services use `httpResource`/`resource` for reads and `HttpClient` for writes (spec 3) | Decision 4: the scaffold has no feature reads; the session check is a startup step |
| Security headers such as `X-Content-Type-Options: nosniff` when the SPA is served (3a; 3b; 4a; 4b) | Task 1, Decision 12 |
| HTTPS redirection and HSTS outside Development (spec 6) | Task 1: Development no longer redirects (the dev server's proxy talks HTTP) |
| Direction A's token block is the starting point for the Angular theme (design log); fonts Barlow Condensed, Martian Mono, Public Sans | Task 3 (`tokens.css`, `@fontsource`), Decision 6 |
| Keep `appsettings.Development.json` out of the published output (5a "Next") | Task 9 |
| Reveal is a POST with the antiforgery header; uploads send `X-XSRF-TOKEN` (4a; 4b) | Task 5: Angular sends the header on every POST, PUT and DELETE to a relative URL, `FormData` included; the screens come in sub-project 2 |
| The first SQL Server run on a Windows machine (2a; 3a; 3b; 4a; 4b; 5a) | Still open; carried in the exit criteria |

## Decisions this plan makes (not settled by the spec or the design log)

Log these in `docs/design-log.md` when the phase is merged.

1. **Angular 22, the current major.** Standalone and zoneless (the Angular 22 default: no `zone.js`), strict TypeScript and strict templates, OnPush components, signals for state, no NgModules and no `@angular/forms` (the two sign-in inputs bind to signals). Vitest in Node with jsdom is Angular 22's default runner, so unit tests need no browser. Lint is angular-eslint's recommended rules plus its template accessibility rules. Angular 22 needs Node.js 24.15 or later (or 22.22.3 or later); the README says so.
2. **Exact versions.** `package.json` pins every direct dependency exactly and `package-lock.json` is committed; `npm ci` installs it, both on the first `dotnet run` and on publish. openapi-typescript 7.13.0 declares TypeScript 5 as a peer, so an npm `overrides` entry lets it use the workspace's TypeScript 6; its output is identical to the CLI's.
3. **Generated types.** `scripts/api-types.mjs` produces exactly what the openapi-typescript CLI writes, and either writes `src/app/api/schema.d.ts` (`npm run generate:api`) or fails when the committed file differs (`npm run check:api`), so generating and checking can never disagree. The generated file is committed and excluded from lint. `api/types.ts` names the schemas the app uses (`Schemas['MeResponse']`) and the base path.
4. **The session.** `AuthService` keeps the signed-in user in a signal and nothing in browser storage (the sign-in cookie is HttpOnly). An app initializer fetches the antiforgery token and then `me`; it never fails, so an API that can't be reached means "signed out". Signing in fetches a token, posts `auth/login`, and fetches a token again (the login response already carries one; spec 11); signing out posts `auth/logout` and fetches a token for the signed-out visitor. The session's own requests carry `SESSION_REQUEST`; for every other request a 401 forgets the user and opens `/sign-in?returnUrl=…`, and the return URL must be a path inside the app. The session check uses `HttpClient` in the initializer (the guard needs an answer before the first screen); feature reads from sub-project 2 on use `httpResource`.
5. **Routes.** `/sign-in` (for signed-out visitors only) and the shell (for signed-in users) with `/dashboard` (the start page), `/systems`, `/knowledge` and `/search` as placeholders; anything else goes to the start page. The selector prefix is `app`.
6. **Styling.** `client/src/styles/tokens.css` is the sample's token block, copied unchanged: light by default, dark when the system prefers it unless `<html data-theme="light">`, or with `<html data-theme="dark">` (a theme switcher comes later). `base.css` carries the sample's base rules and buttons; the sign-in page and the shell style themselves with the tokens in their own component styles, following the sample's rail, top bar and nameplate. The fonts come from `@fontsource` in the weights the sample uses and are served by VITALS itself, so no font request leaves the server. The sign-in page isn't in the samples; it uses the sample's nameplate vocabulary (the dark plate, the amber rule). **For the product owner:** spec 2 lists "any styled UI" as a non-goal of the Foundation and spec 3 asks for minimal structural CSS until a design is approved. Direction A has since been approved, and this phase applies only its tokens and the sample's own shell; but the sign-in page has no approved sample, so Michael reviews the running sign-in page and shell before the phase merges (exit criteria), as the design rule requires.
7. **One command.** Both launch profiles turn on SpaProxy (`ASPNETCORE_HOSTINGSTARTUPASSEMBLIES=Microsoft.AspNetCore.SpaProxy`), which starts `npm start` with the API and redirects the API's `/` to the dev server on http://localhost:4200 once it answers. The `http` profile is now the first, so a fresh clone needs no development certificate. Development no longer redirects to HTTPS (spec 6 asks for it outside Development only), so the dev server's proxy reaches the API over plain HTTP and the cookies are not Secure there. The proxy targets the HTTP address in `ASPNETCORE_URLS` (a wildcard address is reached as localhost), or http://localhost:5180.
8. **No dev server outside `dotnet run`.** SpaProxy is a hosting startup, and its settings (`spa.proxy.json`) are copied next to the API and next to the tests. While the build writes the OpenAPI document, `Program.cs` adds `--preventHostingStartup=true` to the host's arguments (without it, a shell that has the variable set registers SpaProxy during the build); the test factory sets the same switch.
9. **`npm ci` only where Node.js is needed.** The install runs before `ComputeRunArguments`, which only `dotnet run` executes, when `client/package-lock.json` is newer than `client/node_modules/.package-lock.json` (MSBuild `Inputs`/`Outputs`): on the first run, after a pull that changed the lockfile, and after an install that stopped halfway (npm writes that file last). `dotnet build` and `dotnet test` never run npm, so CI and the .NET tests need no Node.js. Visual Studio and Rider don't run that target: run `npm ci` in `client/` once, and after the lockfile changes. Without Node.js, `dotnet run` and `dotnet publish` stop with a message that says so.
10. **Publishing.** `dotnet publish` runs `npm ci` (if needed) and `npm run build` in `client/`, and adds `client/dist/vitals/browser/**` to the published files under `wwwroot/`, with `3rdpartylicenses.txt` (the packages' licences, the fonts' among them). `npm run build` also checks that `index.html` has no inline script or event handler (Angular's critical-CSS inlining adds one, so `angular.json` turns it off). `appsettings.Development.json` is not published.
11. **Serving the client.** Only when `wwwroot/index.html` exists: static files, then a fallback to `index.html` for GET and HEAD on paths without a file extension whose first segment isn't `api`, `openapi` or `scalar` (route constraint `spaRoute`), so those keep their 404 problems. `index.html` is `no-cache`; files with Angular's content hash in their names are cached for a year (`immutable`).
12. **Security headers.** Every response: `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: same-origin`, and a Content-Security-Policy. The app: `default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; font-src 'self'; connect-src 'self'; object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'`; inline styles are allowed because Angular adds component styles that way (a nonce can replace it later). `/api` and `/openapi`: `default-src 'none'; frame-ancestors 'none'`. `/scalar`: the app's policy plus inline scripts and fonts from fonts.scalar.com, checked in a browser. A header an endpoint sets itself is kept (the attachment download's sandbox). Accepted: in Development, the developer exception page gets the same policy, so on `/api` it shows unstyled.
13. **Accepted gaps for sub-project 2:** a stale antiforgery token (400) isn't refreshed and retried; a 401 from a request made during the very first navigation would return to `/` rather than the deep link (no such request exists yet).

## Conventions for every task

- Run all commands from the repo root `/Users/blackmetallic/Development/VITALS`, on a branch made from `main` after Phase 5a was merged (for example `feature/foundation-phase-5b`); commands for the client say `cd client` (a subshell, so the next block starts at the root again).
- Start every shell with `export PATH="$HOME/.dotnet:$PATH" DOTNET_CLI_TELEMETRY_OPTOUT=1`, and make sure `node --version` is 24.15 or later (`nvm install 24 && nvm use 24`). The command blocks below assume both.
- `TreatWarningsAsErrors` is on for .NET; ESLint must report nothing. Fix warnings; never suppress them.
- Commit with `git add` and explicit file paths. Never use `git add -A` or `git add .`.
- Commit messages end with the trailer line `Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>`.
- No migrations in this phase. `src/Vitals.Api/appsettings*.json` use CRLF line endings; keep them.
- Namespaces: `Vitals.Api.Http`, `Vitals.Api.Hosting`; tests in `Vitals.Api.Tests`. Client files: `client/src/app/<area>/`, one component per file, kebab-case file names without type suffixes (`sign-in.ts`), as Angular 22 generates.
- Expected test counts. At the start: `Vitals.Core.Tests` 429, `Vitals.Data.Tests` 550, `Vitals.Api.Tests` 563 (Phase 5a's counts as planned; if review changed them, add this phase's deltas instead: Api +11 in Task 1, +30 in Task 2, +2 in Task 8). Core and Data do not change in this phase. The client has no tests before Task 3.
- When a step says "replace", the text to find occurs exactly once in the file.

## File map (created or changed in this phase)

```
README.md                                                     the one command, Node.js, the client, publishing, headers
Directory.Packages.props                                      + Microsoft.AspNetCore.SpaProxy
src/Vitals.Api/Vitals.Api.csproj                              SpaProxy settings; npm ci on first run; publish the client
src/Vitals.Api/Properties/launchSettings.json                 http first; SpaProxy on in both profiles
src/Vitals.Api/Program.cs                                     host arguments, headers, HTTPS outside Development, the client
src/Vitals.Api/Hosting/BuildTimeDocument.cs                   + HostArguments
src/Vitals.Api/Hosting/SpaHosting.cs                          static files and the index.html fallback
src/Vitals.Api/Http/SecurityHeaders.cs                        the headers and policies
tests/Vitals.Api.Tests/{SecurityHeadersTests,SpaHostingTests,HostingStartupTests}.cs
tests/Vitals.Api.Tests/Support/VitalsApiFactory.cs            + no hosting startups
client/package.json, package-lock.json, angular.json, tsconfig.json, tsconfig.app.json, tsconfig.spec.json
client/eslint.config.js, .editorconfig, .gitignore, proxy.conf.mjs, public/favicon.svg
client/scripts/api-types.mjs, scripts/check-index.mjs
client/src/index.html, main.ts, styles.css, styles/tokens.css, styles/base.css
client/src/app/app.ts, app.config.ts, app.routes.ts, app.spec.ts
client/src/app/api/schema.d.ts (generated), api/types.ts
client/src/app/auth/auth.service.ts, auth-error.interceptor.ts, auth.guard.ts (+ .spec.ts each), xsrf.spec.ts
client/src/app/sign-in/sign-in.ts, sign-in.spec.ts
client/src/app/shell/shell.ts, shell.spec.ts, placeholder.ts
```

---

### Task 1: Security headers, and plain HTTP in Development

Every response gets the headers of Decision 12. Development stops redirecting to HTTPS, which spec 6 only asks for outside Development: the Angular dev server's proxy (Task 8) talks to the API over HTTP. Nothing serves the app yet, so the app's policy is checked on a 404.

**Files:**
- Create: `src/Vitals.Api/Http/SecurityHeaders.cs`
- Modify: `src/Vitals.Api/Program.cs`
- Create (tests): `tests/Vitals.Api.Tests/SecurityHeadersTests.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Api.Tests/SecurityHeadersTests.cs`:

```csharp
using System.Net;
using Vitals.Api.Http;
using Vitals.Api.Tests.Support;

namespace Vitals.Api.Tests;

public class SecurityHeadersTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Fact]
    public async Task Api_responses_may_load_nothing()
    {
        var response = await new ApiSession(factory).Client.GetAsync("/api/v1/health");

        Assert.Equal(SecurityHeaders.ApiPolicy, Header(response, "Content-Security-Policy"));
        Assert.Equal("nosniff", Header(response, "X-Content-Type-Options"));
        Assert.Equal("DENY", Header(response, "X-Frame-Options"));
        Assert.Equal("same-origin", Header(response, "Referrer-Policy"));
    }

    [Fact]
    public async Task Other_paths_get_the_apps_policy_even_when_they_fail()
    {
        var response = await new ApiSession(factory).Client.GetAsync("/systems");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(SecurityHeaders.AppPolicy, Header(response, "Content-Security-Policy"));
        Assert.Equal("nosniff", Header(response, "X-Content-Type-Options"));
        Assert.Equal("DENY", Header(response, "X-Frame-Options"));
    }

    [Theory]
    [InlineData("/scalar/", SecurityHeaders.ReferencePolicy)]
    [InlineData("/openapi/v1.json", SecurityHeaders.ApiPolicy)]
    public async Task The_api_reference_may_run_its_inline_scripts_and_nothing_else(string path, string policy)
    {
        var response = await new ApiSession(factory.With(("Api:PublishReference", "Everyone"))).Client.GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(policy, Header(response, "Content-Security-Policy"));
        Assert.Equal("nosniff", Header(response, "X-Content-Type-Options"));
    }

    [Theory]
    [InlineData("/", SecurityHeaders.AppPolicy)]
    [InlineData("/systems/42", SecurityHeaders.AppPolicy)]
    [InlineData("/apis", SecurityHeaders.AppPolicy)]
    [InlineData("/api/v1/me", SecurityHeaders.ApiPolicy)]
    [InlineData("/openapi/v1.json", SecurityHeaders.ApiPolicy)]
    [InlineData("/scalar", SecurityHeaders.ReferencePolicy)]
    public void Each_path_gets_its_policy(string path, string policy) => Assert.Equal(policy, SecurityHeaders.PolicyFor(path));

    [Fact]
    public void The_apps_policy_runs_no_inline_script_and_cannot_be_framed()
    {
        Assert.Contains("script-src 'self';", SecurityHeaders.AppPolicy, StringComparison.Ordinal);
        Assert.Contains("frame-ancestors 'none'", SecurityHeaders.AppPolicy, StringComparison.Ordinal);
        Assert.Contains("object-src 'none'", SecurityHeaders.AppPolicy, StringComparison.Ordinal);
        Assert.Contains("frame-ancestors 'none'", SecurityHeaders.ReferencePolicy, StringComparison.Ordinal);
        Assert.Contains("connect-src 'self'", SecurityHeaders.ReferencePolicy, StringComparison.Ordinal);
    }

    private static string? Header(HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues(name, out var values) ? string.Join(", ", values) : null;
}
```

- [ ] **Step 2: Run them to see them fail**

```bash
dotnet build tests/Vitals.Api.Tests 2>&1 | grep -E "error" | sort -u | head -2
```

Expected: `error CS0103: The name 'SecurityHeaders' does not exist in the current context`.

- [ ] **Step 3: Implement**

Create `src/Vitals.Api/Http/SecurityHeaders.cs`:

```csharp
namespace Vitals.Api.Http;

/// <summary>
/// Headers that tell the browser what VITALS's responses may do. Every response gets <c>X-Content-Type-Options:
/// nosniff</c>, <c>X-Frame-Options: DENY</c>, <c>Referrer-Policy: same-origin</c> and a Content-Security-Policy:
/// <list type="bullet">
/// <item>the app's pages and files may load scripts, fonts, images and data only from VITALS itself (Angular adds
/// component styles inline, so styles may be inline);</item>
/// <item>API responses, the OpenAPI document included, may load nothing;</item>
/// <item>the API reference (Scalar) may also run its inline scripts and load its fonts from fonts.scalar.com, but still
/// talks only to VITALS and can't be framed.</item>
/// </list>
/// A header an endpoint sets itself (an attachment download's sandbox) is kept.
/// </summary>
public static class SecurityHeaders
{
    public const string AppPolicy =
        "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; font-src 'self'; "
        + "connect-src 'self'; object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'";

    public const string ApiPolicy = "default-src 'none'; frame-ancestors 'none'";

    public const string ReferencePolicy =
        "default-src 'self'; script-src 'self' 'unsafe-inline'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; "
        + "font-src 'self' data: https://fonts.scalar.com; connect-src 'self'; object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'";

    /// <summary>Call first, so every response, errors included, carries the headers.</summary>
    public static IApplicationBuilder UseVitalsSecurityHeaders(this IApplicationBuilder app) =>
        app.Use((context, next) =>
        {
            context.Response.OnStarting(() =>
            {
                var headers = context.Response.Headers;
                headers.TryAdd("X-Content-Type-Options", "nosniff");
                headers.TryAdd("X-Frame-Options", "DENY");
                headers.TryAdd("Referrer-Policy", "same-origin");
                headers.TryAdd("Content-Security-Policy", PolicyFor(context.Request.Path));

                return Task.CompletedTask;
            });
            return next(context);
        });

    /// <summary>The Content-Security-Policy for a path: the reference's for /scalar, the API's for /api and /openapi, the app's for the rest.</summary>
    public static string PolicyFor(PathString path) =>
        path.StartsWithSegments("/scalar") ? ReferencePolicy
        : path.StartsWithSegments("/api") || path.StartsWithSegments("/openapi") ? ApiPolicy
        : AppPolicy;
}
```

In `src/Vitals.Api/Program.cs`, replace:

```csharp
// Development gets the developer exception page; everywhere else unhandled errors become ProblemDetails without details.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler();
    app.UseHsts();
}

app.UseStatusCodePages();
app.UseHttpsRedirection();
app.UseAuthentication();
```

with:

```csharp
app.UseVitalsSecurityHeaders();

// Development gets the developer exception page and plain HTTP (the Angular dev server's proxy talks to the API over
// HTTP); everywhere else unhandled errors become ProblemDetails without details, and HTTPS is required (spec 6).
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler();
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseStatusCodePages();
app.UseAuthentication();
```

- [ ] **Step 4: Run the tests**

```bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\(" ; dotnet test tests/Vitals.Api.Tests --no-build 2>&1 | grep -E "Passed!|Failed!"
```

Expected: `0 Warning(s)`, `0 Error(s)`, and `Passed!  - Failed:     0, Passed:   574, Skipped:     0, Total:   574`. The attachment tests still find the download's own sandboxing policy, once (`Assert.Single`): the middleware never replaces a header an endpoint set.

- [ ] **Step 5: Commit**

```bash
git add src/Vitals.Api/Http/SecurityHeaders.cs src/Vitals.Api/Program.cs tests/Vitals.Api.Tests/SecurityHeadersTests.cs
git commit -m "feat(api): security headers on every response; plain HTTP in Development

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 2: Serving the built client

`SpaHosting` serves `wwwroot` and falls back to `index.html` (Decision 11), only when a built client is there. The tests give their host a temporary `wwwroot` with an `index.html`, a hashed script and an icon.

**Files:**
- Create: `src/Vitals.Api/Hosting/SpaHosting.cs`
- Modify: `src/Vitals.Api/Program.cs`
- Create (tests): `tests/Vitals.Api.Tests/SpaHostingTests.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Api.Tests/SpaHostingTests.cs`:

```csharp
using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Vitals.Api.Hosting;
using Vitals.Api.Http;
using Vitals.Api.Tests.Support;

namespace Vitals.Api.Tests;

/// <summary>A published client: index.html and a script in a wwwroot of the test's own.</summary>
public sealed class SpaHostingTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>, IDisposable
{
    private const string IndexHtml = "<!doctype html><html><head><title>VITALS</title></head><body><app-root></app-root><script src=\"main-ABCD1234.js\" type=\"module\"></script></body></html>";

    private readonly string _webRoot = CreateWebRoot();

    public void Dispose() => Directory.Delete(_webRoot, recursive: true);

    private static string CreateWebRoot()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"vitals-test-wwwroot-{Guid.CreateVersion7():N}");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, SpaHosting.IndexFile), IndexHtml);
        File.WriteAllText(Path.Combine(folder, "main-ABCD1234.js"), "console.log('VITALS');");
        File.WriteAllText(Path.Combine(folder, "favicon.svg"), "<svg xmlns=\"http://www.w3.org/2000/svg\"/>");
        return folder;
    }

    private WebApplicationFactory<Program> Published() => factory.WithWebHostBuilder(builder => builder.UseWebRoot(_webRoot));

    private HttpClient Client() => new ApiSession(Published()).Client;

    [Theory]
    [InlineData("/")]
    [InlineData("/sign-in")]
    [InlineData("/systems/0199b1a0-0000-7000-8000-000000000001")]
    [InlineData("/apis")]
    public async Task The_app_answers_its_own_routes_with_index_html(string path)
    {
        var response = await Client().GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(IndexHtml, await response.Content.ReadAsStringAsync());
        Assert.Equal("no-cache", response.Headers.CacheControl?.ToString());
    }

    [Fact]
    public async Task The_apps_files_are_served()
    {
        var script = await Client().GetAsync("/main-ABCD1234.js");
        var icon = await Client().GetAsync("/favicon.svg");

        Assert.Equal((HttpStatusCode.OK, "text/javascript"), (script.StatusCode, script.Content.Headers.ContentType?.MediaType));
        Assert.Equal("public, max-age=31536000, immutable", script.Headers.CacheControl?.ToString());
        Assert.Equal(HttpStatusCode.OK, icon.StatusCode);
        Assert.Null(icon.Headers.CacheControl);
    }

    [Theory]
    [InlineData("index.html", "no-cache")]
    [InlineData("main-NMDA75MU.js", "public, max-age=31536000, immutable")]
    [InlineData("styles-62Z5FNFM.css", "public, max-age=31536000, immutable")]
    [InlineData("public-sans-latin-400-normal-AB12CD34.woff2", "public, max-age=31536000, immutable")]
    [InlineData("favicon.svg", null)]
    [InlineData("main.js", null)]
    public void Hashed_files_are_cached_for_a_year_and_index_html_never(string fileName, string? cacheControl) =>
        Assert.Equal(cacheControl, SpaHosting.CacheControlFor(fileName));

    [Fact]
    public async Task Only_reads_get_the_app()
    {
        var response = await Client().PostAsync("/sign-in", content: null);

        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
    }

    [Theory]
    [InlineData("/api/v1/nope")]
    [InlineData("/api/v2/systems")]
    [InlineData("/api")]
    [InlineData("/API/v1/nope")]
    [InlineData("/openapi/v2.json")]
    [InlineData("/scalar/nope")]
    public async Task The_api_and_its_reference_keep_their_404s(string path)
    {
        var response = await Client().GetAsync(path);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.NotEqual("text/html", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task An_unknown_api_route_is_still_a_problem_details_404()
    {
        var response = await Client().GetAsync("/api/v1/nope");

        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task A_missing_file_is_404_not_the_app()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await Client().GetAsync("/main-MISSING.js")).StatusCode);
    }

    [Fact]
    public async Task Without_a_published_client_nothing_is_served()
    {
        var response = await new ApiSession(factory).Client.GetAsync("/systems");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("/api")]
    [InlineData("/API/v1/systems")]
    [InlineData("openapi/v1.json")]
    [InlineData("/scalar")]
    public void Reserved_paths_are_recognised(string path) => Assert.True(SpaHosting.IsReserved(path));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("/apis")]
    [InlineData("systems/api")]
    public void Other_paths_belong_to_the_app(string? path) => Assert.False(SpaHosting.IsReserved(path));

    [Fact]
    public async Task The_app_may_only_run_its_own_scripts()
    {
        var response = await Client().GetAsync("/systems");

        Assert.Equal(SecurityHeaders.AppPolicy, Header(response, "Content-Security-Policy"));
        Assert.Equal("nosniff", Header(response, "X-Content-Type-Options"));
        Assert.Equal("DENY", Header(response, "X-Frame-Options"));
        Assert.Equal("same-origin", Header(response, "Referrer-Policy"));
    }

    private static string? Header(HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues(name, out var values) ? string.Join(", ", values) : null;
}
```

- [ ] **Step 2: Run them to see them fail**

```bash
dotnet build tests/Vitals.Api.Tests 2>&1 | grep -E "error" | sort -u | head -2
```

Expected: `error CS0103: The name 'SpaHosting' does not exist in the current context`.

- [ ] **Step 3: Implement**

Create `src/Vitals.Api/Hosting/SpaHosting.cs`:

```csharp
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.FileProviders;

namespace Vitals.Api.Hosting;

/// <summary>
/// Serves the Angular client that <c>dotnet publish</c> puts in wwwroot (spec 3): its files, and index.html for every
/// other path without a file extension, so a deep link such as /systems/42 opens the app there. Paths under /api,
/// /openapi and /scalar never fall back to the app: they keep their own 404s. Without a built client in wwwroot (dotnet
/// run in Development, where SpaProxy starts the Angular dev server, and the tests) nothing is served. index.html is
/// never cached, so a new release is picked up at once; files whose names carry the build's content hash
/// (<c>main-NMDA75MU.js</c>) are cached for a year. Only GET and HEAD get index.html.
/// </summary>
public static partial class SpaHosting
{
    public const string RouteConstraint = "spaRoute";

    public const string IndexFile = "index.html";

    /// <summary>First path segments the app never answers.</summary>
    public static IReadOnlyList<string> ReservedSegments { get; } = ["api", "openapi", "scalar"];

    public static IServiceCollection AddVitalsSpa(this IServiceCollection services) =>
        services.Configure<RouteOptions>(options => options.SetParameterPolicy<SpaRouteConstraint>(RouteConstraint));

    /// <summary>True when the path's first segment belongs to the API or its reference.</summary>
    public static bool IsReserved(string? path)
    {
        var first = (path ?? string.Empty).TrimStart('/').Split('/', 2)[0];
        return ReservedSegments.Contains(first, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>The client's files. Call before authentication: they are public, like the sign-in page they make up.</summary>
    public static WebApplication UseVitalsSpaFiles(this WebApplication app)
    {
        if (HasClient(app))
        {
            app.UseStaticFiles(new StaticFileOptions { OnPrepareResponse = SetCaching });
        }

        return app;
    }

    /// <summary>index.html for the app's own routes. Call after the API's endpoints.</summary>
    public static WebApplication MapVitalsSpa(this WebApplication app)
    {
        if (HasClient(app))
        {
            app.MapFallbackToFile($"{{*path:nonfile:{RouteConstraint}}}", IndexFile, new StaticFileOptions { OnPrepareResponse = SetCaching })
                .WithMetadata(new HttpMethodMetadata([HttpMethods.Get, HttpMethods.Head]));
        }

        return app;
    }

    private static bool HasClient(WebApplication app) =>
        app.Environment.WebRootFileProvider is not NullFileProvider && app.Environment.WebRootFileProvider.GetFileInfo(IndexFile).Exists;

    /// <summary>The Cache-Control a file of the client gets: none for index.html, a year for hashed names, the browser's own rules otherwise.</summary>
    public static string? CacheControlFor(string fileName) =>
        string.Equals(fileName, IndexFile, StringComparison.OrdinalIgnoreCase) ? "no-cache"
        : HashedName().IsMatch(fileName) ? "public, max-age=31536000, immutable"
        : null;

    private static void SetCaching(StaticFileResponseContext context)
    {
        if (CacheControlFor(context.File.Name) is { } cacheControl)
        {
            context.Context.Response.Headers.CacheControl = cacheControl;
        }
    }

    /// <summary>The Angular build's output hashing: a dash and 8 upper-case letters or digits before the extension.</summary>
    [GeneratedRegex("-[A-Z0-9]{8}\\.[a-z0-9]+$")]
    private static partial Regex HashedName();
}

/// <summary>Matches a catch-all route value that is not under /api, /openapi or /scalar.</summary>
public sealed class SpaRouteConstraint : IRouteConstraint
{
    public bool Match(HttpContext? httpContext, IRouter? route, string routeKey, RouteValueDictionary values, RouteDirection routeDirection) =>
        !SpaHosting.IsReserved(values.TryGetValue(routeKey, out var value) ? value as string : null);
}
```

In `src/Vitals.Api/Program.cs`, replace:

```csharp
builder.Services.AddVitalsRequestLimits();
```

with:

```csharp
builder.Services.AddVitalsRequestLimits();
builder.Services.AddVitalsSpa();
```

In `src/Vitals.Api/Program.cs`, replace:

```csharp
app.UseStatusCodePages();
app.UseAuthentication();
```

with:

```csharp
app.UseStatusCodePages();
app.UseVitalsSpaFiles();
app.UseAuthentication();
```

In `src/Vitals.Api/Program.cs`, replace:

```csharp
api.MapAttachmentEndpoints();

app.Run();
```

with:

```csharp
api.MapAttachmentEndpoints();

// The published Angular client, for every other path that has no file extension.
app.MapVitalsSpa();

app.Run();
```

- [ ] **Step 4: Run the tests**

```bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\(" ; dotnet test tests/Vitals.Api.Tests --no-build 2>&1 | grep -E "Passed!|Failed!"
```

Expected: `0 Warning(s)`, `0 Error(s)`, and `Passed!  - Failed:     0, Passed:   604, Skipped:     0, Total:   604`. `EndpointProtectionTests` still passes: the fallback's pattern doesn't start with `api/v1`, and the default test host has no `wwwroot`, so the fallback isn't even mapped.

- [ ] **Step 5: Commit**

```bash
git add src/Vitals.Api/Hosting/SpaHosting.cs src/Vitals.Api/Program.cs tests/Vitals.Api.Tests/SpaHostingTests.cs
git commit -m "feat(api): serve the built client with an index.html fallback outside the API

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 3: The Angular workspace

The workspace, written out in full rather than generated, so every setting is the one verified here: exact versions (Decision 2), strict compiler options, Vitest, angular-eslint, critical-CSS inlining off (Decision 10). Then the theme: Direction A's token block, base styles and fonts (Decision 6), and a root component that only hosts the router.

**Files:**
- Create: `client/package.json`, `client/package-lock.json` (by npm), `client/angular.json`, `client/tsconfig.json`, `client/tsconfig.app.json`, `client/tsconfig.spec.json`, `client/eslint.config.js`, `client/.editorconfig`, `client/.gitignore`, `client/scripts/check-index.mjs`, `client/public/favicon.svg`
- Create: `client/src/index.html`, `client/src/main.ts`, `client/src/styles.css`, `client/src/styles/tokens.css`, `client/src/styles/base.css`, `client/src/app/app.ts`, `client/src/app/app.config.ts`, `client/src/app/app.routes.ts`
- Create (tests): `client/src/app/app.spec.ts`

- [ ] **Step 1: The workspace files**

Create `client/package.json`:

```json
{
  "name": "vitals-client",
  "version": "0.0.0",
  "private": true,
  "engines": {
    "node": "^22.22.3 || ^24.15.0 || >=26.0.0"
  },
  "scripts": {
    "ng": "ng",
    "start": "ng serve",
    "build": "ng build && node scripts/check-index.mjs",
    "test": "ng test --watch=false",
    "lint": "ng lint",
    "generate:api": "node scripts/api-types.mjs",
    "check:api": "node scripts/api-types.mjs --check"
  },
  "dependencies": {
    "@angular/common": "22.2.1",
    "@angular/compiler": "22.2.1",
    "@angular/core": "22.2.1",
    "@angular/platform-browser": "22.2.1",
    "@angular/router": "22.2.1",
    "@fontsource/barlow-condensed": "5.3.0",
    "@fontsource/martian-mono": "5.3.0",
    "@fontsource/public-sans": "5.3.0",
    "rxjs": "7.8.2",
    "tslib": "2.8.1"
  },
  "devDependencies": {
    "@angular/build": "22.2.1",
    "@angular/cli": "22.2.1",
    "@angular/compiler-cli": "22.2.1",
    "@eslint/js": "10.0.1",
    "angular-eslint": "22.5.0",
    "eslint": "10.12.0",
    "jsdom": "30.1.2",
    "openapi-typescript": "7.13.0",
    "typescript": "6.0.3",
    "typescript-eslint": "8.69.0",
    "vitest": "5.0.3"
  },
  "overrides": {
    "openapi-typescript": {
      "typescript": "$typescript"
    }
  }
}
```

Create `client/angular.json`:

```json
{
  "$schema": "./node_modules/@angular/cli/lib/config/schema.json",
  "version": 1,
  "cli": {
    "packageManager": "npm",
    "analytics": false
  },
  "newProjectRoot": "projects",
  "projects": {
    "vitals": {
      "projectType": "application",
      "schematics": {},
      "root": "",
      "sourceRoot": "src",
      "prefix": "app",
      "architect": {
        "build": {
          "builder": "@angular/build:application",
          "options": {
            "browser": "src/main.ts",
            "tsConfig": "tsconfig.app.json",
            "assets": [
              {
                "glob": "**/*",
                "input": "public"
              }
            ],
            "styles": [
              "src/styles.css"
            ]
          },
          "configurations": {
            "production": {
              "budgets": [
                {
                  "type": "initial",
                  "maximumWarning": "500kB",
                  "maximumError": "1MB"
                },
                {
                  "type": "anyComponentStyle",
                  "maximumWarning": "4kB",
                  "maximumError": "8kB"
                }
              ],
              "optimization": {
                "scripts": true,
                "styles": {
                  "minify": true,
                  "inlineCritical": false
                },
                "fonts": true
              },
              "outputHashing": "all"
            },
            "development": {
              "optimization": false,
              "extractLicenses": false,
              "sourceMap": true
            }
          },
          "defaultConfiguration": "production"
        },
        "serve": {
          "builder": "@angular/build:dev-server",
          "configurations": {
            "production": {
              "buildTarget": "vitals:build:production"
            },
            "development": {
              "buildTarget": "vitals:build:development"
            }
          },
          "defaultConfiguration": "development"
        },
        "test": {
          "builder": "@angular/build:unit-test"
        },
        "lint": {
          "builder": "@angular-eslint/builder:lint",
          "options": {
            "lintFilePatterns": [
              "src/**/*.ts",
              "src/**/*.html"
            ]
          }
        }
      }
    }
  }
}
```

Create `client/tsconfig.json`:

```json
/* To learn more about Typescript configuration file: https://www.typescriptlang.org/docs/handbook/tsconfig-json.html. */
/* To learn more about Angular compiler options: https://angular.dev/reference/configs/angular-compiler-options. */
{
  "compileOnSave": false,
  "compilerOptions": {
    "strict": true,
    "noImplicitOverride": true,
    "noPropertyAccessFromIndexSignature": true,
    "noImplicitReturns": true,
    "noFallthroughCasesInSwitch": true,
    "skipLibCheck": true,
    "isolatedModules": true,
    "experimentalDecorators": true,
    "importHelpers": true,
    "target": "ES2022",
    "module": "preserve"
  },
  "angularCompilerOptions": {
    "enableI18nLegacyMessageIdFormat": false,
    "strictInjectionParameters": true,
    "strictInputAccessModifiers": true,
    "strictTemplates": true
  },
  "files": [],
  "references": [
    {
      "path": "./tsconfig.app.json"
    },
    {
      "path": "./tsconfig.spec.json"
    }
  ]
}
```

Create `client/tsconfig.app.json`:

```json
/* To learn more about Typescript configuration file: https://www.typescriptlang.org/docs/handbook/tsconfig-json.html. */
/* To learn more about Angular compiler options: https://angular.dev/reference/configs/angular-compiler-options. */
{
  "extends": "./tsconfig.json",
  "compilerOptions": {
    "types": []
  },
  "include": [
    "src/**/*.ts"
  ],
  "exclude": [
    "src/**/*.spec.ts"
  ]
}
```

Create `client/tsconfig.spec.json`:

```json
/* To learn more about Typescript configuration file: https://www.typescriptlang.org/docs/handbook/tsconfig-json.html. */
/* To learn more about Angular compiler options: https://angular.dev/reference/configs/angular-compiler-options. */
{
  "extends": "./tsconfig.json",
  "compilerOptions": {
    "types": [
      "vitest/globals"
    ]
  },
  "include": [
    "src/**/*.d.ts",
    "src/**/*.spec.ts"
  ]
}
```

Create `client/eslint.config.js`:

```js
// @ts-check
const eslint = require('@eslint/js');
const { defineConfig } = require('eslint/config');
const tseslint = require('typescript-eslint');
const angular = require('angular-eslint');

module.exports = defineConfig([
  {
    ignores: ['src/app/api/schema.d.ts'],
  },
  {
    files: ['**/*.ts'],
    extends: [
      eslint.configs.recommended,
      tseslint.configs.recommended,
      tseslint.configs.stylistic,
      angular.configs.tsRecommended,
    ],
    processor: angular.processInlineTemplates,
    rules: {
      '@angular-eslint/directive-selector': [
        'error',
        {
          type: 'attribute',
          prefix: 'app',
          style: 'camelCase',
        },
      ],
      '@angular-eslint/component-selector': [
        'error',
        {
          type: 'element',
          prefix: 'app',
          style: 'kebab-case',
        },
      ],
    },
  },
  {
    files: ['**/*.html'],
    extends: [angular.configs.templateRecommended, angular.configs.templateAccessibility],
    rules: {},
  },
]);
```

Create `client/.editorconfig`:

```ini
# Editor configuration, see https://editorconfig.org
root = true

[*]
charset = utf-8
indent_style = space
indent_size = 2
insert_final_newline = true
trim_trailing_whitespace = true

[*.ts]
quote_type = single
ij_typescript_use_double_quotes = false

[*.md]
max_line_length = off
trim_trailing_whitespace = false
```

Create `client/.gitignore`:

```gitignore
# Compiled output
/dist
/tmp
/out-tsc

# Node
/node_modules
npm-debug.log

# IDEs and editors
.idea/
.vscode/*
!.vscode/extensions.json

# Angular and test caches
/.angular/cache
/coverage
__screenshots__/

# System files
.DS_Store
Thumbs.db
```

- [ ] **Step 2: Install the packages**

```bash
(cd client && npm install 2>&1 | grep -E "added|vulnerabilities")
```

Expected: `added 430 packages` (give or take a few, as transitive versions move) and `found 0 vulnerabilities`. This writes `client/package-lock.json`, which is committed. npm 11 may also list packages whose install scripts it did not run (esbuild, lmdb, msgpackr-extract, @parcel/watcher); that is expected, and the builds below work without them.

- [ ] **Step 3: Write the failing test**

Create `client/src/app/app.spec.ts`:

```ts
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { App } from './app';

describe('App', () => {
  it('hosts the router', async () => {
    await TestBed.configureTestingModule({ imports: [App], providers: [provideRouter([])] }).compileComponents();

    const fixture = TestBed.createComponent(App);
    await fixture.whenStable();

    expect((fixture.nativeElement as HTMLElement).querySelector('router-outlet')).not.toBeNull();
  });
});
```

```bash
(cd client && npm test 2>&1 | grep -E "ERROR|Could not resolve" | head -2)
```

Expected: the build fails with `Could not resolve "./app"`.

- [ ] **Step 4: The app, its theme and the build check**

Create `client/src/index.html`:

```html
<!doctype html>
<html lang="en">
<head>
  <meta charset="utf-8">
  <title>VITALS</title>
  <base href="/">
  <meta name="viewport" content="width=device-width, initial-scale=1">
  <meta name="color-scheme" content="light dark">
  <link rel="icon" type="image/svg+xml" href="favicon.svg">
</head>
<body>
  <app-root></app-root>
</body>
</html>
```

Create `client/src/main.ts`:

```ts
import { bootstrapApplication } from '@angular/platform-browser';
import { appConfig } from './app/app.config';
import { App } from './app/app';

bootstrapApplication(App, appConfig)
  .catch((err) => console.error(err));
```

Create `client/src/app/app.ts`:

```ts
import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterOutlet } from '@angular/router';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: '<router-outlet />',
})
export class App {}
```

Create `client/src/app/app.config.ts`:

```ts
import { type ApplicationConfig, provideBrowserGlobalErrorListeners } from '@angular/core';
import { provideRouter, withComponentInputBinding } from '@angular/router';
import { routes } from './app.routes';

/** Standalone and zoneless (the Angular 22 default). */
export const appConfig: ApplicationConfig = {
  providers: [provideBrowserGlobalErrorListeners(), provideRouter(routes, withComponentInputBinding())],
};
```

Create `client/src/app/app.routes.ts`:

```ts
import type { Routes } from '@angular/router';

/** The sign-in page and the signed-in shell join here. */
export const routes: Routes = [];
```

Create `client/src/styles.css`:

```css
/* Fonts are self-hosted from @fontsource (SIL Open Font License 1.1), in the weights Direction A uses. */
@import '@fontsource/barlow-condensed/500.css';
@import '@fontsource/barlow-condensed/600.css';
@import '@fontsource/barlow-condensed/700.css';
@import '@fontsource/martian-mono/400.css';
@import '@fontsource/martian-mono/500.css';
@import '@fontsource/public-sans/400.css';
@import '@fontsource/public-sans/500.css';
@import '@fontsource/public-sans/600.css';
@import '@fontsource/public-sans/700.css';
@import './styles/tokens.css';
@import './styles/base.css';
```

The tokens are the sample's token block, unchanged, under a header comment. Create `client/src/styles/tokens.css`:

```css
/*
 * VITALS design tokens: Direction A, Nameplate (docs/design-samples/direction-a-nameplate.html, approved 2026-10-03).
 * Copied from the sample's token block unchanged. Light is the default; dark applies when the system prefers it
 * (unless <html data-theme="light">) or when <html data-theme="dark">. Every color, type size, space, radius and
 * shadow in the app comes from here.
 */
:root {
  color-scheme: light;

  /* Color: light ("aluminum") */
  --c-bg: #E6E9EC;
  --c-panel: #F7F8F9;
  --c-raised: #FFFFFF;
  --c-ink: #111B27;
  --c-steel: #5A6675;
  --c-hairline: #C9CFD6;
  --c-hairline-strong: #A9B2BC;
  --c-plate-edge: #3B4756;
  --c-amber: #F2A900;
  --c-amber-line: #B88000;
  --c-on-amber: #111B27;
  --c-amber-soft: #FCF1D2;
  --c-red: #C62D1F;
  --c-on-red: #FFFFFF;
  --c-red-soft: #FAE8E6;
  --c-go: #1F7A5A;
  --c-on-go: #FFFFFF;
  --c-go-soft: #E1F1EA;
  --c-link: #1D4E89;
  --c-link-hover: #163C6B;
  --c-on-link: #FFFFFF;
  --c-link-soft: #E3EBF5;
  --c-focus: #1D4E89;
  --c-focus-soft: rgba(29, 78, 137, 0.22);
  --c-block: #111B27;
  --c-on-block: #F7F8F9;
  --c-on-block-dim: #AEB8C4;
  --c-rail: #111B27;
  --c-rail-ink: #B4BDC8;
  --c-rail-ink-strong: #FFFFFF;
  --c-rail-active: #233041;
  --c-rail-line: #26323F;
  --c-rail-focus: #8AB4F0;
  --c-row-hover: #F2F4F7;
  --c-code-bg: #EEF1F4;
  --c-mark-bg: #FFE7A0;
  --c-mark-ink: #111B27;
  --c-overlay: rgba(17, 27, 39, 0.48);

  /* Type */
  --f-label: "Barlow Condensed", "Arial Narrow", "Roboto Condensed", sans-serif;
  --f-body: "Public Sans", system-ui, -apple-system, "Segoe UI", Roboto, sans-serif;
  --f-mono: "Martian Mono", ui-monospace, "SF Mono", Menlo, Consolas, monospace;
  --fs-3xs: 10.5px;
  --fs-2xs: 11px;
  --fs-xs: 12px;
  --fs-sm: 13px;
  --fs-md: 14px;
  --fs-base: 15px;
  --fs-lg: 18px;
  --fs-xl: 22px;
  --fs-2xl: 32px;
  --fs-3xl: 46px;
  --fs-plate: 112px;
  --fs-plate-sm: 64px;
  --fs-mono: 12px;
  --fs-mono-sm: 11px;
  --lh-tight: 1.15;
  --lh-base: 1.5;
  --tracking-label: 0.06em;
  --tracking-wide: 0.12em;

  /* Space */
  --s-0: 2px;
  --s-1: 4px;
  --s-2: 8px;
  --s-3: 12px;
  --s-4: 16px;
  --s-5: 20px;
  --s-6: 24px;
  --s-7: 32px;
  --s-8: 40px;
  --s-9: 56px;

  /* Lines, radii, shadows */
  --line: 1px;
  --line-2: 2px;
  --line-3: 3px;
  --r-1: 2px;
  --r-2: 3px;
  --r-3: 4px;
  --sh-1: 0 1px 0 rgba(17, 27, 39, 0.05);
  --sh-pop: 0 18px 40px rgba(17, 27, 39, 0.20), 0 2px 6px rgba(17, 27, 39, 0.10);
  --ring: 0 0 0 3px var(--c-focus-soft);

  /* Sizes */
  --rail-w: 88px;
  --topbar-h: 60px;
  --rail-h-m: 58px;
  --secnav-h: 46px;
  --control-h: 36px;
  --control-h-sm: 30px;
  --control-h-lg: 48px;
  --search-w: 560px;
  --content-max: 1480px;
  --dash-side: 384px;
  --oncall-w: 324px;
  --outline-w: 256px;
  --filters-w: 248px;
  --plate-block: 148px;
  --dtag-w: 72px;
  --cls-sm: 28px;
  --cls-md: 40px;
  --icon-xs: 14px;
  --icon-sm: 16px;
  --icon-md: 20px;
  --logo: 38px;
  --avatar: 32px;
  --dialog-w: 660px;
  --dialog-w-lg: 860px;
  --drawer-w: 500px;
  --toast-w: 420px;
  --why-w: 220px;
  --kb-label-w: 84px;
  --stack-label-w: 96px;
  --prose-w: 72ch;

  /* Motion */
  --dur: 140ms;
  --dur-slow: 220ms;
  --ease: cubic-bezier(0.2, 0.6, 0.2, 1);
}

/* Dark values, shared by System (when the OS is dark) and explicit Dark */
@media (prefers-color-scheme: dark) {
  :root:not([data-theme="light"]) {
    color-scheme: dark;
    --c-bg: #14181D;
    --c-panel: #1B2027;
    --c-raised: #222831;
    --c-ink: #E3E7EB;
    --c-steel: #9AA5B1;
    --c-hairline: #2E3640;
    --c-hairline-strong: #46505C;
    --c-plate-edge: #5E6B79;
    --c-amber: #F2A900;
    --c-amber-line: #F2A900;
    --c-on-amber: #111B27;
    --c-amber-soft: #2F2815;
    --c-red: #FF6B5E;
    --c-on-red: #1A0906;
    --c-red-soft: #3A1F1D;
    --c-go: #4CC79A;
    --c-on-go: #0A1A13;
    --c-go-soft: #16302A;
    --c-link: #8AB4F0;
    --c-link-hover: #A9C8F5;
    --c-on-link: #0C1A2C;
    --c-link-soft: #1F2C3D;
    --c-focus: #8AB4F0;
    --c-focus-soft: rgba(138, 180, 240, 0.25);
    --c-block: #DDE2E7;
    --c-on-block: #14181D;
    --c-on-block-dim: #4A5562;
    --c-rail: #0E1115;
    --c-rail-ink: #9AA5B1;
    --c-rail-ink-strong: #E3E7EB;
    --c-rail-active: #1D232B;
    --c-rail-line: #222932;
    --c-rail-focus: #8AB4F0;
    --c-row-hover: #262D36;
    --c-code-bg: #1A1F26;
    --c-mark-bg: #4D3B08;
    --c-mark-ink: #FFE9A8;
    --c-overlay: rgba(0, 0, 0, 0.62);
    --sh-1: 0 1px 0 rgba(0, 0, 0, 0.3);
    --sh-pop: 0 18px 40px rgba(0, 0, 0, 0.55), 0 2px 6px rgba(0, 0, 0, 0.4);
  }
}
:root[data-theme="dark"] {
  color-scheme: dark;
  --c-bg: #14181D;
  --c-panel: #1B2027;
  --c-raised: #222831;
  --c-ink: #E3E7EB;
  --c-steel: #9AA5B1;
  --c-hairline: #2E3640;
  --c-hairline-strong: #46505C;
  --c-plate-edge: #5E6B79;
  --c-amber: #F2A900;
  --c-amber-line: #F2A900;
  --c-on-amber: #111B27;
  --c-amber-soft: #2F2815;
  --c-red: #FF6B5E;
  --c-on-red: #1A0906;
  --c-red-soft: #3A1F1D;
  --c-go: #4CC79A;
  --c-on-go: #0A1A13;
  --c-go-soft: #16302A;
  --c-link: #8AB4F0;
  --c-link-hover: #A9C8F5;
  --c-on-link: #0C1A2C;
  --c-link-soft: #1F2C3D;
  --c-focus: #8AB4F0;
  --c-focus-soft: rgba(138, 180, 240, 0.25);
  --c-block: #DDE2E7;
  --c-on-block: #14181D;
  --c-on-block-dim: #4A5562;
  --c-rail: #0E1115;
  --c-rail-ink: #9AA5B1;
  --c-rail-ink-strong: #E3E7EB;
  --c-rail-active: #1D232B;
  --c-rail-line: #222932;
  --c-rail-focus: #8AB4F0;
  --c-row-hover: #262D36;
  --c-code-bg: #1A1F26;
  --c-mark-bg: #4D3B08;
  --c-mark-ink: #FFE9A8;
  --c-overlay: rgba(0, 0, 0, 0.62);
  --sh-1: 0 1px 0 rgba(0, 0, 0, 0.3);
  --sh-pop: 0 18px 40px rgba(0, 0, 0, 0.55), 0 2px 6px rgba(0, 0, 0, 0.4);
}
```

Create `client/src/styles/base.css`:

```css
/* Base styles shared by every screen, from the Direction A sample's BASE and button rules. */
*, *::before, *::after { box-sizing: border-box; }
[hidden] { display: none !important; }
html { -webkit-text-size-adjust: 100%; }
body {
  margin: 0;
  background: var(--c-bg);
  color: var(--c-ink);
  font-family: var(--f-body);
  font-size: var(--fs-base);
  line-height: var(--lh-base);
  -webkit-font-smoothing: antialiased;
}
a { color: var(--c-link); text-underline-offset: 2px; text-decoration-thickness: 1px; }
a:hover { color: var(--c-link-hover); }
h1, h2, h3, h4, p { margin: 0; }
ul, ol { margin: 0; padding: 0; list-style: none; }
button, input, select, textarea { font: inherit; color: inherit; }
button { cursor: pointer; }
:focus-visible { outline: var(--line-2) solid var(--c-focus); outline-offset: var(--s-0); }
svg { flex: none; }
.ico { width: var(--icon-sm); height: var(--icon-sm); fill: none; stroke: currentColor; stroke-width: 1.75; stroke-linecap: round; stroke-linejoin: round; }
.sr-only {
  position: absolute !important; width: 1px; height: 1px; padding: 0; margin: -1px;
  overflow: hidden; clip: rect(0 0 0 0); white-space: nowrap; border: 0;
}
.label {
  font-family: var(--f-label); font-weight: 600; font-size: var(--fs-xs);
  letter-spacing: var(--tracking-label); text-transform: uppercase; color: var(--c-steel);
  line-height: var(--lh-tight);
}
.btn {
  display: inline-flex; align-items: center; justify-content: center; gap: var(--s-2);
  height: var(--control-h); padding: 0 var(--s-3);
  border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1);
  background: var(--c-raised); color: var(--c-ink);
  font-size: var(--fs-md); font-weight: 600; line-height: 1; text-decoration: none; white-space: nowrap;
  transition: border-color var(--dur) var(--ease), background var(--dur) var(--ease);
}
.btn:hover { border-color: var(--c-steel); color: var(--c-ink); }
.btn--primary { background: var(--c-link); border-color: var(--c-link); color: var(--c-on-link); }
.btn--primary:hover { background: var(--c-link-hover); border-color: var(--c-link-hover); color: var(--c-on-link); }
.btn--sm { height: var(--control-h-sm); padding: 0 var(--s-2); font-size: var(--fs-sm); gap: var(--s-1); }
.btn[disabled] { opacity: 0.6; cursor: default; }
.logo-mark {
  width: var(--logo); height: var(--logo); display: grid; place-items: center;
  border: var(--line-2) solid currentColor; border-radius: var(--r-1);
  font: 700 var(--fs-xl)/1 var(--f-label);
}
.logo-word { font: 700 var(--fs-xs)/1 var(--f-label); letter-spacing: var(--tracking-wide); }

@media (prefers-reduced-motion: reduce) {
  *, *::before, *::after { animation: none !important; transition: none !important; scroll-behavior: auto !important; }
}
```

Create `client/public/favicon.svg`:

```svg
<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 32 32"><rect x="1.5" y="1.5" width="29" height="29" rx="2" fill="#111B27" stroke="#F2A900" stroke-width="3"/><path d="M9 8l7 17 7-17" fill="none" stroke="#F7F8F9" stroke-width="3.5" stroke-linejoin="miter"/></svg>
```

Create `client/scripts/check-index.mjs`:

```js
// Runs after every production build (npm run build, and so dotnet publish). The API serves the app with a
// Content-Security-Policy that allows no inline scripts (src/Vitals.Api/Http/SecurityHeaders.cs), so index.html must
// have none: no <script> without src, and no event-handler attributes. Angular adds one when it inlines critical CSS
// (an onload handler), which is why angular.json turns inlineCritical off.
import { readFileSync } from 'node:fs';

const file = new URL('../dist/vitals/browser/index.html', import.meta.url);
const html = readFileSync(file, 'utf8');
const problems = [];
for (const tag of html.match(/<script\b[^>]*>/gi) ?? []) {
  if (!/\ssrc=/i.test(tag)) {
    problems.push(`an inline script: ${tag}`);
  }
}

for (const handler of html.match(/\son[a-z]+\s*=/gi) ?? []) {
  problems.push(`an event-handler attribute:${handler}`);
}

if (problems.length > 0) {
  console.error(`dist/vitals/browser/index.html would break the app's Content-Security-Policy. It has ${problems.join('; ')}`);
  process.exit(1);
}

console.log('index.html has no inline scripts or event handlers.');
```

- [ ] **Step 5: Lint, test and build**

```bash
(cd client && npm run lint 2>&1 | grep -E "All files pass linting|error" && npm test 2>&1 | grep -E "Tests " && npm run build 2>&1 | grep -E "Initial total|index.html")
```

Expected: `All files pass linting.`, `Tests  1 passed (1)`, an initial total of about 210 kB (about 55 kB transferred), and `index.html has no inline scripts or event handlers.` `client/dist/` is ignored by git.

- [ ] **Step 6: Commit**

```bash
git add client/package.json client/package-lock.json client/angular.json client/tsconfig.json client/tsconfig.app.json client/tsconfig.spec.json client/eslint.config.js client/.editorconfig client/.gitignore client/scripts/check-index.mjs client/public/favicon.svg client/src/index.html client/src/main.ts client/src/styles.css client/src/styles/tokens.css client/src/styles/base.css client/src/app/app.ts client/src/app/app.config.ts client/src/app/app.routes.ts client/src/app/app.spec.ts
git commit -m "feat(client): Angular 22 workspace with Direction A's tokens and fonts

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 4: Types generated from the OpenAPI document

`scripts/api-types.mjs` generates `src/app/api/schema.d.ts` from the document every build writes, and checks it (Decision 3). The generated file is committed.

**Files:**
- Create: `client/scripts/api-types.mjs`, `client/src/app/api/types.ts`
- Create (generated): `client/src/app/api/schema.d.ts`

- [ ] **Step 1: See the check fail**

```bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\("
(cd client && npm run check:api 2>&1 | grep -E "Cannot find module" | head -1)
```

Expected: `0 Warning(s)`, `0 Error(s)`, and `Error: Cannot find module '…/client/scripts/api-types.mjs'`.

- [ ] **Step 2: The script and the type names**

Create `client/scripts/api-types.mjs`:

```js
// Generates the API's TypeScript types (src/app/api/schema.d.ts) from the OpenAPI document that every `dotnet build`
// of the API writes to artifacts/openapi/Vitals.Api.json. With --check it changes nothing and fails when the committed
// file is out of date, so CI can tell that someone changed the API without regenerating the client's types.
import { existsSync, readFileSync, writeFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import openapiTS, { astToString, COMMENT_HEADER } from 'openapi-typescript';

const source = new URL('../../artifacts/openapi/Vitals.Api.json', import.meta.url);
const target = new URL('../src/app/api/schema.d.ts', import.meta.url);

if (!existsSync(source)) {
  console.error(`${fileURLToPath(source)} is missing. Build the API first: dotnet build Vitals.slnx`);
  process.exit(1);
}

const generated = COMMENT_HEADER + astToString(await openapiTS(source, { silent: true }));

if (process.argv.includes('--check')) {
  const committed = existsSync(target) ? readFileSync(target, 'utf8') : '';
  if (committed !== generated) {
    console.error('src/app/api/schema.d.ts is out of date with the API. Run: npm run generate:api');
    process.exit(1);
  }

  console.log('src/app/api/schema.d.ts matches the API.');
} else {
  writeFileSync(target, generated, 'utf8');
  console.log(`Wrote ${fileURLToPath(target)}`);
}
```

Create `client/src/app/api/types.ts`:

```ts
import type { components } from './schema';

/** The API's schemas, generated from its OpenAPI document (npm run generate:api). */
export type Schemas = components['schemas'];

export type MeResponse = Schemas['MeResponse'];
export type LoginRequest = Schemas['LoginRequest'];
export type ProblemDetails = Schemas['ProblemDetails'];

/** Every 409: reload when it carries currentConcurrencyStamp or currentVersion, otherwise keep the user's edits. */
export type ConflictProblem = Schemas['ConflictProblem'];

/** The API's base path. Requests use it relatively, so the browser stays on one origin (and Angular adds the XSRF header). */
export const apiBase = '/api/v1';
```

- [ ] **Step 3: Generate, then check**

```bash
(cd client && npm run generate:api 2>&1 | tail -1 && npm run check:api 2>&1 | tail -1 && wc -l src/app/api/schema.d.ts)
```

Expected: `Wrote …/client/src/app/api/schema.d.ts`, `src/app/api/schema.d.ts matches the API.`, and about 4,600 lines (4630 on 2026-10-04).

- [ ] **Step 4: The open objects and the conflicts (3b)**

```bash
(cd client && grep -A2 "        JsonObject: {" src/app/api/schema.d.ts \
  && grep -c 'values: components\["schemas"\]\["JsonObject"\];' src/app/api/schema.d.ts \
  && grep -c 'settings: null | components\["schemas"\]\["JsonObject"\];' src/app/api/schema.d.ts \
  && grep -E "currentConcurrencyStamp\?: string;|currentVersion\?: number;" src/app/api/schema.d.ts \
  && grep -c '"application/problem+json": components\["schemas"\]\["ConflictProblem"\];' src/app/api/schema.d.ts \
  && npx tsc -p tsconfig.app.json --noEmit && echo "types compile")
```

Expected: `JsonObject: {` followed by `[key: string]: unknown;` (an open object); `values` typed as `JsonObject` 3 times and `settings` 2 times; both `currentConcurrencyStamp?: string;` and `currentVersion?: number;` on `ConflictProblem`; 27 operations whose 409 is a `ConflictProblem`; and `types compile`.

- [ ] **Step 5: Commit**

```bash
git add client/scripts/api-types.mjs client/src/app/api/types.ts client/src/app/api/schema.d.ts
git commit -m "feat(client): API types generated from the OpenAPI document, with a check

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 5: The session, XSRF and 401s

`AuthService`, the 401 interceptor and `apiHttpProviders` (Decision 4). `xsrf.spec.ts` checks the app's own HTTP configuration, not a copy: with another header name it fails.

**Files:**
- Create: `client/src/app/auth/auth.service.ts`, `client/src/app/auth/auth-error.interceptor.ts`
- Replace: `client/src/app/app.config.ts`
- Create (tests): `client/src/app/auth/auth.service.spec.ts`, `client/src/app/auth/xsrf.spec.ts`, `client/src/app/auth/auth-error.interceptor.spec.ts`

- [ ] **Step 1: Write the failing tests**

Create `client/src/app/auth/auth.service.spec.ts`:

```ts
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { apiHttpProviders } from '../app.config';
import { AuthService } from './auth.service';

const marcus = { id: '0199b1a0-0000-7000-8000-000000000001', userName: 'mlee', displayName: 'Marcus Lee', roles: ['Reader', 'Editor'] };

describe('AuthService', () => {
  let auth: AuthService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideRouter([]), apiHttpProviders, provideHttpClientTesting()],
    });
    auth = TestBed.inject(AuthService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  /** Answers the next request, after letting the service's awaits run. */
  async function answer(method: string, url: string, body: object | null, status = 200): Promise<void> {
    await Promise.resolve();
    await Promise.resolve();
    const request = http.expectOne({ method, url });
    if (status >= 400) {
      request.flush(body, { status, statusText: 'Error' });
    } else {
      request.flush(body);
    }
  }

  it('fetches a token, then the signed-in user, at startup', async () => {
    const started = auth.initialize();
    await answer('GET', '/api/v1/auth/antiforgery', null);
    await answer('GET', '/api/v1/me', marcus);
    await started;

    expect(auth.user()?.displayName).toBe('Marcus Lee');
    expect(auth.isSignedIn()).toBe(true);
  });

  it('starts signed out when the API answers 401', async () => {
    const started = auth.initialize();
    await answer('GET', '/api/v1/auth/antiforgery', null);
    await answer('GET', '/api/v1/me', { title: 'Unauthorized' }, 401);
    await started;

    expect(auth.user()).toBeNull();
  });

  it('signs in between two token fetches', async () => {
    const signedIn = auth.signIn('mlee', 'Correct-Horse-9');
    await answer('GET', '/api/v1/auth/antiforgery', null);
    await Promise.resolve();
    const login = http.expectOne({ method: 'POST', url: '/api/v1/auth/login' });
    expect(login.request.body).toEqual({ userName: 'mlee', password: 'Correct-Horse-9' });
    login.flush(marcus);
    await answer('GET', '/api/v1/auth/antiforgery', null);

    expect(await signedIn).toEqual(marcus);
    expect(auth.user()).toEqual(marcus);
  });

  it('reports the API’s reason when sign-in is refused', async () => {
    const signedIn = auth.signIn('mlee', 'wrong');
    await answer('GET', '/api/v1/auth/antiforgery', null);
    await answer('POST', '/api/v1/auth/login', { title: 'The user name or password is incorrect.', status: 401 }, 401);

    await expect(signedIn).rejects.toThrow('The user name or password is incorrect.');
    expect(auth.user()).toBeNull();
  });

  it('signs out, then fetches a token for the signed-out visitor', async () => {
    const started = auth.initialize();
    await answer('GET', '/api/v1/auth/antiforgery', null);
    await answer('GET', '/api/v1/me', marcus);
    await started;

    const signedOut = auth.signOut();
    await answer('POST', '/api/v1/auth/logout', null, 204);
    await answer('GET', '/api/v1/auth/antiforgery', null);
    await signedOut;

    expect(auth.user()).toBeNull();
  });
});
```

Create `client/src/app/auth/xsrf.spec.ts`:

```ts
import { HttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { apiHttpProviders } from '../app.config';

/** The API's antiforgery check relies on the app sending the XSRF-TOKEN cookie back as X-XSRF-TOKEN (spec 5). */
describe('XSRF header', () => {
  let client: HttpClient;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideRouter([]), apiHttpProviders, provideHttpClientTesting()],
    });
    client = TestBed.inject(HttpClient);
    http = TestBed.inject(HttpTestingController);
    document.cookie = 'XSRF-TOKEN=token-from-the-api; path=/';
  });

  afterEach(() => {
    document.cookie = 'XSRF-TOKEN=; expires=Thu, 01 Jan 1970 00:00:00 GMT; path=/';
    http.verify();
  });

  it('is sent on unsafe requests to the API', () => {
    client.post('/api/v1/systems', {}).subscribe();
    client.put('/api/v1/systems/1', {}).subscribe();
    client.delete('/api/v1/links/1').subscribe();

    for (const request of http.match(() => true)) {
      expect(request.request.headers.get('X-XSRF-TOKEN')).toBe('token-from-the-api');
      request.flush(null);
    }
  });

  it('is not sent on reads, or to other sites', () => {
    client.get('/api/v1/systems').subscribe();
    client.post('https://example.org/collect', {}).subscribe();

    for (const request of http.match(() => true)) {
      expect(request.request.headers.has('X-XSRF-TOKEN')).toBe(false);
      request.flush(null);
    }
  });
});
```

Create `client/src/app/auth/auth-error.interceptor.spec.ts`:

```ts
import { HttpClient, HttpContext, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { authErrorInterceptor } from './auth-error.interceptor';
import { AuthService, SESSION_REQUEST } from './auth.service';

describe('authErrorInterceptor', () => {
  let client: HttpClient;
  let http: HttpTestingController;
  const signedOut = vi.fn();
  const navigate = vi.fn().mockResolvedValue(true);

  beforeEach(() => {
    signedOut.mockClear();
    navigate.mockClear();
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(withInterceptors([authErrorInterceptor])),
        provideHttpClientTesting(),
        { provide: AuthService, useValue: { signedOut } },
      ],
    });
    const router = TestBed.inject(Router);
    vi.spyOn(router, 'navigate').mockImplementation(navigate);
    vi.spyOn(router, 'url', 'get').mockReturnValue('/systems');
    client = TestBed.inject(HttpClient);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('sends the user to sign in when the session has ended', () => {
    let failed = false;
    client.get('/api/v1/systems').subscribe({ error: () => (failed = true) });

    http.expectOne('/api/v1/systems').flush({ title: 'Unauthorized' }, { status: 401, statusText: 'Unauthorized' });

    expect(failed).toBe(true);
    expect(signedOut).toHaveBeenCalled();
    expect(navigate).toHaveBeenCalledWith(['/sign-in'], { queryParams: { returnUrl: '/systems' } });
  });

  it('leaves the session’s own requests and other errors alone', () => {
    client.get('/api/v1/me', { context: new HttpContext().set(SESSION_REQUEST, true) }).subscribe({ error: () => undefined });
    client.get('/api/v1/systems').subscribe({ error: () => undefined });

    http.expectOne('/api/v1/me').flush(null, { status: 401, statusText: 'Unauthorized' });
    http.expectOne('/api/v1/systems').flush(null, { status: 403, statusText: 'Forbidden' });

    expect(signedOut).not.toHaveBeenCalled();
    expect(navigate).not.toHaveBeenCalled();
  });
});
```

- [ ] **Step 2: Run them to see them fail**

```bash
(cd client && npm test 2>&1 | grep -E "Could not resolve|has no exported member" | head -2)
```

Expected: `Could not resolve "./auth.service"` (and `./auth-error.interceptor`), or `'"../app.config"' has no exported member named 'apiHttpProviders'`.

- [ ] **Step 3: Implement**

Create `client/src/app/auth/auth.service.ts`:

```ts
import { HttpClient, HttpContext, HttpContextToken, HttpErrorResponse } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { apiBase, type LoginRequest, type MeResponse, type ProblemDetails } from '../api/types';

/** Marks the session's own requests, whose 401 means "signed out" rather than "send the user to sign in". */
export const SESSION_REQUEST = new HttpContextToken<boolean>(() => false);

/**
 * The signed-in user, and signing in and out. The API is cookie-authenticated and checks an antiforgery token on every
 * POST, PUT and DELETE: GET auth/antiforgery sets the XSRF-TOKEN cookie, which Angular copies into the X-XSRF-TOKEN
 * header (provideHttpClient's XSRF support). The token is bound to the user, so it is fetched at startup and again
 * after every sign-in and sign-out.
 */
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly current = signal<MeResponse | null>(null);

  /** The signed-in user, or null. */
  readonly user = this.current.asReadonly();

  readonly isSignedIn = computed(() => this.current() !== null);

  /** At startup: fetch a token, then ask who is signed in. Never fails: an API that can't be reached means signed out. */
  async initialize(): Promise<void> {
    try {
      await this.refreshToken();
      this.current.set(await firstValueFrom(this.http.get<MeResponse>(`${apiBase}/me`, this.session())));
    } catch {
      this.current.set(null);
    }
  }

  /** Signs in, or throws an Error whose message is the API's reason ("The user name or password is incorrect."). */
  async signIn(userName: string, password: string): Promise<MeResponse> {
    const body: LoginRequest = { userName, password };
    let user: MeResponse;
    try {
      await this.refreshToken();
      user = await firstValueFrom(this.http.post<MeResponse>(`${apiBase}/auth/login`, body, this.session()));
    } catch (error) {
      throw new Error(problemTitle(error) ?? 'Sign-in failed. Check your connection and try again.', { cause: error });
    }

    this.current.set(user);
    // The sign-in response already carries a token for the new user; fetching one again makes sure of it.
    await this.refreshToken().catch(() => undefined);
    return user;
  }

  /** Signs out of every session of this user. The local session ends even when the API can't be reached. */
  async signOut(): Promise<void> {
    try {
      await firstValueFrom(this.http.post<void>(`${apiBase}/auth/logout`, null, this.session()));
    } catch {
      // Signed out already, or unreachable: either way this browser's session is over.
    }

    this.current.set(null);
    await this.refreshToken().catch(() => undefined);
  }

  /** Forgets the user without asking the API, when a request finds the session has ended (a 401). */
  signedOut(): void {
    this.current.set(null);
  }

  private async refreshToken(): Promise<void> {
    await firstValueFrom(this.http.get<void>(`${apiBase}/auth/antiforgery`, this.session()));
  }

  private session() {
    return { context: new HttpContext().set(SESSION_REQUEST, true) };
  }
}

/** The title of a problem response (the API's message for the user), if the error is one. */
export function problemTitle(error: unknown): string | null {
  if (error instanceof HttpErrorResponse && error.error && typeof error.error === 'object') {
    const title = (error.error as ProblemDetails).title;
    return typeof title === 'string' && title.length > 0 ? title : null;
  }

  return null;
}
```

Create `client/src/app/auth/auth-error.interceptor.ts`:

```ts
import { HttpErrorResponse, type HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, throwError } from 'rxjs';
import { AuthService, SESSION_REQUEST } from './auth.service';

/**
 * A 401 from the API means the session has ended (it timed out, or an administrator deactivated the account): forget
 * the user and go to the sign-in page, which returns here afterwards. The session's own requests (sign-in, startup)
 * handle their 401s themselves.
 */
export const authErrorInterceptor: HttpInterceptorFn = (request, next) => {
  const auth = inject(AuthService);
  const router = inject(Router);
  return next(request).pipe(
    catchError((error: unknown) => {
      if (error instanceof HttpErrorResponse && error.status === 401 && !request.context.get(SESSION_REQUEST)) {
        auth.signedOut();
        if (!router.url.startsWith('/sign-in')) {
          void router.navigate(['/sign-in'], { queryParams: { returnUrl: router.url } });
        }
      }

      return throwError(() => error);
    }),
  );
};
```

Replace the whole of `client/src/app/app.config.ts` with:

```ts
import { provideHttpClient, withInterceptors, withXsrfConfiguration } from '@angular/common/http';
import { type ApplicationConfig, inject, provideAppInitializer, provideBrowserGlobalErrorListeners } from '@angular/core';
import { provideRouter, withComponentInputBinding } from '@angular/router';
import { routes } from './app.routes';
import { authErrorInterceptor } from './auth/auth-error.interceptor';
import { AuthService } from './auth/auth.service';

/**
 * How the app talks to the API. Angular's XSRF support reads the API's XSRF-TOKEN cookie and sends it as X-XSRF-TOKEN
 * on every POST, PUT and DELETE to a relative URL; these are Angular's default names, stated here because the API
 * relies on them (spec 5). A 401 sends the user to sign in.
 */
export const apiHttpProviders = provideHttpClient(
  withXsrfConfiguration({ cookieName: 'XSRF-TOKEN', headerName: 'X-XSRF-TOKEN' }),
  withInterceptors([authErrorInterceptor]),
);

/** Standalone and zoneless (the Angular 22 default). Before the first screen, the app finds out who is signed in. */
export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideRouter(routes, withComponentInputBinding()),
    apiHttpProviders,
    provideAppInitializer(() => inject(AuthService).initialize()),
  ],
};
```

- [ ] **Step 4: Lint and test**

```bash
(cd client && npm run lint 2>&1 | grep -E "All files pass linting|error" && npm test 2>&1 | grep -E "Tests ")
```

Expected: `All files pass linting.` and `Tests  10 passed (10)`.

- [ ] **Step 5: Commit**

```bash
git add client/src/app/auth/auth.service.ts client/src/app/auth/auth-error.interceptor.ts client/src/app/app.config.ts client/src/app/auth/auth.service.spec.ts client/src/app/auth/xsrf.spec.ts client/src/app/auth/auth-error.interceptor.spec.ts
git commit -m "feat(client): session with antiforgery tokens, XSRF header and 401 handling

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 6: Guards and the sign-in page

`authGuard` sends a signed-out visitor to `/sign-in` with the URL they wanted; `signedOutGuard` keeps signed-in users off the sign-in page; `safeReturnUrl` allows only paths inside the app. The sign-in page shows the API's own reason when sign-in is refused.

**Files:**
- Create: `client/src/app/auth/auth.guard.ts`, `client/src/app/sign-in/sign-in.ts`
- Create (tests): `client/src/app/auth/auth.guard.spec.ts`, `client/src/app/sign-in/sign-in.spec.ts`

- [ ] **Step 1: Write the failing tests**

Create `client/src/app/auth/auth.guard.spec.ts`:

```ts
import { TestBed } from '@angular/core/testing';
import { type ActivatedRouteSnapshot, provideRouter, Router, type RouterStateSnapshot, UrlTree } from '@angular/router';
import { authGuard, safeReturnUrl, signedOutGuard } from './auth.guard';
import { AuthService } from './auth.service';

describe('auth guards', () => {
  let signedIn: boolean;

  beforeEach(() => {
    signedIn = false;
    TestBed.configureTestingModule({
      providers: [provideRouter([]), { provide: AuthService, useValue: { isSignedIn: () => signedIn } }],
    });
  });

  function run(guard: typeof authGuard, url = '/systems'): unknown {
    return TestBed.runInInjectionContext(() => guard({} as ActivatedRouteSnapshot, { url } as RouterStateSnapshot));
  }

  function serialized(result: unknown): string {
    expect(result).toBeInstanceOf(UrlTree);
    return TestBed.inject(Router).serializeUrl(result as UrlTree);
  }

  it('lets a signed-in user in', () => {
    signedIn = true;

    expect(run(authGuard)).toBe(true);
  });

  it('sends a signed-out visitor to sign in, remembering where they were going', () => {
    expect(serialized(run(authGuard, '/systems?page=2'))).toBe('/sign-in?returnUrl=%2Fsystems%3Fpage%3D2');
  });

  it('keeps a signed-in user away from the sign-in page', () => {
    signedIn = true;

    expect(serialized(run(signedOutGuard))).toBe('/');
    signedIn = false;
    expect(run(signedOutGuard)).toBe(true);
  });

  it('only returns to paths inside the app', () => {
    expect(safeReturnUrl('/systems/42')).toBe('/systems/42');
    expect(safeReturnUrl('https://example.org')).toBe('/');
    expect(safeReturnUrl('//example.org')).toBe('/');
    expect(safeReturnUrl('/\\example.org')).toBe('/');
    expect(safeReturnUrl(undefined)).toBe('/');
  });
});
```

Create `client/src/app/sign-in/sign-in.spec.ts`:

```ts
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { AuthService } from '../auth/auth.service';
import { SignIn } from './sign-in';

describe('SignIn', () => {
  const signIn = vi.fn();

  beforeEach(async () => {
    signIn.mockReset();
    await TestBed.configureTestingModule({
      imports: [SignIn],
      providers: [provideRouter([]), { provide: AuthService, useValue: { signIn } }],
    }).compileComponents();
  });

  async function submit(userName: string, password: string, returnUrl?: string) {
    const fixture = TestBed.createComponent(SignIn);
    if (returnUrl) {
      fixture.componentRef.setInput('returnUrl', returnUrl);
    }

    await fixture.whenStable();
    const page = fixture.nativeElement as HTMLElement;
    for (const [id, value] of [['userName', userName], ['password', password]] as const) {
      const input = page.querySelector<HTMLInputElement>(`#${id}`)!;
      input.value = value;
      input.dispatchEvent(new Event('input'));
    }

    page.querySelector('form')!.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    return page;
  }

  it('signs in and returns to where the user was going', async () => {
    signIn.mockResolvedValue({ displayName: 'Marcus Lee' });
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);

    await submit(' mlee ', 'Correct-Horse-9', '/systems');

    expect(signIn).toHaveBeenCalledWith('mlee', 'Correct-Horse-9');
    expect(navigate).toHaveBeenCalledWith('/systems');
  });

  it('shows why sign-in was refused', async () => {
    signIn.mockRejectedValue(new Error('The user name or password is incorrect.'));

    const page = await submit('mlee', 'wrong');

    expect(page.querySelector('[role=alert]')?.textContent?.trim()).toBe('The user name or password is incorrect.');
  });

  it('asks for both fields before calling the API', async () => {
    const page = await submit('mlee', '');

    expect(signIn).not.toHaveBeenCalled();
    expect(page.querySelector('[role=alert]')?.textContent?.trim()).toBe('Enter your user name and password.');
  });
});
```

- [ ] **Step 2: Run them to see them fail**

```bash
(cd client && npm test 2>&1 | grep -E "Could not resolve" | head -2)
```

Expected: `Could not resolve "./auth.guard"` and `Could not resolve "./sign-in"`.

- [ ] **Step 3: Implement**

Create `client/src/app/auth/auth.guard.ts`:

```ts
import { inject } from '@angular/core';
import { type CanActivateFn, Router } from '@angular/router';
import { AuthService } from './auth.service';

/** Screens behind sign-in. A signed-out user goes to the sign-in page, which brings them back afterwards. */
export const authGuard: CanActivateFn = (_route, state) => {
  if (inject(AuthService).isSignedIn()) {
    return true;
  }

  return inject(Router).createUrlTree(['/sign-in'], { queryParams: { returnUrl: state.url } });
};

/** The sign-in page itself: a user who is already signed in goes to the app. */
export const signedOutGuard: CanActivateFn = () =>
  inject(AuthService).isSignedIn() ? inject(Router).createUrlTree(['/']) : true;

/** Only paths inside the app: anything else (another site, a protocol-relative URL) returns to the start page. */
export function safeReturnUrl(returnUrl: string | null | undefined): string {
  return returnUrl && returnUrl.startsWith('/') && !returnUrl.startsWith('//') && !returnUrl.startsWith('/\\') ? returnUrl : '/';
}
```

Create `client/src/app/sign-in/sign-in.ts`:

```ts
import { ChangeDetectionStrategy, Component, inject, input, signal } from '@angular/core';
import { Router } from '@angular/router';
import { AuthService } from '../auth/auth.service';
import { safeReturnUrl } from '../auth/auth.guard';

/** The sign-in page: a local account's user name and password. */
@Component({
  selector: 'app-sign-in',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <main class="signin">
      <div class="signin__plate">
        <div class="signin__brand">
          <span class="logo-mark" aria-hidden="true">V</span>
          <span>
            <span class="logo-word">VITALS</span>
            <span class="signin__tag">Vended and In-house Technology Asset Library System</span>
          </span>
        </div>
        <form class="signin__form" (submit)="submit($event)" novalidate>
          <h1 class="signin__title">Sign in</h1>
          @if (error(); as message) {
            <p class="signin__error" role="alert">{{ message }}</p>
          }
          <label class="label" for="userName">User name</label>
          <input
            id="userName"
            name="userName"
            autocomplete="username"
            required
            [value]="userName()"
            (input)="userName.set(valueOf($event))"
          />
          <label class="label" for="password">Password</label>
          <input
            id="password"
            name="password"
            type="password"
            autocomplete="current-password"
            required
            [value]="password()"
            (input)="password.set(valueOf($event))"
          />
          <button class="btn btn--primary" type="submit" [disabled]="busy()">
            {{ busy() ? 'Signing in…' : 'Sign in' }}
          </button>
        </form>
      </div>
    </main>
  `,
  styles: `
    .signin { min-height: 100vh; display: grid; place-items: center; padding: var(--s-6) var(--s-4); }
    .signin__plate {
      width: 100%; max-width: 400px;
      background: var(--c-panel); border: var(--line-2) solid var(--c-plate-edge); border-radius: var(--r-2);
      box-shadow: var(--sh-1);
    }
    .signin__brand {
      display: flex; align-items: center; gap: var(--s-3); padding: var(--s-4) var(--s-5);
      background: var(--c-block); color: var(--c-on-block); border-bottom: var(--line-3) solid var(--c-amber);
    }
    .signin__brand .logo-word { display: block; font-size: var(--fs-lg); }
    .signin__tag { display: block; color: var(--c-on-block-dim); font-size: var(--fs-xs); }
    .signin__form { display: flex; flex-direction: column; gap: var(--s-2); padding: var(--s-5); }
    .signin__title { font: 700 var(--fs-xl)/1.1 var(--f-label); letter-spacing: 0.005em; margin-bottom: var(--s-2); }
    .signin__form .label { margin-top: var(--s-2); }
    .signin__form input {
      height: var(--control-h); padding: 0 var(--s-3);
      background: var(--c-raised); border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1);
    }
    .signin__form input:focus { outline: none; border-color: var(--c-focus); box-shadow: var(--ring); }
    .signin__form .btn { margin-top: var(--s-4); }
    .signin__error {
      padding: var(--s-2) var(--s-3); border-left: var(--line-3) solid var(--c-red);
      background: var(--c-red-soft); font-size: var(--fs-sm);
    }
  `,
})
export class SignIn {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  /** Where to go after signing in (the query parameter the guard sets). */
  readonly returnUrl = input<string>();

  protected readonly userName = signal('');
  protected readonly password = signal('');
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

  protected valueOf(event: Event): string {
    return (event.target as HTMLInputElement).value;
  }

  protected async submit(event: Event): Promise<void> {
    event.preventDefault();
    if (this.busy()) {
      return;
    }

    if (!this.userName().trim() || !this.password()) {
      this.error.set('Enter your user name and password.');
      return;
    }

    this.busy.set(true);
    this.error.set(null);
    try {
      await this.auth.signIn(this.userName().trim(), this.password());
      this.password.set('');
      await this.router.navigateByUrl(safeReturnUrl(this.returnUrl()));
    } catch (error) {
      this.error.set(error instanceof Error ? error.message : 'Sign-in failed. Try again.');
    } finally {
      this.busy.set(false);
    }
  }
}
```

- [ ] **Step 4: Lint and test**

```bash
(cd client && npm run lint 2>&1 | grep -E "All files pass linting|error" && npm test 2>&1 | grep -E "Tests ")
```

Expected: `All files pass linting.` and `Tests  17 passed (17)`.

- [ ] **Step 5: Commit**

```bash
git add client/src/app/auth/auth.guard.ts client/src/app/sign-in/sign-in.ts client/src/app/auth/auth.guard.spec.ts client/src/app/sign-in/sign-in.spec.ts
git commit -m "feat(client): sign-in page and auth guards

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 7: The shell and the routes

The signed-in frame of the Direction A sample: the dark rail (a row of links below 900 px) with Dashboard, Systems, Knowledge and Search, and the top bar with the user's initials, name and highest role, and "Sign out". The four screens are placeholders until sub-project 2. The routes put it together (Decision 5).

**Files:**
- Create: `client/src/app/shell/shell.ts`, `client/src/app/shell/placeholder.ts`
- Replace: `client/src/app/app.routes.ts`
- Create (tests): `client/src/app/shell/shell.spec.ts`

- [ ] **Step 1: Write the failing test**

Create `client/src/app/shell/shell.spec.ts`:

```ts
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import type { MeResponse } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { Shell } from './shell';

describe('Shell', () => {
  const user = signal<MeResponse | null>({ id: '1', userName: 'mlee', displayName: 'Marcus Lee', roles: ['Reader', 'Editor'] });
  const signOut = vi.fn().mockResolvedValue(undefined);

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [Shell],
      providers: [provideRouter([]), { provide: AuthService, useValue: { user, signOut } }],
    }).compileComponents();
  });

  it('shows who is signed in and the main screens', async () => {
    const fixture = TestBed.createComponent(Shell);
    await fixture.whenStable();
    const page = fixture.nativeElement as HTMLElement;

    expect(page.querySelector('.user__name')?.textContent).toBe('Marcus Lee');
    expect(page.querySelector('.user__role')?.textContent).toBe('Editor');
    expect(page.querySelector('.avatar')?.textContent).toBe('ML');
    expect([...page.querySelectorAll('.rail__link')].map((link) => link.textContent?.trim())).toEqual(['Dashboard', 'Systems', 'Knowledge', 'Search']);
  });

  it('signs out and goes to the sign-in page', async () => {
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    const fixture = TestBed.createComponent(Shell);
    await fixture.whenStable();

    (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('.topbar .btn')!.click();
    await fixture.whenStable();

    expect(signOut).toHaveBeenCalled();
    expect(navigate).toHaveBeenCalledWith('/sign-in');
  });
});
```

- [ ] **Step 2: Run it to see it fail**

```bash
(cd client && npm test 2>&1 | grep -E "Could not resolve" | head -1)
```

Expected: `Could not resolve "./shell"`.

- [ ] **Step 3: Implement**

Create `client/src/app/shell/placeholder.ts`:

```ts
import { ChangeDetectionStrategy, Component, input } from '@angular/core';

/** A screen that is not built yet (the record editor and viewer, search and the dashboard come later). */
@Component({
  selector: 'app-placeholder',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="page-head">
      <p class="eyebrow">VITALS</p>
      <h1 class="page-title">{{ heading() }}</h1>
      <p class="page-sub">This screen is not built yet.</p>
    </section>
  `,
  styles: `
    .page-head { padding-bottom: var(--s-4); border-bottom: var(--line) solid var(--c-hairline); }
    .eyebrow { font: 600 var(--fs-xs)/1.2 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; color: var(--c-steel); }
    .page-title { margin-top: var(--s-1); font: 700 var(--fs-2xl)/1.05 var(--f-label); letter-spacing: 0.005em; }
    .page-sub { margin-top: var(--s-1); color: var(--c-steel); font-size: var(--fs-md); }
  `,
})
export class Placeholder {
  /** From the route's data. */
  readonly heading = input.required<string>();
}
```

Create `client/src/app/shell/shell.ts`:

```ts
import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { AuthService } from '../auth/auth.service';

/** The signed-in frame: the rail with the main screens, the top bar with the user, and the current screen. */
@Component({
  selector: 'app-shell',
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="app">
      <nav class="rail" aria-label="Main">
        <a class="rail__logo" routerLink="/" aria-label="VITALS home">
          <span class="logo-mark" aria-hidden="true">V</span>
          <span class="logo-word">VITALS</span>
        </a>
        <div class="rail__nav">
          <a class="rail__link" routerLink="/dashboard" routerLinkActive ariaCurrentWhenActive="page">
            <svg class="ico" viewBox="0 0 24 24" aria-hidden="true"><rect x="3" y="3" width="7.5" height="9" rx="1"/><rect x="13.5" y="3" width="7.5" height="5" rx="1"/><rect x="13.5" y="11" width="7.5" height="10" rx="1"/><rect x="3" y="15" width="7.5" height="6" rx="1"/></svg>
            Dashboard
          </a>
          <a class="rail__link" routerLink="/systems" routerLinkActive ariaCurrentWhenActive="page">
            <svg class="ico" viewBox="0 0 24 24" aria-hidden="true"><rect x="3" y="4" width="18" height="7" rx="1"/><rect x="3" y="13" width="18" height="7" rx="1"/><path d="M7 7.5h.01M7 16.5h.01M11 7.5h6M11 16.5h6"/></svg>
            Systems
          </a>
          <a class="rail__link" routerLink="/knowledge" routerLinkActive ariaCurrentWhenActive="page">
            <svg class="ico" viewBox="0 0 24 24" aria-hidden="true"><path d="M5 4.5A1.5 1.5 0 0 1 6.5 3H19v15H6.5A1.5 1.5 0 0 0 5 19.5z"/><path d="M5 19.5A1.5 1.5 0 0 0 6.5 21H19v-3"/><path d="M9 7h6"/></svg>
            Knowledge
          </a>
          <a class="rail__link" routerLink="/search" routerLinkActive ariaCurrentWhenActive="page">
            <svg class="ico" viewBox="0 0 24 24" aria-hidden="true"><circle cx="11" cy="11" r="6.5"/><path d="M20 20l-4.2-4.2"/></svg>
            Search
          </a>
        </div>
      </nav>
      <div class="main">
        <header class="topbar">
          <div class="topbar__spacer"></div>
          @if (auth.user(); as user) {
            <div class="user">
              <span class="avatar" aria-hidden="true">{{ initials() }}</span>
              <span class="user__txt">
                <span class="user__name">{{ user.displayName }}</span>
                <span class="user__role">{{ role() }}</span>
              </span>
              <span class="sr-only">Signed in as {{ user.displayName }}, {{ role() }}</span>
            </div>
          }
          <button class="btn btn--sm" type="button" (click)="signOut()">Sign out</button>
        </header>
        <main class="content">
          <router-outlet />
        </main>
      </div>
    </div>
  `,
  styles: `
    .app { display: grid; grid-template-columns: var(--rail-w) minmax(0, 1fr); min-height: 100vh; }
    .rail {
      position: sticky; top: 0; height: 100vh; z-index: 30;
      display: flex; flex-direction: column; gap: var(--s-2);
      background: var(--c-rail); color: var(--c-rail-ink);
      border-right: var(--line) solid var(--c-rail-line);
      padding: var(--s-3) var(--s-2);
    }
    .rail :focus-visible { outline-color: var(--c-rail-focus); }
    .rail__logo {
      display: flex; flex-direction: column; align-items: center; gap: var(--s-1);
      padding: var(--s-1) 0 var(--s-3); color: var(--c-rail-ink-strong); text-decoration: none;
      border-bottom: var(--line) solid var(--c-rail-line);
    }
    .rail__logo:hover { color: var(--c-rail-ink-strong); }
    .rail__nav { display: flex; flex-direction: column; gap: var(--s-1); padding-top: var(--s-2); }
    .rail__link {
      position: relative; display: flex; flex-direction: column; align-items: center; gap: var(--s-1);
      padding: var(--s-2) var(--s-1); border-radius: var(--r-1);
      color: var(--c-rail-ink); text-decoration: none;
      font: 600 var(--fs-xs)/1 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase;
      transition: background var(--dur) var(--ease), color var(--dur) var(--ease);
    }
    .rail__link .ico { width: var(--icon-md); height: var(--icon-md); }
    .rail__link:hover, .rail__link[aria-current='page'] { color: var(--c-rail-ink-strong); background: var(--c-rail-active); }
    .rail__link[aria-current='page']::before {
      content: ''; position: absolute; left: calc(-1 * var(--s-2)); top: var(--s-2); bottom: var(--s-2);
      width: var(--line-3); background: var(--c-rail-ink-strong);
    }
    .main { min-width: 0; display: flex; flex-direction: column; }
    .topbar {
      position: sticky; top: 0; z-index: 25; height: var(--topbar-h);
      display: flex; align-items: center; gap: var(--s-4); padding: 0 var(--s-6);
      background: var(--c-panel); border-bottom: var(--line) solid var(--c-hairline);
    }
    .topbar__spacer { flex: 1 1 0; }
    .user { display: flex; align-items: center; gap: var(--s-2); padding-left: var(--s-4); border-left: var(--line) solid var(--c-hairline); }
    .avatar {
      width: var(--avatar); height: var(--avatar); display: grid; place-items: center; flex: none;
      background: var(--c-block); color: var(--c-on-block); border-radius: var(--r-1);
      font: 700 var(--fs-md)/1 var(--f-label); letter-spacing: var(--tracking-label);
    }
    .user__txt { display: flex; flex-direction: column; }
    .user__name { font-size: var(--fs-sm); font-weight: 600; line-height: var(--lh-tight); }
    .user__role { font-size: var(--fs-xs); color: var(--c-steel); line-height: var(--lh-tight); }
    .content { width: 100%; max-width: var(--content-max); margin: 0 auto; padding: var(--s-6) var(--s-6) var(--s-9); }
    @media (max-width: 900px) {
      .app { grid-template-columns: minmax(0, 1fr); grid-template-rows: auto 1fr; }
      .rail { height: var(--rail-h-m); flex-direction: row; align-items: center; padding: 0 var(--s-2); border-right: 0; border-bottom: var(--line) solid var(--c-rail-line); }
      .rail__logo { flex-direction: row; padding: 0 var(--s-2) 0 0; border-bottom: 0; border-right: var(--line) solid var(--c-rail-line); gap: var(--s-2); }
      .rail__nav { flex-direction: row; padding: 0; flex: 1; justify-content: space-around; gap: 0; }
      .rail__link { padding: var(--s-1); font-size: var(--fs-2xs); }
      .rail__link .ico { width: var(--icon-sm); height: var(--icon-sm); }
      .rail__link[aria-current='page']::before { left: var(--s-2); right: var(--s-2); top: auto; bottom: calc(-1 * var(--s-1)); width: auto; height: var(--line-3); }
      .topbar { position: static; padding: 0 var(--s-4); gap: var(--s-2); }
      .user__txt { display: none; }
      .user { padding-left: var(--s-2); }
      .content { padding: var(--s-4) var(--s-4) var(--s-8); }
    }
    @media (max-width: 520px) {
      .rail__logo .logo-word { display: none; }
    }
  `,
})
export class Shell {
  protected readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  /** "Marcus Lee" → "ML". */
  protected readonly initials = computed(() =>
    (this.auth.user()?.displayName ?? '')
      .split(/\s+/)
      .filter((part) => part.length > 0)
      .slice(0, 2)
      .map((part) => part[0]!.toUpperCase())
      .join(''),
  );

  /** The highest role the user holds (the API lists them lowest first). */
  protected readonly role = computed(() => this.auth.user()?.roles.at(-1) ?? 'No role');

  protected async signOut(): Promise<void> {
    await this.auth.signOut();
    await this.router.navigateByUrl('/sign-in');
  }
}
```

Replace the whole of `client/src/app/app.routes.ts` with:

```ts
import type { Routes } from '@angular/router';
import { authGuard, signedOutGuard } from './auth/auth.guard';
import { Placeholder } from './shell/placeholder';
import { Shell } from './shell/shell';
import { SignIn } from './sign-in/sign-in';

export const routes: Routes = [
  { path: 'sign-in', component: SignIn, canActivate: [signedOutGuard], title: 'Sign in · VITALS' },
  {
    path: '',
    component: Shell,
    canActivate: [authGuard],
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'dashboard' },
      { path: 'dashboard', component: Placeholder, data: { heading: 'Dashboard' }, title: 'Dashboard · VITALS' },
      { path: 'systems', component: Placeholder, data: { heading: 'Systems' }, title: 'Systems · VITALS' },
      { path: 'knowledge', component: Placeholder, data: { heading: 'Knowledge' }, title: 'Knowledge · VITALS' },
      { path: 'search', component: Placeholder, data: { heading: 'Search' }, title: 'Search · VITALS' },
    ],
  },
  { path: '**', redirectTo: '' },
];
```

- [ ] **Step 4: Lint, test and build**

```bash
(cd client && npm run lint 2>&1 | grep -E "All files pass linting|error" && npm test 2>&1 | grep -E "Tests " && npm run build 2>&1 | grep -E "Initial total|index.html")
```

Expected: `All files pass linting.`, `Tests  19 passed (19)`, an initial total of about 272 kB (about 71 kB transferred), and `index.html has no inline scripts or event handlers.`

- [ ] **Step 5: Commit**

```bash
git add client/src/app/shell/shell.ts client/src/app/shell/placeholder.ts client/src/app/app.routes.ts client/src/app/shell/shell.spec.ts
git commit -m "feat(client): signed-in shell with the main screens as placeholders

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 8: One command

`Microsoft.AspNetCore.SpaProxy` starts the Angular dev server from `dotnet run` (Decision 7), the first run installs the client's packages (Decision 9), and neither the build-time document run nor a test host ever starts it (Decision 8). The dev server sends `/api` to the API.

**Files:**
- Modify: `Directory.Packages.props`, `src/Vitals.Api/Program.cs`, `client/angular.json`
- Replace: `src/Vitals.Api/Vitals.Api.csproj`, `src/Vitals.Api/Properties/launchSettings.json`, `src/Vitals.Api/Hosting/BuildTimeDocument.cs`
- Create: `client/proxy.conf.mjs`
- Modify (tests): `tests/Vitals.Api.Tests/Support/VitalsApiFactory.cs`
- Create (tests): `tests/Vitals.Api.Tests/HostingStartupTests.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Api.Tests/HostingStartupTests.cs`:

```csharp
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Api.Hosting;
using Vitals.Api.Tests.Support;

namespace Vitals.Api.Tests;

public class HostingStartupTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Fact]
    public void Building_the_openapi_document_runs_no_hosting_startup()
    {
        Assert.Equal(["--urls=http://localhost:1", "--preventHostingStartup=true"], BuildTimeDocument.HostArguments(["--urls=http://localhost:1"], isGenerating: true));
        Assert.Equal(["--urls=http://localhost:1"], BuildTimeDocument.HostArguments(["--urls=http://localhost:1"], isGenerating: false));
    }

    /// <summary>
    /// The launch profiles turn on SpaProxy, and its settings (spa.proxy.json) are copied next to the tests. A test host
    /// must never start the Angular dev server, even in Development with SpaProxy named.
    /// </summary>
    [Fact]
    public void Test_hosts_never_start_the_angular_dev_server()
    {
        var development = factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("ConnectionStrings:Vitals", DatabaseSetup.InMemoryConnectionString());
            builder.UseSetting(WebHostDefaults.HostingStartupAssembliesKey, "Microsoft.AspNetCore.SpaProxy");
        });

        var filters = development.Services.GetServices<IStartupFilter>().Select(f => f.GetType().FullName);
        var configuration = development.Services.GetRequiredService<IConfiguration>();

        // The host did see SpaProxy named (so this is not passing because the setting never arrived) and was told not to run it.
        Assert.Equal("Microsoft.AspNetCore.SpaProxy", configuration[WebHostDefaults.HostingStartupAssembliesKey]);
        Assert.Equal("true", configuration[WebHostDefaults.PreventHostingStartupKey]);
        Assert.True(File.Exists(Path.Combine(AppContext.BaseDirectory, "spa.proxy.json")));
        Assert.DoesNotContain("Microsoft.AspNetCore.SpaProxy.SpaProxyStartupFilter", filters);
    }
}
```

```bash
dotnet build tests/Vitals.Api.Tests 2>&1 | grep -E "error" | sort -u | head -2
```

Expected: `error CS0117: 'BuildTimeDocument' does not contain a definition for 'HostArguments'`. (Don't make this test compile before the factory change below: without the guard, a test host in Development with SpaProxy named would start the Angular dev server.)

- [ ] **Step 2: Keep hosting startups out of the build and the tests**

Replace the whole of `src/Vitals.Api/Hosting/BuildTimeDocument.cs` with:

```csharp
using System.Reflection;

namespace Vitals.Api.Hosting;

/// <summary>
/// Microsoft.Extensions.ApiDescription.Server writes the OpenAPI document during the build by running Program.cs
/// inside its GetDocument.Insider tool (spec 3). Startup work (migrations, seeding, the database itself) is skipped
/// there, so the build never touches a database, and so are hosting startup assemblies such as SpaProxy, so the build
/// never starts the Angular dev server.
/// </summary>
public static class BuildTimeDocument
{
    public const string ToolAssemblyName = "GetDocument.Insider";

    public static bool IsGenerating => Assembly.GetEntryAssembly()?.GetName().Name == ToolAssemblyName;

    /// <summary>The arguments to build the host with: while the document is generated, no hosting startup assembly runs.</summary>
    public static string[] HostArguments(string[] args) => HostArguments(args, IsGenerating);

    public static string[] HostArguments(string[] args, bool isGenerating) =>
        isGenerating ? [.. args, $"--{WebHostDefaults.PreventHostingStartupKey}=true"] : args;
}
```

In `src/Vitals.Api/Program.cs`, replace:

```csharp
var builder = WebApplication.CreateBuilder(args);
```

with:

```csharp
// While the build writes the OpenAPI document, no hosting startup runs (the launch profile's SpaProxy among them).
var builder = WebApplication.CreateBuilder(BuildTimeDocument.HostArguments(args));
```

In `tests/Vitals.Api.Tests/Support/VitalsApiFactory.cs`, replace:

```csharp
/// (<c>Seed:ReferenceData</c>, <c>Seed:SampleData</c>).
/// </summary>
```

with:

```csharp
/// (<c>Seed:ReferenceData</c>, <c>Seed:SampleData</c>). No hosting startup assembly runs, so SpaProxy never starts the
/// Angular dev server from a test.
/// </summary>
```

In `tests/Vitals.Api.Tests/Support/VitalsApiFactory.cs`, replace:

```csharp
        builder.UseSetting("Seed:SampleData", "false");
```

with:

```csharp
        builder.UseSetting("Seed:SampleData", "false");

        // The launch profiles turn on SpaProxy, and spa.proxy.json is copied next to the tests: never let a test host start the Angular dev server.
        builder.UseSetting(WebHostDefaults.PreventHostingStartupKey, "true");
```

- [ ] **Step 3: SpaProxy, the launch profiles and the first-run install**

In `Directory.Packages.props`, replace:

```xml
    <PackageVersion Include="Microsoft.AspNetCore.OpenApi" Version="10.0.12" />
```

with:

```xml
    <PackageVersion Include="Microsoft.AspNetCore.OpenApi" Version="10.0.12" />
    <PackageVersion Include="Microsoft.AspNetCore.SpaProxy" Version="10.0.12" />
```

Replace the whole of `src/Vitals.Api/Vitals.Api.csproj` with:

```xml
<Project Sdk="Microsoft.NET.Sdk.Web">
  <PropertyGroup>
    <!-- Build-time OpenAPI document (spec 3), for client type generation without a running API. -->
    <OpenApiDocumentsDirectory>$(MSBuildThisFileDirectory)../../artifacts/openapi</OpenApiDocumentsDirectory>
    <!-- Development keeps its secret key here (spec 4.7); it is created on the first run. -->
    <UserSecretsId>d2930d78-3c30-4f3e-8d5e-ff201e34f9f6</UserSecretsId>
    <!-- The Angular client (spec 3). Under dotnet run, the launch profiles turn on SpaProxy, which starts its dev server. -->
    <SpaRoot>..\..\client\</SpaRoot>
    <SpaProxyServerUrl>http://localhost:4200</SpaProxyServerUrl>
    <SpaProxyLaunchCommand>npm start</SpaProxyLaunchCommand>
    <ClientDistFolder>$(SpaRoot)dist\vitals\browser\</ClientDistFolder>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Microsoft.AspNetCore.OpenApi" />
    <PackageReference Include="Microsoft.AspNetCore.SpaProxy" />
    <PackageReference Include="Microsoft.Extensions.ApiDescription.Server">
      <PrivateAssets>all</PrivateAssets>
      <IncludeAssets>runtime; build; native; contentfiles; analyzers; buildtransitive</IncludeAssets>
    </PackageReference>
    <PackageReference Include="Scalar.AspNetCore" />
  </ItemGroup>
  <ItemGroup>
    <ProjectReference Include="..\Vitals.Core\Vitals.Core.csproj" />
    <ProjectReference Include="..\Vitals.Data\Vitals.Data.csproj" />
    <!-- EF loads the migrations assembly by name at runtime, so both must ship with the API. -->
    <ProjectReference Include="..\Vitals.Data.Sqlite\Vitals.Data.Sqlite.csproj" />
    <ProjectReference Include="..\Vitals.Data.SqlServer\Vitals.Data.SqlServer.csproj" />
  </ItemGroup>

  <!--
    dotnet run, and only dotnet run (ComputeRunArguments is not part of dotnet build or dotnet test): install the client's
    packages on the first run, and again whenever package-lock.json is newer than the installed packages (after a pull),
    so that SpaProxy can start the Angular dev server. dotnet build and dotnet test never need Node.js. npm writes
    node_modules/.package-lock.json last, so an install that stopped halfway is done again. Visual Studio and Rider don't
    run this target: run npm ci in client/ once before starting from an IDE.
  -->
  <Target Name="InstallClientPackages" BeforeTargets="ComputeRunArguments" DependsOnTargets="CheckNode" Inputs="$(SpaRoot)package-lock.json" Outputs="$(SpaRoot)node_modules\.package-lock.json">
    <Message Importance="high" Text="Installing the Angular client's packages (npm ci in client/)." />
    <Exec WorkingDirectory="$(SpaRoot)" Command="npm ci" />
  </Target>

  <Target Name="CheckNode">
    <Exec Command="node --version" ContinueOnError="true" StandardOutputImportance="low">
      <Output TaskParameter="ExitCode" PropertyName="NodeExitCode" />
    </Exec>
    <Error Condition="'$(NodeExitCode)' != '0'" Text="Node.js is needed to run or publish VITALS with its Angular client. Install Node.js 24.15 or later (see the README)." />
  </Target>
</Project>
```

Replace the whole of `src/Vitals.Api/Properties/launchSettings.json` with:

```json
{
  "$schema": "https://json.schemastore.org/launchsettings.json",
  "profiles": {
    "http": {
      "commandName": "Project",
      "launchBrowser": true,
      "applicationUrl": "http://localhost:5180",
      "environmentVariables": {
        "ASPNETCORE_ENVIRONMENT": "Development",
        "ASPNETCORE_HOSTINGSTARTUPASSEMBLIES": "Microsoft.AspNetCore.SpaProxy"
      }
    },
    "https": {
      "commandName": "Project",
      "launchBrowser": true,
      "applicationUrl": "https://localhost:7180;http://localhost:5180",
      "environmentVariables": {
        "ASPNETCORE_ENVIRONMENT": "Development",
        "ASPNETCORE_HOSTINGSTARTUPASSEMBLIES": "Microsoft.AspNetCore.SpaProxy"
      }
    }
  }
}
```

- [ ] **Step 4: The dev server's proxy**

Create `client/proxy.conf.mjs`:

```js
// The Angular dev server (npm start, started by the API's SpaProxy under dotnet run) sends /api to the API, so the
// browser sees one origin and the sign-in and antiforgery cookies work as they do in production. dotnet run passes
// the API's addresses in ASPNETCORE_URLS; the plain-HTTP one is used, because Development does not redirect to HTTPS
// and the cookies are then not Secure (a wildcard address such as http://+:5180 is reached as localhost). Started on its
// own, the dev server assumes the API's http launch profile.
const target =
  (process.env['ASPNETCORE_URLS'] ?? '')
    .split(';')
    .map((url) => url.trim().replace(/\/\/(\+|\*|0\.0\.0\.0|\[::\])(?=[:/]|$)/, '//localhost'))
    .find((url) => url.startsWith('http://')) ?? 'http://localhost:5180';

export default {
  '/api': {
    target,
    secure: false,
  },
};
```

In `client/angular.json`, replace:

```json
          "builder": "@angular/build:dev-server",
          "configurations": {
```

with:

```json
          "builder": "@angular/build:dev-server",
          "options": {
            "proxyConfig": "proxy.conf.mjs"
          },
          "configurations": {
```

- [ ] **Step 5: Run the tests**

```bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\(" ; dotnet test Vitals.slnx --no-build 2>&1 | grep -E "Passed!|Failed!"
```

Expected: `0 Warning(s)`, `0 Error(s)`, and all green: Core 429, Data 550, Api 606. Neither the build nor the tests ran npm.

- [ ] **Step 6: One command, for real**

Start from no `client/node_modules`, as a fresh clone would. The run uses a scratch database and attachments folder in `/tmp`, so your development database is left alone, and the secret key comes from environment variables, so it neither reads nor writes your user-secrets. (Like any `dotnet run` of the API, it uses the data-protection keys in `~/.aspnet`.) Nothing else may be listening on ports 4200 or 5180:

```bash
lsof -nP -iTCP:4200 -iTCP:5180 -sTCP:LISTEN && echo "something is already on port 4200 or 5180: stop it first"
rm -rf client/node_modules /tmp/vitals-proxy.jar /tmp/vitals-smoke-files; rm -f /tmp/vitals-smoke.db*
export ConnectionStrings__Vitals="Data Source=/tmp/vitals-smoke.db" Storage__AttachmentsPath=/tmp/vitals-smoke-files
export Secrets__ActiveKeyId=smoke Secrets__Keys__smoke=$(openssl rand -base64 32)
dotnet run --project src/Vitals.Api > /tmp/vitals-run.log 2>&1 &
echo $! > /tmp/vitals-run.pid
for i in $(seq 1 300); do curl -s -o /dev/null http://localhost:4200/ && break; sleep 1; done
test -f client/node_modules/.package-lock.json && echo "the first run installed the client's packages"
curl -s -o /dev/null -w "API root: %{http_code} -> %{redirect_url}\n" http://localhost:5180/
curl -s http://localhost:4200/ | grep -o "<title>[^<]*</title>"
P=http://localhost:4200/api/v1
token() { awk '$6=="XSRF-TOKEN"{print $7}' /tmp/vitals-proxy.jar; }
curl -s -c /tmp/vitals-proxy.jar -b /tmp/vitals-proxy.jar -o /dev/null -w "antiforgery through the proxy: %{http_code}\n" $P/auth/antiforgery
curl -s -c /tmp/vitals-proxy.jar -b /tmp/vitals-proxy.jar -o /dev/null -w "sign-in without the header: %{http_code}\n" -H "Content-Type: application/json" -d '{"userName":"admin","password":"Vitals-Admin-1"}' $P/auth/login
curl -s -c /tmp/vitals-proxy.jar -b /tmp/vitals-proxy.jar -H "Content-Type: application/json" -H "X-XSRF-TOKEN: $(token)" -d '{"userName":"admin","password":"Vitals-Admin-1"}' $P/auth/login | jq -c '{signedIn: .displayName}'
curl -s -b /tmp/vitals-proxy.jar $P/me | jq -c '{me: .displayName}'
curl -s -b /tmp/vitals-proxy.jar $P/systems | jq -c '[.items[].name]'
```

Expected:

```
the first run installed the client's packages
API root: 302 -> http://localhost:4200/
<title>VITALS</title>
antiforgery through the proxy: 204
sign-in without the header: 400
{"signedIn":"Administrator"}
{"me":"Administrator"}
["Active Directory","Harbor HR","Keystone Access","Permit Portal","Riverton ERP"]
```

Then open http://localhost:5180 in a browser. It shows "Launching the SPA proxy" briefly (or goes straight on), then the sign-in page on http://localhost:4200/sign-in. A wrong password shows "The user name or password is incorrect."; `admin` / `Vitals-Admin-1` opens the Dashboard placeholder, with the rail on the left and "Administrator" and "Sign out" in the top bar. Reloading keeps you signed in. "Sign out" returns to the sign-in page, and opening http://localhost:4200/knowledge then leads to `/sign-in?returnUrl=%2Fknowledge`. With the system in dark mode the page follows it. The browser console shows only the expected 401s (the signed-out `me` check and the wrong password). Finally open http://localhost:5180/scalar: the API reference renders under its own Content-Security-Policy, "Test Request" and then "Send" on `GET /api/v1/health` answers 200, and the console shows no Content-Security-Policy violation.

Stop the API and the dev server (the processes this run started, and their children), then remove the run's files:

```bash
kill_tree() { for child in $(pgrep -P "$1"); do kill_tree "$child"; done; kill "$1" 2>/dev/null; }
kill_tree $(cat /tmp/vitals-run.pid)
sleep 2; lsof -nP -iTCP:4200 -sTCP:LISTEN || echo "the dev server has stopped"
unset ConnectionStrings__Vitals Storage__AttachmentsPath Secrets__ActiveKeyId Secrets__Keys__smoke
rm -rf /tmp/vitals-smoke.db* /tmp/vitals-smoke-files /tmp/vitals-proxy.jar /tmp/vitals-run.log /tmp/vitals-run.pid
```

Expected: `the dev server has stopped`.

- [ ] **Step 7: Commit**

```bash
git add Directory.Packages.props src/Vitals.Api/Vitals.Api.csproj src/Vitals.Api/Properties/launchSettings.json src/Vitals.Api/Hosting/BuildTimeDocument.cs src/Vitals.Api/Program.cs tests/Vitals.Api.Tests/Support/VitalsApiFactory.cs tests/Vitals.Api.Tests/HostingStartupTests.cs client/proxy.conf.mjs client/angular.json
git commit -m "feat: one command starts the API and the Angular dev server

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 9: Publishing the client into wwwroot

`dotnet publish` builds the client and publishes it under `wwwroot` with its licences, and leaves `appsettings.Development.json` out (Decision 10). Then the published API is run for real: once over HTTP to see what it serves, and once over HTTPS, as production requires, to sign in.

**Files:**
- Modify: `src/Vitals.Api/Vitals.Api.csproj`

- [ ] **Step 1: See what publishing does now**

```bash
rm -rf /tmp/vitals-publish
dotnet publish src/Vitals.Api -c Release -o /tmp/vitals-publish 2>&1 | grep -E "Warn|Error\(|error"
ls /tmp/vitals-publish/wwwroot 2>&1 | head -1; ls /tmp/vitals-publish/appsettings.Development.json
```

Expected: no `wwwroot` (`No such file or directory`), and `appsettings.Development.json` is published.

- [ ] **Step 2: Publish the client, not the development settings**

In `src/Vitals.Api/Vitals.Api.csproj`, replace:

```xml
  <ItemGroup>
    <ProjectReference Include="..\Vitals.Core\Vitals.Core.csproj" />
```

with:

```xml
  <ItemGroup>
    <!-- Development settings (a known admin password, sample data) never leave the developer's machine. -->
    <Content Update="appsettings.Development.json" CopyToPublishDirectory="Never" />
  </ItemGroup>
  <ItemGroup>
    <ProjectReference Include="..\Vitals.Core\Vitals.Core.csproj" />
```

In `src/Vitals.Api/Vitals.Api.csproj`, replace:

```xml
  <Target Name="CheckNode">
```

with:

```xml
  <!-- dotnet publish: build the Angular client for production and publish it into wwwroot, where the API serves it. -->
  <Target Name="PublishClient" AfterTargets="ComputeFilesToPublish" DependsOnTargets="CheckNode">
    <Exec WorkingDirectory="$(SpaRoot)" Command="npm ci" Condition="!Exists('$(SpaRoot)node_modules\.package-lock.json')" />
    <Exec WorkingDirectory="$(SpaRoot)" Command="npm run build" />
    <ItemGroup>
      <ClientFiles Include="$(ClientDistFolder)**" />
      <!-- The licences of the client's packages, the fonts' SIL Open Font License among them, ship with it. -->
      <ClientFiles Include="$(SpaRoot)dist\vitals\3rdpartylicenses.txt" />
      <ResolvedFileToPublish Include="@(ClientFiles->'%(FullPath)')" Exclude="@(ResolvedFileToPublish)">
        <RelativePath>wwwroot\%(RecursiveDir)%(FileName)%(Extension)</RelativePath>
        <CopyToPublishDirectory>PreserveNewest</CopyToPublishDirectory>
        <ExcludeFromSingleFile>true</ExcludeFromSingleFile>
      </ResolvedFileToPublish>
    </ItemGroup>
    <Error Condition="'@(ClientFiles)' == ''" Text="The Angular build produced no files in $(ClientDistFolder)." />
  </Target>

  <Target Name="CheckNode">
```

- [ ] **Step 3: Publish**

```bash
rm -rf /tmp/vitals-publish
dotnet publish src/Vitals.Api -c Release -o /tmp/vitals-publish 2>&1 | grep -E "Warn|Error\(|error|index.html|Vitals.Api ->"
ls /tmp/vitals-publish/wwwroot; ls /tmp/vitals-publish/wwwroot/media | wc -l
ls /tmp/vitals-publish/appsettings*.json
```

Expected: `index.html has no inline scripts or event handlers.`, `Vitals.Api -> /tmp/vitals-publish/`, a `wwwroot` with `3rdpartylicenses.txt`, `favicon.svg`, `index.html`, `main-….js`, `media` and `styles-….css`, 58 font files in `media`, and only `appsettings.json`.

- [ ] **Step 4: What the published API serves**

Run it in Production on a scratch database, with a `HOME` of its own (so its data-protection keys stay out of `~/.aspnet`), over plain HTTP (sign-in needs HTTPS outside Development, so this run only looks at what is served):

```bash
rm -f /tmp/vitals-publish.db*
(cd /tmp/vitals-publish && exec env HOME=/tmp/vitals-publish-home ASPNETCORE_ENVIRONMENT=Production ASPNETCORE_URLS=http://localhost:5190 ConnectionStrings__Vitals="Data Source=/tmp/vitals-publish.db" \
  Secrets__ActiveKeyId=smoke Secrets__Keys__smoke=$(openssl rand -base64 32) Seed__AdminPassword=Publish-Smoke-1 Storage__AttachmentsPath=/tmp/vitals-publish-files \
  ./Vitals.Api > /tmp/vitals-publish.log 2>&1) &
echo $! > /tmp/vitals-publish.pid
for i in $(seq 1 60); do curl -s -o /dev/null http://localhost:5190/api/v1/health && break; sleep 1; done
S=http://localhost:5190
for p in / /sign-in /systems/0199b1a0-0000-7000-8000-000000000001 /knowledge; do curl -s -o /tmp/vitals-body -w "$p -> %{http_code} %{content_type} " $S$p; grep -o "<title>VITALS</title>" /tmp/vitals-body; done
JS=$(grep -o 'main-[A-Z0-9]*\.js' /tmp/vitals-body); curl -s -o /dev/null -w "/main-….js -> %{http_code} %{content_type}\n" $S/$JS
curl -sI $S/$JS | grep -i "cache-control"
for p in /api/v1/nope /api /openapi/v1.json /scalar/ /missing-file.js; do curl -s -o /dev/null -w "$p -> %{http_code} %{content_type}\n" $S$p; done
curl -s -o /dev/null -w "POST /sign-in -> %{http_code}\n" -X POST $S/sign-in
curl -s $S/api/v1/nope | jq -c '{title, status}'
curl -sI $S/systems | grep -iE "content-security|x-frame|x-content-type|referrer|cache-control"
curl -sI $S/api/v1/health | grep -iE "content-security"
kill $(cat /tmp/vitals-publish.pid)
```

The subshell `exec`s the API, so the saved process id is the API's own and `kill` stops it. Expected:

```
/ -> 200 text/html <title>VITALS</title>
/sign-in -> 200 text/html <title>VITALS</title>
/systems/0199b1a0-0000-7000-8000-000000000001 -> 200 text/html <title>VITALS</title>
/knowledge -> 200 text/html <title>VITALS</title>
/main-….js -> 200 text/javascript
Cache-Control: public, max-age=31536000, immutable
/api/v1/nope -> 404 application/problem+json
/api -> 404 application/problem+json
/openapi/v1.json -> 404 application/problem+json
/scalar/ -> 404 application/problem+json
/missing-file.js -> 404 application/problem+json
POST /sign-in -> 405
{"title":"Not Found","status":404}
Cache-Control: no-cache
X-Content-Type-Options: nosniff
X-Frame-Options: DENY
Referrer-Policy: same-origin
Content-Security-Policy: default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; font-src 'self'; connect-src 'self'; object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'
Content-Security-Policy: default-src 'none'; frame-ancestors 'none'
```

(`/openapi` and `/scalar` are 404 because outside Development only administrators see the reference.)

- [ ] **Step 5: Sign in to the published app over HTTPS**

```bash
rm -f /tmp/vitals-publish.db* /tmp/vitals-cert.key /tmp/vitals-cert.crt /tmp/vitals-cert.pfx /tmp/vitals-publish.jar
openssl req -x509 -newkey rsa:2048 -nodes -keyout /tmp/vitals-cert.key -out /tmp/vitals-cert.crt -days 1 -subj "/CN=localhost" -addext "subjectAltName=DNS:localhost" 2>/dev/null
openssl pkcs12 -export -out /tmp/vitals-cert.pfx -inkey /tmp/vitals-cert.key -in /tmp/vitals-cert.crt -passout pass:smoke 2>/dev/null
(cd /tmp/vitals-publish && exec env HOME=/tmp/vitals-publish-home ASPNETCORE_ENVIRONMENT=Production ASPNETCORE_URLS=https://localhost:5191 Kestrel__Certificates__Default__Path=/tmp/vitals-cert.pfx Kestrel__Certificates__Default__Password=smoke \
  ConnectionStrings__Vitals="Data Source=/tmp/vitals-publish.db" Secrets__ActiveKeyId=smoke Secrets__Keys__smoke=$(openssl rand -base64 32) Seed__AdminPassword=Publish-Smoke-1 \
  Storage__AttachmentsPath=/tmp/vitals-publish-files ./Vitals.Api > /tmp/vitals-publish.log 2>&1) &
echo $! > /tmp/vitals-publish.pid
for i in $(seq 1 60); do curl -sk -o /dev/null https://localhost:5191/api/v1/health && break; sleep 1; done
S=https://localhost:5191
token() { awk '$6=="XSRF-TOKEN"{print $7}' /tmp/vitals-publish.jar; }
curl -sk -o /dev/null -w "deep link: %{http_code}\n" $S/systems/42
curl -sk -c /tmp/vitals-publish.jar -b /tmp/vitals-publish.jar -o /dev/null $S/api/v1/auth/antiforgery
curl -sk -c /tmp/vitals-publish.jar -b /tmp/vitals-publish.jar -H "Content-Type: application/json" -H "X-XSRF-TOKEN: $(token)" -d '{"userName":"admin","password":"Publish-Smoke-1"}' $S/api/v1/auth/login | jq -c '{signedIn: .displayName}'
curl -sk -b /tmp/vitals-publish.jar $S/api/v1/systems | jq -c '{total}'
grep -cE "fail|crit" /tmp/vitals-publish.log
kill $(cat /tmp/vitals-publish.pid)
rm -rf /tmp/vitals-publish /tmp/vitals-publish-home /tmp/vitals-publish.db* /tmp/vitals-publish-files /tmp/vitals-publish.log /tmp/vitals-publish.pid /tmp/vitals-publish.jar /tmp/vitals-body /tmp/vitals-cert.key /tmp/vitals-cert.crt /tmp/vitals-cert.pfx
```

Expected: `deep link: 200`, `{"signedIn":"Administrator"}`, `{"total":0}` (no sample data outside Development), and `0` failures logged. Optionally, before the `kill`, open https://localhost:5191/knowledge in a browser (accept the self-signed certificate): it leads to the sign-in page, `admin` / `Publish-Smoke-1` returns to the Knowledge placeholder, and the console shows no Content-Security-Policy violation.

- [ ] **Step 6: Commit**

```bash
git add src/Vitals.Api/Vitals.Api.csproj
git commit -m "feat(api): dotnet publish builds the client into wwwroot

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 10: README, and the whole phase without Node.js

The README describes the one command, the Node.js requirement, the client's scripts, regenerating the types and publishing; its scripts now use the default `http://localhost:5180`. Then the final check: the .NET build and tests with no Node.js on the `PATH` and no `client/node_modules`, and the client's own checks.

**Files:**
- Modify: `README.md`

- [ ] **Step 1: Update the README**

In `README.md`, replace:

```markdown
- .NET 10 SDK (10.0.100 or later)
- Node.js 22+ (from Phase 5 of the Foundation, for the Angular client)
```

with:

```markdown
- .NET 10 SDK (10.0.100 or later)
- Node.js 24.15 or later (or 22.22.3 or later), with npm, for the Angular client. `dotnet build` and `dotnet test` don't need it; `dotnet run` and `dotnet publish` do.
```

In `README.md`, replace:

````markdown

The first run creates a SQLite database at `src/Vitals.Api/App_Data/vitals.dev.db` (ignored by git), applies the migrations, adds the reference data and the sample data (below) and creates the account `admin` with the password `Vitals-Admin-1` (`Seed:AdminPassword` in `appsettings.Development.json`). To start again with a fresh database, stop the API and delete the `App_Data` folder.

The first run also creates the key that secret values are encrypted with, and stores it in your user-secrets for this project (`dotnet user-secrets list --project src/Vitals.Api` shows it). The log says so once: `Created the development secret key 'dev-…' in user-secrets`. Secret values in the development database can only be read with that key, so keep it while you keep the database. `dotnet user-secrets list` prints the key in plain text, so don't paste its output anywhere.

The API reference (Scalar) opens at https://localhost:7180/scalar. The first time you use HTTPS on a machine, trust the development certificate:

```bash
dotnet dev-certs https --trust
```

To run over plain HTTP instead (no certificate needed), use the `http` launch profile. The API reference opens at http://localhost:5180/scalar:

```bash
dotnet run --project src/Vitals.Api --launch-profile http
````

with:

````markdown

This one command starts the API on http://localhost:5180 and, through SpaProxy, the Angular dev server on http://localhost:4200. Open http://localhost:5180: it redirects to the dev server once that is up (a "Launching the SPA proxy" page shows until then). Sign in as `admin`. The dev server reloads the app when a client file changes and sends `/api` to the API, so the browser sees one origin and the sign-in cookie works as in production. Ctrl+C stops both. The first run also installs the client's packages (`npm ci` in `client/`), which takes a minute or two, and `dotnet run` installs them again whenever `client/package-lock.json` changes. Visual Studio and Rider don't run that step: run `npm ci` in `client/` once (and after the lockfile changes) before starting the API from an IDE.

The first run creates a SQLite database at `src/Vitals.Api/App_Data/vitals.dev.db` (ignored by git), applies the migrations, adds the reference data and the sample data (below) and creates the account `admin` with the password `Vitals-Admin-1` (`Seed:AdminPassword` in `appsettings.Development.json`). To start again with a fresh database, stop the API and delete the `App_Data` folder.

The first run also creates the key that secret values are encrypted with, and stores it in your user-secrets for this project (`dotnet user-secrets list --project src/Vitals.Api` shows it). The log says so once: `Created the development secret key 'dev-…' in user-secrets`. Secret values in the development database can only be read with that key, so keep it while you keep the database. `dotnet user-secrets list` prints the key in plain text, so don't paste its output anywhere.

The API reference (Scalar) is at http://localhost:5180/scalar. Development runs over plain HTTP and never redirects to HTTPS (every other environment does). The `https` launch profile also listens on https://localhost:7180; the first time you use HTTPS on a machine, trust the development certificate:

```bash
dotnet dev-certs https --trust
dotnet run --project src/Vitals.Api --launch-profile https
````

In `README.md`, replace:

````markdown

Every POST, PUT and DELETE needs the antiforgery token, sign-in included. Fetch it first, send it back in the `X-XSRF-TOKEN` header, and use the new token that sign-in and sign-out return. With the default `dotnet run` the API listens on https://localhost:7180, and the development certificate is self-signed, so `curl` needs `-k` (trust the certificate with `dotnet dev-certs https --trust`, shown above, and you can drop it):

```bash
curl -sk -c jar -b jar https://localhost:7180/api/v1/auth/antiforgery
curl -sk -c jar -b jar -H "Content-Type: application/json" -H "X-XSRF-TOKEN: $(awk '$6=="XSRF-TOKEN"{print $7}' jar)" \
  -d '{"userName":"admin","password":"Vitals-Admin-1"}' https://localhost:7180/api/v1/auth/login
curl -sk -c jar -b jar https://localhost:7180/api/v1/me
````

with:

````markdown

Every POST, PUT and DELETE needs the antiforgery token, sign-in included. Fetch it first, send it back in the `X-XSRF-TOKEN` header, and use the new token that sign-in and sign-out return. With the default `dotnet run` the API listens on http://localhost:5180:

```bash
curl -s -c jar -b jar http://localhost:5180/api/v1/auth/antiforgery
curl -s -c jar -b jar -H "Content-Type: application/json" -H "X-XSRF-TOKEN: $(awk '$6=="XSRF-TOKEN"{print $7}' jar)" \
  -d '{"userName":"admin","password":"Vitals-Admin-1"}' http://localhost:5180/api/v1/auth/login
curl -s -c jar -b jar http://localhost:5180/api/v1/me
````

In `README.md`, replace:

````markdown
```bash
B=https://localhost:7180/api/v1
token() { awk '$6=="XSRF-TOKEN"{print $7}' jar; }
send() { curl -sk -c jar -b jar -H "Content-Type: application/json" -H "X-XSRF-TOKEN: $(token)" "$@"; }

TEMPLATE=$(curl -sk -b jar $B/templates | jq -r '.[] | select(.name=="Vended System") | .id')
````

with:

````markdown
```bash
B=http://localhost:5180/api/v1
token() { awk '$6=="XSRF-TOKEN"{print $7}' jar; }
send() { curl -s -c jar -b jar -H "Content-Type: application/json" -H "X-XSRF-TOKEN: $(token)" "$@"; }

TEMPLATE=$(curl -s -b jar $B/templates | jq -r '.[] | select(.name=="Vended System") | .id')
````

In `README.md`, replace:

```markdown
send -X POST $B/records/$ID/secrets/credentials/$SECRET/reveal
curl -sk -b jar $B/records/$ID/audit | jq '.items[] | {at, userName, action, entityType}'
```

with:

```markdown
send -X POST $B/records/$ID/secrets/credentials/$SECRET/reveal
curl -s -b jar $B/records/$ID/audit | jq '.items[] | {at, userName, action, entityType}'
```

In `README.md`, replace:

````markdown
```bash
ATTACHMENT=$(curl -sk -c jar -b jar -H "X-XSRF-TOKEN: $(token)" -F "file=@harbor-architecture.png" $B/records/$ID/attachments | jq -r .id)
curl -sk -b jar $B/records/$ID/attachments | jq '.[] | {fileName, contentType, sizeBytes}'
curl -sk -b jar -o downloaded.png $B/attachments/$ATTACHMENT
```

The extension must be allowed (`Storage:AllowedExtensions`) and the content must match it: a PNG must really be a PNG. SVG and HTML are never allowed, and neither are `docx`, `xlsx`, `pptx` and `vsdx` files that contain a macro project (`vbaProject.bin`). The legacy `doc`, `xls` and `ppt` formats can carry macros too and are not in the default list; if an administrator allows them, only their signature is checked, so allow them only if that is acceptable. The content type always comes from the extension. Downloads are sent with `X-Content-Type-Options: nosniff` and a Content-Security-Policy that runs nothing; PNG, JPEG, GIF and WebP images are shown inline and everything else downloads. An attachment that the record still uses cannot be deleted, and archived records keep their attachments readable but take no changes.
````

with:

````markdown
```bash
ATTACHMENT=$(curl -s -c jar -b jar -H "X-XSRF-TOKEN: $(token)" -F "file=@harbor-architecture.png" $B/records/$ID/attachments | jq -r .id)
curl -s -b jar $B/records/$ID/attachments | jq '.[] | {fileName, contentType, sizeBytes}'
curl -s -b jar -o downloaded.png $B/attachments/$ATTACHMENT
```

The extension must be allowed (`Storage:AllowedExtensions`) and the content must match it: a PNG must really be a PNG. SVG and HTML are never allowed, and neither are `docx`, `xlsx`, `pptx` and `vsdx` files that contain a macro project (`vbaProject.bin`). The legacy `doc`, `xls` and `ppt` formats can carry macros too and are not in the default list; if an administrator allows them, only their signature is checked, so allow them only if that is acceptable. The content type always comes from the extension. Downloads are sent with `X-Content-Type-Options: nosniff` and a Content-Security-Policy that runs nothing; PNG, JPEG, GIF and WebP images are shown inline and everything else downloads. An attachment that the record still uses cannot be deleted, and archived records keep their attachments readable but take no changes.

## The Angular client

`client/` is the Angular app (Angular 22: standalone components, signals, zoneless, strict TypeScript, Vitest for unit tests). So far it has the sign-in page and the signed-in frame (the rail with Dashboard, Systems, Knowledge and Search, and the top bar with the user and "Sign out"); the screens themselves come with the record editor and viewer. Its look follows the approved design, Direction A (`docs/design-samples/direction-a-nameplate.html`): `client/src/styles/tokens.css` holds the design's tokens, in light and dark (dark follows the system, or `<html data-theme="dark">`), and the fonts (Barlow Condensed, Martian Mono and Public Sans, under the SIL Open Font License) are installed from npm and served by VITALS itself.

From `client/`:

| Command | What it does |
|---|---|
| `npm start` | The dev server on http://localhost:4200, sending `/api` to the API on http://localhost:5180. `dotnet run` starts it for you. |
| `npm test` | The unit tests (Vitest, in Node with jsdom; no browser needed). |
| `npm run lint` | ESLint with the Angular rules. |
| `npm run build` | A production build in `client/dist/vitals/browser`. |
| `npm run generate:api` | Regenerates `src/app/api/schema.d.ts` from the OpenAPI document. |
| `npm run check:api` | Fails when `src/app/api/schema.d.ts` is out of date with the API. |

The client's types for the API are generated from the OpenAPI document that every `dotnet build` writes to `artifacts/openapi/Vitals.Api.json`, and the generated file is committed. After changing an endpoint or a contract, run `dotnet build Vitals.slnx`, then `npm run generate:api` in `client/`, and commit the result. `npm run check:api` (after a build) fails when someone forgot; a CI pipeline should run it.

The client keeps no tokens of its own. The sign-in cookie is HttpOnly; Angular reads the `XSRF-TOKEN` cookie and sends it back as `X-XSRF-TOKEN` on every POST, PUT and DELETE, and the app fetches a new token at startup and after signing in and out. A 401 from the API sends the user to the sign-in page, which returns them where they were.

## Publish

```bash
dotnet publish src/Vitals.Api -c Release -o out
```

Publishing builds the Angular client for production (`npm ci` if needed, then `npm run build`) and puts it in `out/wwwroot`. `appsettings.Development.json` is left out, so a server never gets the development administrator password or the sample data, whatever environment it is started in. `out/wwwroot/3rdpartylicenses.txt` lists the licences of the client's packages, the fonts' SIL Open Font License among them. The API serves the client's files and answers every other path without a file extension with `index.html`, so a link such as `/systems/…` opens the app there. Paths under `/api`, `/openapi` and `/scalar` never do: an unknown API route is still a 404 problem. `index.html` is never cached; files with the build's content hash in their names are cached for a year. Only GET and HEAD get the app.

Every response carries `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: same-origin` and a Content-Security-Policy. The app's pages may load scripts, fonts, images and data only from VITALS itself (styles may be inline, because Angular adds component styles that way); `npm run build` fails if `index.html` ever gets an inline script, which that policy would block. API responses, the OpenAPI document included, may load nothing. The API reference (Scalar) may also run its own inline scripts and load its fonts from fonts.scalar.com, but still talks only to VITALS. Outside Development only administrators see it.
````

In `README.md`, replace:

````markdown
dotnet test Vitals.slnx
```
````

with:

````markdown
dotnet test Vitals.slnx
cd client && npm ci && npm run lint && npm test && npm run check:api
```

The .NET tests need no Node.js and never start the Angular dev server. The client's commands need `npm ci` once.
````

In `README.md`, replace:

```markdown
| `src/Vitals.Data.Sqlite`, `src/Vitals.Data.SqlServer` | Migrations for each database provider. |
| `src/Vitals.Api` | ASP.NET Core host: sign-in, roles, antiforgery and the HTTP endpoints. |
```

with:

```markdown
| `src/Vitals.Data.Sqlite`, `src/Vitals.Data.SqlServer` | Migrations for each database provider. |
| `src/Vitals.Api` | ASP.NET Core host: sign-in, roles, antiforgery, the HTTP endpoints, and the published Angular client. |
| `client/` | The Angular client. |
```

- [ ] **Step 2: .NET without Node.js**

```bash
mv client/node_modules /tmp/vitals-node_modules-aside
(PATH="$(dirname "$(command -v dotnet)"):/usr/bin:/bin:/usr/sbin:/sbin"; command -v node || echo "no node on the PATH"; dotnet build Vitals.slnx --no-incremental 2>&1 | grep -E "Warn|Error\(" ; dotnet test Vitals.slnx --no-build 2>&1 | grep -E "Passed!|Failed!")
test -d client/node_modules || echo "nothing installed client packages"
mv /tmp/vitals-node_modules-aside client/node_modules
```

Expected: `no node on the PATH`, `0 Warning(s)`, `0 Error(s)`, all green (Core 429, Data 550, Api 606), and `nothing installed client packages`.

- [ ] **Step 3: The client's checks**

```bash
(cd client && npm run lint 2>&1 | grep -E "All files pass linting|error" && npm test 2>&1 | grep -E "Tests " && npm run check:api 2>&1 | tail -1 && npm run build 2>&1 | grep -E "index.html")
git status --short
```

Expected: `All files pass linting.`, `Tests  19 passed (19)`, `src/app/api/schema.d.ts matches the API.`, `index.html has no inline scripts or event handlers.`, and only `M README.md` in the status.

- [ ] **Step 4: Commit**

```bash
git add README.md
git commit -m "docs: README covers the client, the one command and publishing

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

## Phase 5b exit criteria

- `dotnet build Vitals.slnx` reports 0 warnings, and `dotnet test Vitals.slnx` is all green: 429 Core, 550 Data and 606 Api tests, with no Node.js on the `PATH`.
- In `client/`: `npm run lint` reports nothing, `npm test` passes 19 tests, `npm run check:api` finds the committed types up to date, and `npm run build` produces an `index.html` without inline scripts.
- **The client:** Angular 22.2.1, standalone and zoneless, strict; a sign-in page and the signed-in shell with four placeholder screens, styled with Direction A's tokens (light and dark) and self-hosted fonts; an auth guard, Angular's XSRF support with `XSRF-TOKEN`/`X-XSRF-TOKEN`, tokens fetched at startup and after sign-in and sign-out, a 401 that sends the user to sign in and back; types generated from the OpenAPI document (open objects, `ConflictProblem` with both extensions).
- **One command:** `dotnet run --project src/Vitals.Api` installs the client's packages once, starts the API and the Angular dev server, and the browser signs in through the dev server's proxy (Task 8). The build-time document run and the test hosts never start the dev server.
- **Publishing:** `dotnet publish` puts the production build in `wwwroot` and leaves `appsettings.Development.json` out; the API serves the app and its deep links, while `/api`, `/openapi` and `/scalar` keep their 404 problems; sign-in works over HTTPS (Task 9).
- **Headers:** `nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: same-origin` and a Content-Security-Policy on every response, one per kind of path; an endpoint's own header is kept; Scalar works under its policy.
- [ ] **Michael has seen the sign-in page and the shell** (light and dark, wide and narrow) and accepts their styling (Decision 6; the rule that UI styling is approved before it ships).
- [ ] **Still open from Phase 3a:** the first run on a Windows development machine against a real SQL Server (Phase 3a exit criteria). Also try `dotnet run` on Windows once: SpaProxy's launcher and `npm` behave differently there (`npm.cmd`, a PowerShell stop script).

## Next: sub-project 2 (record editor and viewer)

The Foundation is complete with this phase. Sub-project 2 should know the following.

**The client:**
- Put each area in `client/src/app/<area>/`, as standalone OnPush components with signals. The app is zoneless, so state that changes must be a signal (or a resource); nothing re-renders on its own after a plain field changes.
- Reads use `httpResource` (or `resource`) with relative URLs under `apiBase`; writes use `HttpClient`. Relative URLs matter: Angular adds `X-XSRF-TOKEN` only to requests for the app's own origin, which is how POST, PUT and DELETE pass the API's antiforgery check (uploads with `FormData` included; reveal is a POST).
- Types come from `src/app/api/schema.d.ts` through `api/types.ts` (`Schemas['RecordResponse']`). After an API change: `dotnet build Vitals.slnx`, `npm run generate:api`, commit. CI should run `npm run check:api` after the build.
- **409s:** reload when the `ConflictProblem` has `currentConcurrencyStamp` or `currentVersion`; otherwise show its title and keep the user's edits (3b).
- **Session:** `AuthService.user()` is the signed-in user (`roles` lowest first; use it to hide what a role can't do, though the API decides). A 401 already sends the user to sign in. Not built yet: a 400 for a stale antiforgery token should refresh the token (`GET auth/antiforgery`) and retry once.
- **Secrets and attachments (4a, 4b):** save the record first, then `PUT` each new secret value; never keep a revealed value; show inline attachments with `<img src="/api/v1/attachments/{id}">`.
- **Styling:** everything comes from `styles/tokens.css`; the sample (`direction-a-nameplate.html`) has the rest of the components (nameplate header, tables, fields, knowledge entries, dialogs). Dark mode follows the system, and `<html data-theme>` overrides it: a theme switcher should store `theme` in `me/preferences` and set that attribute. Fonts are loaded in the weights the sample uses: Barlow Condensed 500, 600 and 700; Martian Mono 400 and 500; Public Sans 400, 500, 600 and 700.
- **Content-Security-Policy:** the published app may run no inline script, and may load nothing from another origin (`SecurityHeaders.AppPolicy`). Component styles are fine. A rich-text editor (Tiptap) or anything that injects scripts or loads from a CDN must fit that policy, or the policy must change deliberately (and its tests with it). `npm run build` fails if `index.html` gets an inline script.
- **End-to-end tests (Playwright):** run them against the published output over HTTPS, as Task 9 does, or against `dotnet run` through http://localhost:4200. Give the test run its own database and attachments folder and its own secret key (`Secrets__…`), as the smoke tests here do, so nothing touches the developer's data or user-secrets; a published run can also have its own `HOME` (Task 9), which keeps its data-protection keys out of `~/.aspnet`.
- **The API reference** loads its fonts from fonts.scalar.com (allowed in its policy). Scalar's `WithDefaultFonts(false)` would keep administrators' browsers from calling a third party and let the policy drop that host.
- **An API-only start:** both launch profiles start the Angular dev server, so `dotnet run` always needs Node.js. A third profile without SpaProxy would suit backend-only work and scripts.

**Before the first server install (carried from 3a–4b):** persist the data protection keys; handle forwarded headers behind a reverse proxy, restricted to known proxies; SQL Server 2016 or later; the secret key and the attachments folder outside the application folder, backed up with the database.

**Left open:** the Phase 4 list (re-encryption with a new key, audit retention, a link in the To record's history, checking `attachment:` images in rich text, a disk quota, orphaned files); Decision 13's two gaps; a theme switcher; the OpenAPI build writes a data-protection key to `~/.aspnet` (Phase 4b, "Known for later").

## Status at merge (recorded after execution)

- **Delivery:** Tasks 1–10 and the .NET review fixes were merged as PR #10. The client review fixes (two commits that missed that merge) followed in a separate PR.
- **Final counts:** Core 429, Data 565, Api 655, with 0 warnings. The client has 60 tests, and lint is clean.
- **Divergences:** the commit trailers name the model that wrote each commit. The live runs used a temporary `HOME` with `DOTNET_ROOT` set, so nothing touched `~/.aspnet` or user-secrets.
- **Changes after review (.NET):**
  - **HTTPS tests:** tests pin the HTTPS split (Testing redirects and sends HSTS; Development does neither).
  - **One path classifier** (`RequestPaths`) is shared by the headers and the fallback. Encoded `%2F`/`%5C` and disguised first segments (`/api.`, `/api;x`, `//api`) never get the app.
  - **Caching:** only the build's own hashed files are immutable.
  - **New headers:** `Cross-Origin-Opener-Policy` and `Permissions-Policy` on every response.
  - **Publish** reinstalls packages when the lockfile changed, and missing Node.js gives one clean error.
- **Changes after review (client):**
  - **Return URL:** `safeReturnUrl` now refuses control characters, spaces, backslashes and encoded slashes. `/<tab>/evil.com` used to pass and would have redirected off-site after sign-in.
  - **401 handling:** the handler acts only on same-origin `/api/` requests.
  - **Line endings:** `.gitattributes` keeps `schema.d.ts` LF, and the check ignores line endings.
  - **Accessibility:** focus is visible in forced-colors mode; there are `aria-invalid` and `aria-describedby`, focus on the password after a refusal, and repeat errors announced. The shell has a skip link, moves focus to the heading on navigation, has no double announcement and guards sign-out.
  - **Tests:** XSRF, session, guard and interceptor tests cover the failure paths.
- **Publish smoke log:** an intermittent Kestrel `SslStream` "encryption operation failed (Bad address)" on macOS while closing an HTTP/2 connection. There is no VITALS code in the stack, and seven reruns were clean.
- **Still open:**
  - ~~**The sign-in page's styling was not accepted.**~~ **Resolved after merge:** Michael chose the Legend plate design from three samples. It replaced the page in PR #12, and the security review's fixes followed (design log, "The sign-in page").
  - **Contrast:** input and button borders (`--c-hairline-strong`) are below 3:1. The sign-in page uses `--c-steel` instead; the rest of the app decides this in sub-project 2.
  - **First run on Windows:** SQL Server, `dotnet run` and SpaProxy.
