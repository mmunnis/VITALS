# VITALS: running on two or more servers, plan 2: the line, the lock and what a load balancer needs. Implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ] `) syntax for tracking.

**Goal:** The second half of the multi-server deployment task (the multi-server spec, sections 3.3 to 3.7, 5 and 6), on the shared storage plan 1 built. The bulk export line moves from one server's memory into the database: the per-person and twenty-waiting rules hold across servers, a worker on every server takes the next job under a lease it renews, one job runs at a time across all servers, a server that dies has its job taken over, and the finished `.zip` waits in the database in 4 MB chunks, downloadable from any server. Startup work runs under a startup lock (`sp_getapplock` on SQL Server). Forwarded headers are believed from the configured proxies only. `GET api/v1/health/ready` tells a load balancer when a server can take people. Two API hosts on one database show it working end to end, and the README gets "Two or more servers".

**Architecture:**
- **API:** `Exports/BulkExportQueue` (the line in `BulkExportJobs` and `BulkExportChunks`: starting, taking under a lease, renewing, progress, failing, giving back, storing and finishing the file, reading, downloading, the sweep), `Exports/BulkExportFiles` (this server's folder where a `.zip` is made), `Exports/BulkExportWorker` (takes and runs jobs, renews their lease, gives them back when VITALS stops), `Exports/BulkExportSweeper`, `Endpoints/BulkExportEndpoints` on the queue; `Hosting/StartupLock` (`IStartupLock`: `SqlServerStartupLock`, `NoStartupLock`) around the startup work; `Http/ProxySetup` (`Proxy:KnownProxies`, `Proxy:KnownNetworks`, `Proxy:ForwardLimit`); `Hosting/ServerReadiness` and `GET health/ready`; health probes never redirected to HTTPS.
- **No migration** (plan 1 made the tables); the client's types regenerated twice (a summary, the new endpoint); no client code.
- **Docs:** README ("Two or more servers", the settings, the deployment notes) and the design log.

**Tech Stack:** as plan 1. No new package (SQL Server's client comes with EF Core's SQL Server provider).

**Spec:** the multi-server spec (`docs/superpowers/specs/2026-10-07-vitals-multi-server-design.md`) sections 3.3 to 3.7, 5 and 6; the exports spec sections 3c, 8 and 9. **Earlier plan:** `docs/superpowers/plans/2026-10-07-multi-server-1-storage.md` (the same branch and pull request). **Samples:** none (no screen changes in this plan).

**Out of scope here:** shared rate limits, object storage, a shared search index, container manifests (the multi-server spec, section 7).

---

## Binding notes handled here

| Requirement or note (source) | Where |
|---|---|
| `BulkExportJobs` replaces the in-memory queue: owner, format, chosen systems, archived flag, status, sequence, lease owner and expiry, progress, error, timestamps (the multi-server spec, 3.3) | Plan 1 Task 2, Task 8, Decision 73 |
| A worker on every server takes the oldest waiting job by setting a lease in one conditional update, only if no other job holds an unexpired lease: one job at a time across servers (3.3) | Task 8, Decisions 73 and 74 |
| The lease renewed while working; a server that dies has its job started again from the beginning by another (3.3, 5) | Tasks 8, 9 and 13, Decision 74 |
| One waiting or running job a person (409), at most 20 waiting (503), a place in line from the order asked, owner-only (404), a new job removes the person's undownloaded file (3.3) | Tasks 8 and 9, Decision 73 |
| `BulkExportChunks` holds the finished `.zip` in 4 MB chunks; either server streams the download; the 1 GB cap stays; chunks deleted after the download or a day; the clean-up runs on any server and is safe when two run together (3.3) | Tasks 8 and 9, Decision 75 |
| Jobs still build the `.zip` in the temporary folder with the free-space check; partial files deleted at shutdown (3.3) | Task 9, Decision 74 |
| A lease expiring mid-job restarts it on another server, shown as running again, the old partial output discarded; downloads owner-only; files never on a shared disk (5) | Tasks 8, 9 and 13 |
| Rate limits stay per server, the README explains the effect and how to halve them (3.4) | Task 14 |
| Startup lock: SQL Server `sp_getapplock` on a dedicated connection with a timeout; SQLite a no-op; a server that can't get it fails startup with a clear log line (3.5, 5) | Task 10, Decision 76 |
| Forwarded headers only from `Proxy:KnownProxies` (IPs) and `Proxy:KnownNetworks` (CIDR), for `X-Forwarded-For` and `X-Forwarded-Proto`; nothing configured, ignored (3.6, 5) | Task 11, Decision 77 |
| `GET api/v1/health/ready`: 503 until startup work (and this server's first index build or catch-up) has finished, then 200; anyone may call it; `GET api/v1/health` stays a liveness check (3.6) | Task 12, Decision 78 |
| README "Two or more servers": the same settings everywhere, the probe, no sticky sessions, what stays on each server, rate limits, moving attachments, backups (3.7) | Task 14 |
| Tests: the bulk queue (lease taking, renewal, expiry and takeover, one running job, the caps, the place in line), chunked bulk files and their clean-up; two API hosts on one SQLite file (a shared sign-in, an upload downloaded from the other, a bulk job run once and downloaded from the other, a takeover after a host stops); readiness; forwarded headers from a known and an unknown proxy; the startup lock on SQLite; the SQL Server lock by the model check and a unit test of its SQL (6) | Tasks 8 to 13, Decision 79 |
| All existing tests of attachments, exports, bulk export and search pass on the database store; Playwright passes (6) | Every task's run; the exit criteria |
| An independent review of the plans and code while they were written (the brief) | Decision 80 |
| Exit criteria are the plan's own checks (Michael, 2026-10-05) | "Exit criteria" below |

## Decisions this plan makes (not settled by the spec or the design log)

Numbered on from plan 1 (Decisions 65 to 72). Task 14 records the decisions of both plans in `docs/design-log.md`.

73. **The line in the database.** Starting and taking a job each begin their transaction by raising the counter row `BulkExport:Line` (made, if missing, before the transaction; the update must touch exactly that row): the second server waits for the first to commit, then sees what it did, under SQL Server's READ COMMITTED with or without row versioning (each statement after the wait reads anew). The raised value is a start's place in line (`Sequence`). Inside that lock a start refuses a second active job for the person (409, naming it) and a 21st waiting job (503); the unique index on the active owner (plan 1) is a second safety net. The job, its `BulkExport` Create audit event and the removal of the person's ready file (as "replaced") commit together, so a request that can't be audited doesn't happen. Taking first checks, without the lock, that there is something to take, so the polls of idle servers write nothing. A job's chosen systems are kept as JSON, by the names they had when chosen. Everything the API answers is read from the database on whichever server is asked; a ready file whose day has passed is answered as removed ("expired") from that moment, before the sweep records it. A person's newest job is their newest of the last week (finished jobs are forgotten after seven days), so `GET exports/bulk/latest` no longer forgets at a restart.
74. **Leases and workers.** A take sets `Running`, a new `Attempt` (one more), the server's name (machine, process and host) and a lease of two minutes, in one update conditioned on the job as it was read (its id, attempt, state and lease). Only that attempt can then record progress, renew (every 30 seconds, from a loop of its own; a renewal that finds the job no longer its own stops the job, one that fails for a moment is retried), fail it, store its file or finish it. A server that stops cleanly puts its job back at the front of the line (`Waiting`), deletes its partial files and stored chunks, and another server takes it at once; a server that dies leaves its lease to run out, and the job is taken over and started from the beginning (its earlier chunks deleted; its systems' `Export` audit events are recorded again). A job taken over `MaxTakeovers` (3) times after its server died (a job that kills the server) fails as `system`; a rolling restart never fails one. Each server's worker polls every 5 seconds and is woken at once when a bulk export is asked for on its server. The `.zip` is made in the server's own folder as before (free-space checks, owner-only permissions, the 1 GB cap); a cancellation that surfaces as another error (a database call cut short) is treated as stopping or as a lost lease, never as a failure. A server whose lease another took over discards what it made and changes nothing.
75. **The file and the clean-up.** The finished `.zip` is stored in `BulkExportChunks` (4 MB a chunk, keyed by job, attempt and index, each chunk its own statement so a large file never holds a long transaction), then the job is made ready only when that attempt's chunks are all there and add up to its size (otherwise it fails as `storage`). Downloads read it a chunk at a time from the database on any server, are audited as before, and once sent in full mark the job removed ("downloaded"), in a scope of their own. A removed file's chunks (downloaded, replaced or expired) stay an hour more, so a download under way finishes; the sweep (every server, every 10 minutes, each step one statement) marks ready files whose day has passed as expired, deletes every chunk no running or ready attempt owns (or that a file removed less than an hour ago owns), forgets finished jobs after a week, and removes this server's own leftover files a day old, never the running job's.
76. **The startup lock.** Migrations, roles, reference data, the admin account and sample data run while `IStartupLock` is held; the warning about unreadable secret values and readiness follow it. On SQL Server, `sp_getapplock` with `@LockMode = 'Exclusive'`, `@LockOwner = 'Session'`, resource `VITALS:Startup` (EF Core's migrations take a lock of their own) and `@LockTimeout` from `Startup:LockTimeoutSeconds` (300, from 1 to 3,600; the command may run 30 seconds longer), on an unpooled connection of its own so the session ends with it; a result below 0 (a timeout, a cancellation, a deadlock, an error) stops startup with a critical log line saying which; the lock is released explicitly, and a failure to release it never hides the startup's own error (closing the session releases it too). On SQLite it is nothing to wait for: a SQLite file can't be shared between servers. SQL Server isn't available where VITALS is built, so the lock is checked by the SQL it sends and how it reads the answer; it is on the "first run on Windows" list.
77. **Forwarded headers.** `Proxy:KnownProxies` (addresses; an IPv4 one is also added in its IPv4-mapped IPv6 form) and `Proxy:KnownNetworks` (CIDR, ASP.NET Core 10's `KnownIPNetworks`), `Proxy:ForwardLimit` (1, from 1 to 10); ASP.NET Core's default trust of the loopback address is cleared; with nothing listed the middleware isn't added at all. It runs first in the pipeline, so HTTPS redirection, HSTS, Secure cookies and the rate limit's per-address count see what the proxy saw. A value that isn't an address or a network stops startup, saying which. The startup warning about HTTPS isn't given when a proxy is listed, and now says how to list one.
78. **Readiness.** `ServerReadiness` (a singleton) is ready once startup work is done and this server's indexer has completed one poll that opened (and, if needed, rebuilt) the index, and not while the server stops. `GET api/v1/health/ready` answers 200 `{"status":"ready"}` or 503 `{"status":"starting"}`, anonymous, `Cache-Control: no-store`. Startup work runs before the server listens, so in practice the 503 covers the search index's first build or catch-up, and the moment the server stops. Neither health endpoint is redirected to HTTPS, so a load balancer probing over plain HTTP gets an answer.
79. **The two-server tests.** Two hosts share one SQLite file (`Pooling=False`) and database keys (`Testing:DatabaseKeys`); the same browser is two sessions with the same cookies, one on each host. A server's death is simulated by ending its lease in the database while its renderer is held (a real one renews only every 30 seconds); the other server's worker is asked to run at once. The queue's tests of two servers asking or taking at the same moment run on a SQLite file, where every write transaction waits for the one before anyway, so they show the rules hold but can't prove the counter row's lock on SQL Server: that is on the "first run on Windows" list, with READ_COMMITTED_SNAPSHOT on and off.
80. **An independent review** read both plans and their code while they were written, in two rounds, with a security lens on chunked storage, the file move, leases and takeovers, the startup lock, forwarded-header trust and the data-protection keys. Found and fixed:
    - The move could have run on a server without the old folder and marked every file missing for good; it now runs only where the folder holds files. A moved file whose attachment was replaced meanwhile, or a logo no longer used, leaves nothing behind. Search's text pass waits for the move before calling a file missing.
    - Importing old key files could keep nobody signed in (the application name changes) and would have stored keys unencrypted under a certificate: dropped (plan 1, Decision 71). Keys kept unencrypted now give a warning at every start.
    - The line's counter row is made before any transaction relies on it as a lock, and the lock's update must touch it; idle polls don't take the lock; takes are conditioned on the lease as read; a clean restart no longer counts toward the takeover cap; failing or giving back a job never deletes a file another attempt finished; a file is ready only when its chunks are whole; a removed file's chunks outlive it by an hour so downloads under way finish; cancellations that surface as other errors no longer fail a job.
    - The startup lock reads `sp_getapplock`'s return code, waits as long as its timeout (the command timeout had been 30 seconds), uses a resource of its own and an unpooled connection, and never lets a failed release hide the startup's error.
    - `Proxy:ForwardLimit`; an IPv4 proxy reaching a dual-stack server; health probes not redirected; readiness while stopping and never cached.
    - A 4 MB copy per stored chunk avoided; an export no longer fails when one of its files is deleted while it is read.
    - Tests that didn't prove what they said: loopback trust cleared when a proxy is listed, a client-written `X-Forwarded-For`, the startup work done inside the lock, the takeover cleaning up after itself (and never hanging), a released job's place in line.
    - Accepted (recorded in the design log): SQL Server tested only through its model and the lock's SQL; the queue's concurrency tests on SQLite; clocks kept in sync by the servers' own (a warning when a lease ends further ahead than one lasts); a lost lease noticed one system late (one more `Export` event); readiness's 503 while stopping lasting only until the server stops listening; orphan chunks after a crash between storing an upload and saving its row; a certificate rotation signing everyone out once.

## Conventions for every task

- Continue on `feature/deploy-multi-server`, after plan 1's tasks. This plan's last task fills in "Status at merge"; then the pull request.
- Run every command from the repository root, with .NET 10 and Node.js 24 on the `PATH`. Commit trailers name the model that wrote the commit.
- `dotnet build` and `dotnet test` never need Node.js; regenerating the client's types (Tasks 9 and 12) and the exit criteria do, after `npm ci` in `client/`.
- A test file that doesn't compile fails the whole build, so a task's "see them fail" step shows the first compile errors.
- **Ports:** Playwright runs on 5380 and 4400 (plan 1, Task 1); any free pair will do.
- **Counts at the start** (where plan 1 ended): Search 99, Export 191, Core 565, Data 740, Api 818 tests; the client 666; Playwright 79. The expected outputs below show each task's counts.

## File map (created or changed in this plan)

```
src/Vitals.Api/Exports/BulkExportQueue.cs, BulkExportFiles.cs (new);   the line in the database; this server's folder; the worker and
  BulkExportWorker.cs, BulkExportSweeper.cs; BulkExports.cs (deleted)     the sweep on it
src/Vitals.Api/Endpoints/BulkExportEndpoints.cs, SystemEndpoints.cs    the endpoints on the queue; GET health/ready
src/Vitals.Api/Hosting/StartupLock.cs, ServerReadiness.cs (new);       the startup lock; readiness; the lock's timeout
  StartupWork.cs, DatabaseSetup.cs, StorageSetup.cs
src/Vitals.Api/Http/ProxySetup.cs (new), Program.cs,                   forwarded headers; the registrations; readiness after the first
  Search/SearchIndexer.cs                                              index build
client/src/app/api/schema.d.ts                                        regenerated
README.md, docs/design-log.md
tests/…                                                              the tests of each task
```

---

### Task 8: The bulk export line in the database

Decisions 73 to 75. `BulkExportQueue` is built beside the in-memory line, not yet used: starting a job (the rules, the
audit event, the replaced file, in one transaction serialised by the line's counter), taking it under a lease,
renewing, progress, failing, giving it back, storing and finishing its file, reading, downloading and the sweep. The
tests run on a SQLite file with a fake clock, as two servers would: each call a context and connection of its own.

**Files:**
- Create: `src/Vitals.Api/Exports/BulkExportQueue.cs`
- Modify: `src/Vitals.Api/Exports/BulkExports.cs`
- Test: `tests/Vitals.Api.Tests/BulkExportQueueTests.cs`

- [ ] **Step 1: The failing tests**

Create `tests/Vitals.Api.Tests/BulkExportQueueTests.cs`:

~~~~csharp
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Vitals.Api.Exports;
using Vitals.Core.Export;
using Vitals.Data;
using Vitals.Data.Entities;

namespace Vitals.Api.Tests;

/// <summary>
/// The line of bulk exports in the database (the multi-server spec, 3.3 and 6): one a person and twenty waiting, whoever's
/// server asks; one running at a time across servers, under a lease that is renewed, runs out and is taken over; the
/// finished file in 4 MB chunks, downloaded once; and the clean-up.
/// </summary>
public sealed class BulkExportQueueTests : IDisposable
{
    private static readonly IReadOnlyList<ChosenSystem> Two = [new(Guid.CreateVersion7(), "Harbor HR"), new(Guid.CreateVersion7(), "SQLCLUS01")];

    private readonly string _file = Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}.db");
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 10, 7, 12, 0, 0, TimeSpan.Zero));

    public BulkExportQueueTests()
    {
        using var db = Context();
        db.Database.Migrate();
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        foreach (var suffix in new[] { string.Empty, "-journal", "-wal", "-shm" })
        {
            File.Delete(_file + suffix);
        }
    }

    /// <summary>A context of its own, on a connection of its own, as each request and each server has.</summary>
    private VitalsDbContext Context()
    {
        var options = new DbContextOptionsBuilder<VitalsDbContext>();
        VitalsDbOptions.Configure(options, DatabaseProvider.Sqlite, $"Data Source={_file};Pooling=False");
        return new(options.Options);
    }

    private async Task<T> OnAsync<T>(Func<BulkExportQueue, Task<T>> work)
    {
        await using var db = Context();
        return await work(new BulkExportQueue(db, _clock, NullLogger<BulkExportQueue>.Instance));
    }

    private Task<BulkExportStart> StartAsync(Guid user, IReadOnlyList<ChosenSystem>? chosen = null) =>
        OnAsync(q => q.StartAsync(ExportFormat.Html, includeArchived: chosen is null, chosen, user, "Ana Okafor", (_, _) => Task.CompletedTask));

    private static byte[] Zip(int length)
    {
        var bytes = new byte[length];
        Random.Shared.NextBytes(bytes);
        return bytes;
    }

    /// <summary>A job taken by <paramref name="server"/>, its file stored and finished.</summary>
    private async Task<BulkExportJob> ReadyAsync(Guid user, byte[] zip, string server = "one")
    {
        var started = (await StartAsync(user, Two)).Started!;
        var taken = (await OnAsync(q => q.TakeAsync(server)))!;
        Assert.Equal(started.Id, taken.Id);
        await OnAsync(q => q.StoreFileAsync(taken.Id, taken.Attempt, new MemoryStream(zip)));
        Assert.True(await OnAsync(q => q.FinishAsync(taken.Id, taken.Attempt, new BulkExportFinished("vitals-export-2026-10-07.zip", zip.Length, 2, ["Zz Retired Kiosk"], 10, 20))));
        return (await OnAsync(q => q.FindAsync(taken.Id)))!;
    }

    private async Task<int> ChunksAsync(Guid id)
    {
        await using var db = Context();
        return await db.BulkExportChunks.CountAsync(c => c.JobId == id);
    }

    [Fact]
    public async Task Each_person_has_one_waiting_or_running_and_twenty_wait_at_most()
    {
        var ana = Guid.CreateVersion7();
        var first = (await StartAsync(ana, Two)).Started!;

        var again = await StartAsync(ana);
        var others = new List<BulkExportStart>();
        for (var i = 0; i < BulkExportQueue.MaxWaiting; i++)
        {
            others.Add(await StartAsync(Guid.CreateVersion7()));
        }

        Assert.Equal((null, first.Id, false), (again.Started, again.Active!.Id, again.LineFull));
        Assert.Equal((BulkExportState.Waiting, ExportFormat.Html, false, "SQLCLUS01"), (first.State, first.Format, first.IncludeArchived, first.Chosen![1].Name));
        Assert.Equal(BulkExportQueue.MaxWaiting - 1, others.Count(o => o.Started is not null));
        Assert.True(others[^1].LineFull);
    }

    [Fact]
    public async Task Two_servers_asking_at_the_same_moment_keep_both_rules()
    {
        var ana = Guid.CreateVersion7();

        var same = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Task.Run(() => StartAsync(ana))));
        var many = await Task.WhenAll(Enumerable.Range(0, 24).Select(_ => Task.Run(() => StartAsync(Guid.CreateVersion7()))));

        Assert.Single(same, s => s.Started is not null);
        Assert.Equal(3, same.Count(s => s.Active is not null));
        Assert.Equal(BulkExportQueue.MaxWaiting - 1, many.Count(s => s.Started is not null));
        Assert.Equal(5, many.Count(s => s.LineFull));
    }

    [Fact]
    public async Task A_request_that_cannot_be_recorded_does_not_happen()
    {
        var ana = Guid.CreateVersion7();

        await Assert.ThrowsAsync<InvalidOperationException>(() => OnAsync(q => q.StartAsync(ExportFormat.Pdf, false, Two, ana, "Ana Okafor", (_, _) => throw new InvalidOperationException("The audit log is down."))));

        Assert.Null(await OnAsync(q => q.LatestAsync(ana)));
        Assert.NotNull((await StartAsync(ana, Two)).Started);
    }

    [Fact]
    public async Task A_person_sees_only_their_own_and_their_newest()
    {
        var (ana, marcus) = (Guid.CreateVersion7(), Guid.CreateVersion7());
        var first = await ReadyAsync(ana, Zip(10));
        var second = (await StartAsync(ana, Two)).Started!;

        Assert.Equal(first.Id, (await OnAsync(q => q.GetAsync(first.Id, ana)))!.Id);
        Assert.Null(await OnAsync(q => q.GetAsync(first.Id, marcus)));
        Assert.Equal(second.Id, (await OnAsync(q => q.LatestAsync(ana)))!.Id);
        Assert.Null(await OnAsync(q => q.LatestAsync(marcus)));
    }

    [Fact]
    public async Task One_job_runs_at_a_time_across_servers_in_the_order_they_were_asked_for()
    {
        var first = (await StartAsync(Guid.CreateVersion7())).Started!;
        var second = (await StartAsync(Guid.CreateVersion7())).Started!;
        var third = (await StartAsync(Guid.CreateVersion7())).Started!;
        Assert.Equal((1, 2, 3), (await OnAsync(q => q.PlaceInLineAsync(first)), await OnAsync(q => q.PlaceInLineAsync(second)), await OnAsync(q => q.PlaceInLineAsync(third))));

        var taken = await Task.WhenAll(Task.Run(() => OnAsync(q => q.TakeAsync("one"))), Task.Run(() => OnAsync(q => q.TakeAsync("two"))));

        var running = Assert.Single(taken, t => t is not null)!;
        Assert.Equal((first.Id, BulkExportState.Running, 1), (running.Id, running.State, running.Attempt));
        Assert.Null(await OnAsync(q => q.PlaceInLineAsync(running)));
        Assert.Equal((2, 3), (await OnAsync(q => q.PlaceInLineAsync(second)), await OnAsync(q => q.PlaceInLineAsync(third))));
        Assert.Null(await OnAsync(q => q.TakeAsync("two")));

        Assert.True(await OnAsync(q => q.FailAsync(running.Id, running.Attempt, BulkExportFailure.System, "Harbor HR")));

        Assert.Equal(second.Id, (await OnAsync(q => q.TakeAsync("two")))!.Id);
        Assert.Equal(2, await OnAsync(q => q.PlaceInLineAsync(third)));
        Assert.NotNull((await StartAsync(running.StartedById)).Started);
    }

    [Fact]
    public async Task A_lease_that_is_renewed_holds_and_one_that_runs_out_is_taken_over_from_the_start()
    {
        var started = (await StartAsync(Guid.CreateVersion7())).Started!;
        var one = (await OnAsync(q => q.TakeAsync("one")))!;
        Assert.True(await OnAsync(q => q.ProgressAsync(one.Id, one.Attempt, 12, 7, "Harbor HR")));
        await OnAsync(q => q.StoreFileAsync(one.Id, one.Attempt, new MemoryStream(Zip(5))));

        _clock.Advance(BulkExportQueue.LeaseLength - TimeSpan.FromSeconds(10));
        Assert.True(await OnAsync(q => q.RenewAsync(one.Id, one.Attempt)));
        _clock.Advance(TimeSpan.FromSeconds(30));
        Assert.Null(await OnAsync(q => q.TakeAsync("two")));

        _clock.Advance(BulkExportQueue.LeaseLength);
        var two = (await OnAsync(q => q.TakeAsync("two")))!;

        Assert.Equal((started.Id, 2, BulkExportState.Running, 0, 0, (string?)null), (two.Id, two.Attempt, two.State, two.Total, two.Done, two.Current));
        Assert.Equal(0, await ChunksAsync(started.Id));
        Assert.False(await OnAsync(q => q.RenewAsync(one.Id, one.Attempt)));
        Assert.False(await OnAsync(q => q.ProgressAsync(one.Id, one.Attempt, 12, 8, "Keystone Access")));
        Assert.False(await OnAsync(q => q.FailAsync(one.Id, one.Attempt, BulkExportFailure.System, "Keystone Access")));
        Assert.Equal(BulkExportState.Running, (await OnAsync(q => q.FindAsync(started.Id)))!.State);
    }

    [Fact]
    public async Task A_job_given_back_is_taken_at_once_however_often_and_one_taken_over_too_often_fails()
    {
        var job = (await StartAsync(Guid.CreateVersion7())).Started!;
        var next = (await StartAsync(Guid.CreateVersion7())).Started!;

        // A rolling restart: each server gives the job back as it stops.
        for (var attempt = 1; attempt <= BulkExportQueue.MaxTakeovers + 1; attempt++)
        {
            var taken = (await OnAsync(q => q.TakeAsync($"server {attempt}")))!;
            Assert.Equal((job.Id, attempt), (taken.Id, taken.Attempt));
            await OnAsync(async q => { await q.ReleaseAsync(taken.Id, taken.Attempt); return 0; });
            Assert.Equal((BulkExportState.Waiting, 1), ((await OnAsync(q => q.FindAsync(job.Id)))!.State, await OnAsync(q => q.PlaceInLineAsync(job))));
        }

        // A job that stops every server running it: its leases run out.
        for (var takeover = 0; takeover <= BulkExportQueue.MaxTakeovers; takeover++)
        {
            Assert.Equal(job.Id, (await OnAsync(q => q.TakeAsync($"crashing {takeover}")))!.Id);
            _clock.Advance(BulkExportQueue.LeaseLength + TimeSpan.FromSeconds(1));
        }

        var after = (await OnAsync(q => q.TakeAsync("server 9")))!;

        Assert.Equal(next.Id, after.Id);
        var failed = (await OnAsync(q => q.FindAsync(job.Id)))!;
        Assert.Equal((BulkExportState.Failed, BulkExportFailure.System), (failed.State, failed.Failure));
        Assert.NotNull((await StartAsync(job.StartedById)).Started);
    }

    [Fact]
    public async Task Failing_or_giving_back_a_job_another_attempt_finished_keeps_its_file()
    {
        var ready = await ReadyAsync(Guid.CreateVersion7(), Zip(10));

        Assert.False(await OnAsync(q => q.FailAsync(ready.Id, ready.Attempt, BulkExportFailure.Storage, null)));
        await OnAsync(async q => { await q.ReleaseAsync(ready.Id, ready.Attempt); return 0; });

        Assert.Equal((BulkExportState.Ready, 1), ((await OnAsync(q => q.FindAsync(ready.Id)))!.State, await ChunksAsync(ready.Id)));
    }

    [Fact]
    public async Task The_finished_file_is_kept_in_4_MB_chunks_and_downloaded_once()
    {
        var ana = Guid.CreateVersion7();
        var zip = Zip((2 * BulkExportQueue.ChunkBytes) + 7);

        var ready = await ReadyAsync(ana, zip);

        Assert.Equal((BulkExportState.Ready, zip.LongLength, 3, "Zz Retired Kiosk"), (ready.State, ready.SizeBytes, await ChunksAsync(ready.Id), Assert.Single(ready.NotExported)));
        Assert.Equal((ready.FinishedAt + BulkExportQueue.KeptFor, 2, 10L, 20L), (ready.ExpiresAt, ready.SystemFiles, ready.JsonBytes, ready.ReadmeBytes));
        await using (var db = Context())
        {
            var queue = new BulkExportQueue(db, _clock, NullLogger<BulkExportQueue>.Instance);
            await using var file = (await queue.OpenFileAsync(ready))!;
            using var copy = new MemoryStream();
            await file.CopyToAsync(copy);
            Assert.Equal(zip, copy.ToArray());
        }

        await OnAsync(async q => { await q.DownloadedAsync(ready.Id, ready.Attempt); return 0; });

        var removed = (await OnAsync(q => q.FindAsync(ready.Id)))!;
        Assert.Equal((BulkExportState.Removed, BulkExportRemoval.Downloaded), (removed.State, removed.RemovedBecause));
        _clock.Advance(BulkExportQueue.RemovedGrace);
        await OnAsync(q => q.SweepAsync());
        Assert.Equal(0, await ChunksAsync(ready.Id));
        Assert.Null(await OnAsync(q => q.OpenFileAsync(ready)));
    }

    [Fact]
    public async Task A_file_not_whole_in_the_database_is_never_made_ready()
    {
        var started = (await StartAsync(Guid.CreateVersion7())).Started!;
        var taken = (await OnAsync(q => q.TakeAsync("one")))!;
        await OnAsync(q => q.StoreFileAsync(taken.Id, taken.Attempt, new MemoryStream(Zip(BulkExportQueue.ChunkBytes + 1))));
        await using (var db = Context())
        {
            await db.BulkExportChunks.Where(c => c.ChunkIndex == 1).ExecuteDeleteAsync();
        }

        await Assert.ThrowsAsync<IOException>(() => OnAsync(q => q.FinishAsync(taken.Id, taken.Attempt, new BulkExportFinished("x.zip", BulkExportQueue.ChunkBytes + 1, 1, [], 1, 1))));

        Assert.Equal(BulkExportState.Running, (await OnAsync(q => q.FindAsync(started.Id)))!.State);
    }

    [Fact]
    public async Task A_persons_next_export_replaces_their_waiting_file_and_nobody_elses()
    {
        var (ana, marcus) = (Guid.CreateVersion7(), Guid.CreateVersion7());
        var anas = await ReadyAsync(ana, Zip(10));
        var marcuss = await ReadyAsync(marcus, Zip(10), server: "two");

        await StartAsync(ana);

        var replaced = (await OnAsync(q => q.FindAsync(anas.Id)))!;
        Assert.Equal((BulkExportState.Removed, BulkExportRemoval.Replaced), (replaced.State, replaced.RemovedBecause));
        Assert.Equal(BulkExportState.Ready, (await OnAsync(q => q.FindAsync(marcuss.Id)))!.State);
    }

    [Fact]
    public async Task A_file_is_removed_a_day_after_it_was_finished_and_the_sweep_cleans_up_on_any_server()
    {
        var ready = await ReadyAsync(Guid.CreateVersion7(), Zip(10));
        var replaced = await ReadyAsync(Guid.CreateVersion7(), Zip(10), server: "two");
        await StartAsync(replaced.StartedById);
        await using (var db = Context())
        {
            db.BulkExportChunks.Add(new BulkExportChunkEntity { JobId = Guid.NewGuid(), Attempt = 1, ChunkIndex = 0, Data = [1] });
            await db.SaveChangesAsync();
        }

        // Only the chunks nothing owns go at once; a replaced file's an hour later, so a download under way finishes.
        Assert.Equal((0, 1), await OnAsync(q => q.SweepAsync()));
        Assert.Equal((1, 1), (await ChunksAsync(ready.Id), await ChunksAsync(replaced.Id)));
        _clock.Advance(BulkExportQueue.RemovedGrace);
        Assert.Equal((0, 1), await OnAsync(q => q.SweepAsync()));
        Assert.Equal((1, 0), (await ChunksAsync(ready.Id), await ChunksAsync(replaced.Id)));

        _clock.Advance(BulkExportQueue.KeptFor - BulkExportQueue.RemovedGrace - TimeSpan.FromSeconds(1));
        Assert.Equal(BulkExportState.Ready, (await OnAsync(q => q.FindAsync(ready.Id)))!.State);
        _clock.Advance(TimeSpan.FromSeconds(1));
        var expired = (await OnAsync(q => q.FindAsync(ready.Id)))!;
        Assert.Equal((BulkExportState.Removed, BulkExportRemoval.Expired, ready.ExpiresAt), (expired.State, expired.RemovedBecause, expired.RemovedAt));

        var swept = await Task.WhenAll(Task.Run(() => OnAsync(q => q.SweepAsync())), Task.Run(() => OnAsync(q => q.SweepAsync())));

        Assert.Equal(1, swept.Sum(s => s.Expired));
        Assert.Equal(1, await ChunksAsync(ready.Id));
        _clock.Advance(BulkExportQueue.RemovedGrace);
        await OnAsync(q => q.SweepAsync());
        Assert.Equal(0, await ChunksAsync(ready.Id));

        _clock.Advance(BulkExportQueue.FinishedKeptFor);
        await OnAsync(q => q.SweepAsync());
        Assert.Null(await OnAsync(q => q.FindAsync(ready.Id)));
    }
}
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -E " error " | sed -E "s/ \[[^]]*\]$//; s#^.*/(src|tests)/#\1/#" | sort -u | head -3
~~~~

Expected (the first compile errors):

~~~~text
tests/Vitals.Api.Tests/BulkExportQueueTests.cs(47,43): error CS0246: The type or namespace name 'BulkExportQueue' could not be found (are you missing a using directive or an assembly reference?)
~~~~

- [ ] **Step 3: The queue**

Create `src/Vitals.Api/Exports/BulkExportQueue.cs`:

~~~~csharp
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Vitals.Core.Export;
using Vitals.Data;
using Vitals.Data.Attachments;
using Vitals.Data.Entities;

namespace Vitals.Api.Exports;

/// <summary>What a finished bulk export holds, for <see cref="BulkExportQueue.FinishAsync"/>.</summary>
public sealed record BulkExportFinished(string FileName, long SizeBytes, int SystemFiles, IReadOnlyList<string> NotExported, long JsonBytes, long ReadmeBytes);

/// <summary>
/// The line of bulk exports, kept in the database so every server shares it (sub-project 3 spec 3c, 8, 9; the
/// multi-server spec, 3.3):
/// <list type="bullet">
/// <item><b>Asking</b> (<see cref="StartAsync"/>): a person has one waiting or running at a time, at most
/// <see cref="MaxWaiting"/> wait in all, and each takes its place in line from the order they were asked for. The job,
/// its audit event and the replacing of the person's file still waiting to be downloaded are one transaction.</item>
/// <item><b>Taking</b> (<see cref="TakeAsync"/>): a worker on any server takes the oldest job waiting (or running on a
/// server whose lease ran out), only while no other job holds an unexpired lease, so one runs at a time across every
/// server. It holds the job's lease, renewing it (<see cref="RenewAsync"/>, <see cref="ProgressAsync"/>) until it
/// finishes or fails; each take raises the job's <c>Attempt</c>, and only that attempt can change the job or store its
/// file. A server that stops cleanly puts its job back in line (<see cref="ReleaseAsync"/>); a job taken over
/// <see cref="MaxTakeovers"/> times after its server stopped without doing so (a job that stops the server running it)
/// fails.</item>
/// <item><b>The file</b>: <see cref="StoreFileAsync"/> keeps the finished .zip in <c>BulkExportChunks</c>, 4 MB a chunk,
/// and <see cref="FinishAsync"/> makes it ready only when every chunk is there. Any server streams it
/// (<see cref="OpenFileAsync"/>), once (<see cref="DownloadedAsync"/>).</item>
/// <item><b>Clean-up</b> (<see cref="SweepAsync"/>, on any server, safe when two run together): a file not downloaded
/// is removed a day after it was finished (and shown as removed from that moment on), the chunks nothing owns are
/// deleted (those of a removed file an hour after it was removed, so a download under way can finish), and finished
/// jobs are forgotten after a week.</item>
/// </list>
/// Starting and taking are serialised across servers by the line's counter row (<see cref="LineCounter"/>), which each
/// of them raises first in its transaction: the second waits for the first to commit, then sees what it did.
/// </summary>
public sealed class BulkExportQueue(VitalsDbContext db, TimeProvider clock, ILogger<BulkExportQueue> logger)
{
    /// <summary>The counter row every start and take raises first: their lock, and the start's place in line.</summary>
    public const string LineCounter = "BulkExport:Line";

    /// <summary>How many bulk exports may wait in line at once; more are refused until the line moves.</summary>
    public const int MaxWaiting = 20;

    /// <summary>How many times a job may be taken over after its server stopped without giving it back, before it fails.</summary>
    public const int MaxTakeovers = 3;

    /// <summary>The size of every chunk of a stored file but its last.</summary>
    public const int ChunkBytes = 4 * 1024 * 1024;

    /// <summary>How long a finished file waits to be downloaded.</summary>
    public static readonly TimeSpan KeptFor = TimeSpan.FromDays(1);

    /// <summary>How long a lease lasts unless it is renewed.</summary>
    public static readonly TimeSpan LeaseLength = TimeSpan.FromMinutes(2);

    /// <summary>How often a worker renews its lease while it runs a job.</summary>
    public static readonly TimeSpan RenewEvery = TimeSpan.FromSeconds(30);

    /// <summary>How long the chunks of a removed file (downloaded, replaced or expired) outlive it, so a download under way can finish.</summary>
    public static readonly TimeSpan RemovedGrace = TimeSpan.FromHours(1);

    /// <summary>How long a stopped job, or one whose file is gone, is remembered.</summary>
    public static readonly TimeSpan FinishedKeptFor = TimeSpan.FromDays(7);

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public DateTime Now => clock.GetUtcNow().UtcDateTime;

    /// <summary>
    /// Makes a person's bulk export, waiting at the end of the line, unless they already have one waiting or running
    /// (it comes back as <c>Active</c>) or the line is full. <paramref name="record"/> writes its audit event in the same
    /// transaction, so a request that can't be recorded doesn't happen; the person's file still waiting to be
    /// downloaded is replaced in it too.
    /// </summary>
    public async Task<BulkExportStart> StartAsync(
        ExportFormat format,
        bool includeArchived,
        IReadOnlyList<ChosenSystem>? chosen,
        Guid userId,
        string userName,
        Func<BulkExportJob, CancellationToken, Task> record,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(record);
        await EnsureLineAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var sequence = await LockLineAsync(cancellationToken);
        if (await db.BulkExportJobs.AsNoTracking().FirstOrDefaultAsync(j => j.OwnerId == userId && (j.State == BulkExportState.Waiting || j.State == BulkExportState.Running), cancellationToken) is { } active)
        {
            return new BulkExportStart(null, Snapshot(active), false);
        }

        if (await db.BulkExportJobs.CountAsync(j => j.State == BulkExportState.Waiting, cancellationToken) >= MaxWaiting)
        {
            return new BulkExportStart(null, null, true);
        }

        var now = Now;
        foreach (var old in await db.BulkExportJobs.Where(j => j.OwnerId == userId && j.State == BulkExportState.Ready && j.ExpiresAt > now).ToListAsync(cancellationToken))
        {
            (old.State, old.RemovedAt, old.RemovedBecause) = (BulkExportState.Removed, now, BulkExportRemoval.Replaced);
        }

        // Its id is wholly random: a job is its owner's, and nobody can guess another's.
        var job = new BulkExportJobEntity
        {
            Id = Guid.NewGuid(),
            Sequence = sequence,
            OwnerId = userId,
            OwnerName = userName,
            ActiveOwnerId = userId,
            Format = format,
            IncludeArchived = chosen is null && includeArchived,
            Chosen = chosen is null ? null : JsonSerializer.Serialize(chosen, Json),
            State = BulkExportState.Waiting,
            StartedAt = now,
        };
        db.BulkExportJobs.Add(job);
        await db.SaveChangesAsync(cancellationToken);
        var started = Snapshot(job);
        await record(started, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        db.ChangeTracker.Clear();
        return new BulkExportStart(started, null, false);
    }

    /// <summary>A person's job by its id; null when there is none or it isn't theirs.</summary>
    public async Task<BulkExportJob?> GetAsync(Guid id, Guid userId, CancellationToken cancellationToken = default) =>
        await db.BulkExportJobs.AsNoTracking().FirstOrDefaultAsync(j => j.Id == id && j.OwnerId == userId, cancellationToken) is { } job ? Snapshot(job) : null;

    /// <summary>A job by its id, whoever's it is: for the worker and the tests.</summary>
    public async Task<BulkExportJob?> FindAsync(Guid id, CancellationToken cancellationToken = default) =>
        await db.BulkExportJobs.AsNoTracking().FirstOrDefaultAsync(j => j.Id == id, cancellationToken) is { } job ? Snapshot(job) : null;

    /// <summary>A person's newest job: what their Systems list shows.</summary>
    public async Task<BulkExportJob?> LatestAsync(Guid userId, CancellationToken cancellationToken = default) =>
        await db.BulkExportJobs.AsNoTracking().Where(j => j.OwnerId == userId).OrderByDescending(j => j.Sequence).FirstOrDefaultAsync(cancellationToken) is { } job ? Snapshot(job) : null;

    /// <summary>A waiting job's place in line: 1 when it is next, plus one for the running job and each asked for before it. Null when it isn't waiting.</summary>
    public async Task<int?> PlaceInLineAsync(BulkExportJob job, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(job);
        if (job.State != BulkExportState.Waiting)
        {
            return null;
        }

        return 1 + await db.BulkExportJobs.CountAsync(j => j.Id != job.Id && (j.State == BulkExportState.Running || (j.State == BulkExportState.Waiting && j.Sequence < job.Ticket)), cancellationToken);
    }

    /// <summary>
    /// Takes the next job for <paramref name="owner"/>'s worker, with a lease: the oldest waiting, or running on a server
    /// whose lease ran out (it starts again from the beginning), unless a job holds an unexpired lease. Null when there
    /// is nothing to take. A job already taken over <see cref="MaxTakeovers"/> times fails instead, and the next is taken.
    /// </summary>
    public async Task<BulkExportJob?> TakeAsync(string owner, CancellationToken cancellationToken = default)
    {
        // Most polls find nothing to do: they don't take the line's lock (a write) to find that out.
        var now = Now;
        if (!await db.BulkExportJobs.AnyAsync(j => j.State == BulkExportState.Waiting || (j.State == BulkExportState.Running && j.LeaseUntil <= now), cancellationToken))
        {
            return null;
        }

        await EnsureLineAsync(cancellationToken);
        BulkExportJobEntity taken;
        await using (var transaction = await db.Database.BeginTransactionAsync(cancellationToken))
        {
            await LockLineAsync(cancellationToken);
            now = Now;
            if (await db.BulkExportJobs.AnyAsync(j => j.State == BulkExportState.Running && j.LeaseUntil > now, cancellationToken))
            {
                return null;
            }

            while (true)
            {
                var next = await db.BulkExportJobs.AsNoTracking()
                    .Where(j => j.State == BulkExportState.Waiting || (j.State == BulkExportState.Running && j.LeaseUntil <= now))
                    .OrderBy(j => j.Sequence)
                    .FirstOrDefaultAsync(cancellationToken);
                if (next is null)
                {
                    await transaction.CommitAsync(cancellationToken);
                    return null;
                }

                var takeover = next.State == BulkExportState.Running;
                if (takeover && next.LeaseUntil > now + LeaseLength)
                {
                    // Written by a server whose clock is ahead: keep the servers' clocks in sync.
                    logger.LogWarning("The lease on bulk export {JobId} ends at {LeaseUntil}, further ahead than a lease lasts: check that the servers' clocks agree.", next.Id, next.LeaseUntil);
                }

                if (takeover && next.Takeovers >= MaxTakeovers)
                {
                    await Matching(next).ExecuteUpdateAsync(
                        s => s.SetProperty(j => j.State, BulkExportState.Failed)
                            .SetProperty(j => j.Failure, BulkExportFailure.System)
                            .SetProperty(j => j.FinishedAt, now)
                            .SetProperty(j => j.ActiveOwnerId, (Guid?)null)
                            .SetProperty(j => j.LeaseOwner, (string?)null)
                            .SetProperty(j => j.LeaseUntil, (DateTime?)null),
                        cancellationToken);
                    logger.LogError("The bulk export {JobId} stopped: its server stopped {Takeovers} times while it ran, last at {System}.", next.Id, next.Takeovers + 1, next.Current ?? "its start");
                    continue;
                }

                var leaseUntil = now + LeaseLength;
                if (await Matching(next).ExecuteUpdateAsync(
                    s => s.SetProperty(j => j.State, BulkExportState.Running)
                        .SetProperty(j => j.Attempt, next.Attempt + 1)
                        .SetProperty(j => j.Takeovers, next.Takeovers + (takeover ? 1 : 0))
                        .SetProperty(j => j.LeaseOwner, owner)
                        .SetProperty(j => j.LeaseUntil, leaseUntil)
                        .SetProperty(j => j.Total, 0)
                        .SetProperty(j => j.Done, 0)
                        .SetProperty(j => j.Current, (string?)null),
                    cancellationToken) != 1)
                {
                    return null;
                }

                await transaction.CommitAsync(cancellationToken);
                (next.State, next.Attempt, next.Takeovers, next.LeaseOwner, next.LeaseUntil, next.Total, next.Done, next.Current) = (BulkExportState.Running, next.Attempt + 1, next.Takeovers + (takeover ? 1 : 0), owner, leaseUntil, 0, 0, null);
                taken = next;
                break;
            }
        }

        if (taken.Attempt > 1)
        {
            logger.LogWarning("The bulk export {JobId} is started again (attempt {Attempt}): the server running it stopped.", taken.Id, taken.Attempt);
            await DeleteChunksAsync(taken.Id, before: taken.Attempt);
        }

        return Snapshot(taken);
    }

    /// <summary>Extends the lease of a job this attempt still holds. False when it doesn't (another server took it over).</summary>
    public async Task<bool> RenewAsync(Guid id, int attempt, CancellationToken cancellationToken = default)
    {
        var leaseUntil = Now + LeaseLength;
        return await Held(id, attempt).ExecuteUpdateAsync(s => s.SetProperty(j => j.LeaseUntil, leaseUntil), cancellationToken) == 1;
    }

    /// <summary>Records how far the job has got (and renews its lease). False when this attempt no longer holds it.</summary>
    public async Task<bool> ProgressAsync(Guid id, int attempt, int total, int done, string? current, CancellationToken cancellationToken = default)
    {
        var leaseUntil = Now + LeaseLength;
        return await Held(id, attempt).ExecuteUpdateAsync(
            s => s.SetProperty(j => j.Total, total).SetProperty(j => j.Done, done).SetProperty(j => j.Current, current).SetProperty(j => j.LeaseUntil, leaseUntil),
            cancellationToken) == 1;
    }

    /// <summary>Stops the job, saying why (and at which system). False when this attempt no longer holds it.</summary>
    public async Task<bool> FailAsync(Guid id, int attempt, BulkExportFailure failure, string? current, CancellationToken cancellationToken = default)
    {
        var now = Now;
        var stopped = await Held(id, attempt).ExecuteUpdateAsync(
            s => s.SetProperty(j => j.State, BulkExportState.Failed)
                .SetProperty(j => j.Failure, failure)
                .SetProperty(j => j.Current, current)
                .SetProperty(j => j.FinishedAt, now)
                .SetProperty(j => j.ActiveOwnerId, (Guid?)null)
                .SetProperty(j => j.LeaseOwner, (string?)null)
                .SetProperty(j => j.LeaseUntil, (DateTime?)null),
            cancellationToken) == 1;

        // Only this attempt's own: a job another attempt finished keeps its file.
        if (stopped)
        {
            await DeleteChunksAsync(id, before: attempt + 1);
        }

        return stopped;
    }

    /// <summary>
    /// Puts the job back in line, first, so another server takes it at once (VITALS is stopping): it isn't a takeover,
    /// and its chunks so far are deleted.
    /// </summary>
    public async Task ReleaseAsync(Guid id, int attempt)
    {
        if (await Held(id, attempt).ExecuteUpdateAsync(
            s => s.SetProperty(j => j.State, BulkExportState.Waiting).SetProperty(j => j.LeaseOwner, (string?)null).SetProperty(j => j.LeaseUntil, (DateTime?)null),
            CancellationToken.None) == 1)
        {
            await DeleteChunksAsync(id, before: attempt + 1);
        }
    }

    /// <summary>Keeps the finished .zip in the database, 4 MB a chunk, for this attempt. Returns its size.</summary>
    public async Task<long> StoreFileAsync(Guid id, int attempt, Stream zip, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(zip);
        var buffer = new byte[ChunkBytes];
        long total = 0;
        int read;
        for (var index = 0; (read = await zip.ReadAtLeastAsync(buffer, ChunkBytes, throwOnEndOfStream: false, cancellationToken)) > 0; index++)
        {
            var data = read == ChunkBytes ? buffer : buffer[..read];
            await db.Database.ExecuteSqlAsync($"INSERT INTO BulkExportChunks (JobId, Attempt, ChunkIndex, Data) VALUES ({id}, {attempt}, {index}, {data})", cancellationToken);
            total += read;
        }

        return total;
    }

    /// <summary>
    /// Makes the job ready to download, once every chunk of its file is there for this attempt. False when this attempt
    /// no longer holds the job; an <see cref="IOException"/> when its file isn't whole.
    /// </summary>
    public async Task<bool> FinishAsync(Guid id, int attempt, BulkExportFinished finished, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(finished);
        var chunks = await db.BulkExportChunks.AsNoTracking().Where(c => c.JobId == id && c.Attempt == attempt).OrderBy(c => c.ChunkIndex).Select(c => new { c.ChunkIndex, Length = (long)c.Data.Length }).ToListAsync(cancellationToken);
        var expected = (int)((finished.SizeBytes + ChunkBytes - 1) / ChunkBytes);
        if (chunks.Count != expected || chunks.Sum(c => c.Length) != finished.SizeBytes || chunks.Where((c, i) => c.ChunkIndex != i).Any())
        {
            throw new IOException($"The bulk export {id}'s file isn't whole in the database: {chunks.Count} of {expected} chunks.");
        }

        var now = Now;
        var expires = now + KeptFor;
        var notExported = finished.NotExported.ToList();
        return await Held(id, attempt).ExecuteUpdateAsync(
            s => s.SetProperty(j => j.State, BulkExportState.Ready)
                .SetProperty(j => j.Done, j => j.Total)
                .SetProperty(j => j.Current, (string?)null)
                .SetProperty(j => j.FinishedAt, now)
                .SetProperty(j => j.ExpiresAt, expires)
                .SetProperty(j => j.FileName, finished.FileName)
                .SetProperty(j => j.SizeBytes, finished.SizeBytes)
                .SetProperty(j => j.SystemFiles, finished.SystemFiles)
                .SetProperty(j => j.NotExported, notExported)
                .SetProperty(j => j.JsonBytes, finished.JsonBytes)
                .SetProperty(j => j.ReadmeBytes, finished.ReadmeBytes)
                .SetProperty(j => j.ActiveOwnerId, (Guid?)null)
                .SetProperty(j => j.LeaseOwner, (string?)null)
                .SetProperty(j => j.LeaseUntil, (DateTime?)null),
            cancellationToken) == 1;
    }

    /// <summary>A ready job's file, a chunk at a time, through this queue's context; null when it is gone.</summary>
    public async Task<Stream?> OpenFileAsync(BulkExportJob job, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(job);
        var (id, attempt) = (job.Id, job.Attempt);
        var chunks = await db.BulkExportChunks.AsNoTracking().Where(c => c.JobId == id && c.Attempt == attempt).Select(c => (long)c.Data.Length).ToListAsync(cancellationToken);
        if (chunks.Count == 0 || chunks.Sum() != job.SizeBytes)
        {
            return null;
        }

        IQueryable<byte[]> Chunk(int index) => db.BulkExportChunks.AsNoTracking().Where(c => c.JobId == id && c.Attempt == attempt && c.ChunkIndex == index).Select(c => c.Data);
        return new ChunkedReadStream(chunks.Sum(), ChunkBytes, index => Chunk(index).SingleOrDefault(), (index, cancel) => Chunk(index).SingleOrDefaultAsync(cancel));
    }

    /// <summary>The file has been downloaded in full: the job says so, and the sweep deletes its chunks an hour later.</summary>
    public Task DownloadedAsync(Guid id, int attempt, CancellationToken cancellationToken = default)
    {
        var now = Now;
        return db.BulkExportJobs.Where(j => j.Id == id && j.Attempt == attempt && j.State == BulkExportState.Ready).ExecuteUpdateAsync(
            s => s.SetProperty(j => j.State, BulkExportState.Removed).SetProperty(j => j.RemovedAt, now).SetProperty(j => j.RemovedBecause, BulkExportRemoval.Downloaded),
            cancellationToken);
    }

    /// <summary>
    /// The clean-up: files a day old are removed, chunks nothing owns are deleted, and finished jobs a week old are
    /// forgotten. Every step is one statement, so two servers sweeping together do no harm. Returns how many jobs'
    /// files were removed and how many chunks deleted.
    /// </summary>
    public async Task<(int Expired, int Chunks)> SweepAsync(CancellationToken cancellationToken = default)
    {
        var now = Now;
        var expired = await db.BulkExportJobs.Where(j => j.State == BulkExportState.Ready && j.ExpiresAt <= now).ExecuteUpdateAsync(
            s => s.SetProperty(j => j.State, BulkExportState.Removed).SetProperty(j => j.RemovedAt, j => j.ExpiresAt).SetProperty(j => j.RemovedBecause, BulkExportRemoval.Expired),
            cancellationToken);
        var grace = now - RemovedGrace;
        var chunks = await db.BulkExportChunks
            .Where(c => !db.BulkExportJobs.Any(j => j.Id == c.JobId && j.Attempt == c.Attempt
                && (j.State == BulkExportState.Running || j.State == BulkExportState.Ready || (j.State == BulkExportState.Removed && j.RemovedAt > grace))))
            .ExecuteDeleteAsync(cancellationToken);
        var forgotten = now - FinishedKeptFor;
        await db.BulkExportJobs
            .Where(j => (j.State == BulkExportState.Failed && j.FinishedAt < forgotten) || (j.State == BulkExportState.Removed && j.RemovedAt < forgotten))
            .ExecuteDeleteAsync(cancellationToken);
        return (expired, chunks);
    }

    /// <summary>The job as the API shows it: a ready file whose day has passed is removed from that moment on.</summary>
    private BulkExportJob Snapshot(BulkExportJobEntity job)
    {
        var expired = job.State == BulkExportState.Ready && job.ExpiresAt <= Now;
        return new BulkExportJob
        {
            Id = job.Id,
            Format = job.Format,
            IncludeArchived = job.IncludeArchived,
            Chosen = job.Chosen is null ? null : JsonSerializer.Deserialize<List<ChosenSystem>>(job.Chosen, Json),
            StartedAt = job.StartedAt,
            StartedById = job.OwnerId,
            StartedBy = job.OwnerName,
            State = expired ? BulkExportState.Removed : job.State,
            Ticket = job.Sequence,
            Attempt = job.Attempt,
            Total = job.Total,
            Done = job.Done,
            Current = job.Current,
            Failure = job.Failure,
            FinishedAt = job.FinishedAt,
            ExpiresAt = job.ExpiresAt,
            FileName = job.FileName,
            SizeBytes = job.SizeBytes,
            SystemFiles = job.SystemFiles,
            JsonBytes = job.JsonBytes,
            ReadmeBytes = job.ReadmeBytes,
            NotExported = job.NotExported,
            RemovedAt = expired ? job.ExpiresAt : job.RemovedAt,
            RemovedBecause = expired ? BulkExportRemoval.Expired : job.RemovedBecause,
        };
    }

    /// <summary>The job exactly as it was read: the conditional update that takes it, or fails it.</summary>
    private IQueryable<BulkExportJobEntity> Matching(BulkExportJobEntity seen) =>
        db.BulkExportJobs.Where(j => j.Id == seen.Id && j.Attempt == seen.Attempt && j.State == seen.State && j.LeaseUntil == seen.LeaseUntil);

    /// <summary>The job while this attempt holds it.</summary>
    private IQueryable<BulkExportJobEntity> Held(Guid id, int attempt) =>
        db.BulkExportJobs.Where(j => j.Id == id && j.Attempt == attempt && j.State == BulkExportState.Running);

    /// <summary>The line's counter row exists before anything locks it (a rival adding it at the same moment is fine).</summary>
    private async Task EnsureLineAsync(CancellationToken cancellationToken)
    {
        if (await db.Counters.AnyAsync(c => c.Name == LineCounter, cancellationToken))
        {
            return;
        }

        db.Counters.Add(new CounterEntity { Name = LineCounter, Value = 0 });
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Another server added it first.
        }

        db.ChangeTracker.Clear();
    }

    /// <summary>Raises the line's counter, first in a transaction: the lock every start and take waits on. Returns its new value.</summary>
    private async Task<long> LockLineAsync(CancellationToken cancellationToken)
    {
        if (await db.Counters.Where(c => c.Name == LineCounter).ExecuteUpdateAsync(s => s.SetProperty(c => c.Value, c => c.Value + 1), cancellationToken) != 1)
        {
            throw new InvalidOperationException($"The counter {LineCounter} is missing.");
        }

        return await db.Counters.AsNoTracking().Where(c => c.Name == LineCounter).Select(c => c.Value).SingleAsync(cancellationToken);
    }

    /// <summary>Deletes a job's chunks from attempts before <paramref name="before"/>. A failure is logged: the sweep deletes them later.</summary>
    private async Task DeleteChunksAsync(Guid id, int before)
    {
        try
        {
            await db.BulkExportChunks.Where(c => c.JobId == id && c.Attempt < before).ExecuteDeleteAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "The stored file of bulk export {JobId} could not be deleted yet; the sweep deletes it.", id);
        }
    }
}
~~~~

In `src/Vitals.Api/Exports/BulkExports.cs`, replace:

~~~~csharp
    public long Ticket { get; init; }
~~~~

with:

~~~~csharp
    public long Ticket { get; init; }

    /// <summary>How many times a worker has taken it; only that attempt may change it or store its file.</summary>
    public int Attempt { get; init; }
~~~~

- [ ] **Step 4: Run the tests and see them pass**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\(" | sort -u
dotnet test Vitals.slnx --no-build 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+" | sort
~~~~

Expected:

~~~~text
    0 Error(s)
    0 Warning(s)
Passed!  - Failed:     0, Passed:    99, Skipped:     0, Total:    99
Passed!  - Failed:     0, Passed:   191, Skipped:     0, Total:   191
Passed!  - Failed:     0, Passed:   565, Skipped:     0, Total:   565
Passed!  - Failed:     0, Passed:   740, Skipped:     0, Total:   740
Passed!  - Failed:     0, Passed:   830, Skipped:     0, Total:   830
~~~~

- [ ] **Step 5: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add src/Vitals.Api/Exports/BulkExportQueue.cs
git add tests/Vitals.Api.Tests/BulkExportQueueTests.cs
git add src/Vitals.Api/Exports/BulkExports.cs
git commit -q -F - <<'EOF'
feat(api): the bulk export line in the database: one a person and twenty waiting across servers, one running at a time under a renewed lease that another server takes over, the finished file in 4 MB chunks, and a clean-up safe on any server

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 9: Bulk exports run from the line, on any server

Decisions 74 and 75. The endpoints, the worker and the sweeper move to the queue, and the in-memory line goes (its
records move into `BulkExportQueue.cs`; this server's folder is `BulkExportFiles`). The worker takes the next job when
woken or every 5 seconds, renews its lease, stores the finished `.zip` and finishes the job; it gives the job back when
VITALS stops and drops it when another server took it over. The endpoint tests keep their checks; where they looked at
the folder they also look at the chunks; the in-memory line's tests go (Task 8's replace them), and the folder's sweep
keeps tests of its own.

**Files:**
- Create: `src/Vitals.Api/Exports/BulkExportFiles.cs`
- Modify: `src/Vitals.Api/Endpoints/BulkExportEndpoints.cs`, `src/Vitals.Api/Exports/BulkExportQueue.cs`, `src/Vitals.Api/Exports/BulkExportSweeper.cs`, `src/Vitals.Api/Exports/BulkExportWorker.cs`, `src/Vitals.Api/Hosting/StorageSetup.cs`, `src/Vitals.Api/Program.cs`
- Delete: `src/Vitals.Api/Exports/BulkExports.cs`, `tests/Vitals.Api.Tests/BulkExportsTests.cs`
- Test: `tests/Vitals.Api.Tests/BulkExportFilesTests.cs`, `tests/Vitals.Api.Tests/BulkExportEndpointsTests.cs`

- [ ] **Step 1: The tests on the queue**

In `tests/Vitals.Api.Tests/BulkExportEndpointsTests.cs`, replace:

~~~~csharp
        Assert.Equal("downloaded", (await JobAsync(reader, id))["removedBecause"]!.GetValue<string>());
        Assert.False(File.Exists(samples.Seeded.Services.GetRequiredService<BulkExports>().PathOf(id)));
        var again = await reader.Client.GetAsync($"/api/v1/exports/bulk/{id}/file");
~~~~

with:

~~~~csharp
        Assert.Equal("downloaded", (await JobAsync(reader, id))["removedBecause"]!.GetValue<string>());
        Assert.False(File.Exists(samples.Seeded.Services.GetRequiredService<BulkExportFiles>().PathOf(id)));
        var again = await reader.Client.GetAsync($"/api/v1/exports/bulk/{id}/file");
~~~~

In `tests/Vitals.Api.Tests/BulkExportEndpointsTests.cs`, replace:

~~~~csharp
        Assert.Equal(("failed", "system", SampleData.HarborHr), (State(failed), failed["failedBecause"]!.GetValue<string>(), failed["current"]!.GetValue<string>()));
        var jobs = failing.Services.GetRequiredService<BulkExports>();
        Assert.False(File.Exists(jobs.PathOf(id)) || File.Exists(jobs.PathOf(id) + ".part"));
        Assert.Equal(BulkExportEndpoints.FailedTitle, await (await admin.Client.GetAsync($"/api/v1/exports/bulk/{id}/file")).ProblemTitleAsync(HttpStatusCode.NotFound));
~~~~

with:

~~~~csharp
        Assert.Equal(("failed", "system", SampleData.HarborHr), (State(failed), failed["failedBecause"]!.GetValue<string>(), failed["current"]!.GetValue<string>()));
        var files = failing.Services.GetRequiredService<BulkExportFiles>();
        Assert.False(File.Exists(files.PathOf(id)) || File.Exists(files.ScratchPathOf(id)));
        Assert.Equal(0, await ChunksAsync(failing, id));
        Assert.Equal(BulkExportEndpoints.FailedTitle, await (await admin.Client.GetAsync($"/api/v1/exports/bulk/{id}/file")).ProblemTitleAsync(HttpStatusCode.NotFound));
~~~~

In `tests/Vitals.Api.Tests/BulkExportEndpointsTests.cs`, replace:

~~~~csharp
        Assert.Equal(("failed", "size", SampleData.HarborHr), (State(failed), failed["failedBecause"]!.GetValue<string>(), failed["current"]!.GetValue<string>()));
        var jobs = small.Services.GetRequiredService<BulkExports>();
        Assert.False(File.Exists(jobs.PathOf(id)) || File.Exists(jobs.PathOf(id) + ".part") || File.Exists(jobs.ScratchPathOf(id)));
    }
~~~~

with:

~~~~csharp
        Assert.Equal(("failed", "size", SampleData.HarborHr), (State(failed), failed["failedBecause"]!.GetValue<string>(), failed["current"]!.GetValue<string>()));
        var files = small.Services.GetRequiredService<BulkExportFiles>();
        Assert.False(File.Exists(files.PathOf(id)) || File.Exists(files.ScratchPathOf(id)));
        Assert.Equal(0, await ChunksAsync(small, id));
    }
~~~~

In `tests/Vitals.Api.Tests/BulkExportEndpointsTests.cs`, replace:

~~~~csharp
        Assert.Equal("ready", State(await FinishedAsync(ana, first)));
        var jobs = slow.Services.GetRequiredService<BulkExports>();
        await WaitAsync(() => Task.FromResult(jobs.Find(waiting)!.State == BulkExportState.Failed));
        Assert.Equal((BulkExportState.Failed, BulkExportFailure.Start, 0), (jobs.Find(waiting)!.State, jobs.Find(waiting)!.Failure, jobs.Find(waiting)!.SystemFiles));
    }
~~~~

with:

~~~~csharp
        Assert.Equal("ready", State(await FinishedAsync(ana, first)));
        await WaitAsync(async () => (await FindAsync(slow, waiting)).State == BulkExportState.Failed);
        var failed = await FindAsync(slow, waiting);
        Assert.Equal((BulkExportState.Failed, BulkExportFailure.Start, 0), (failed.State, failed.Failure, failed.SystemFiles));
    }
~~~~

In `tests/Vitals.Api.Tests/BulkExportEndpointsTests.cs`, replace:

~~~~csharp
        await WaitAsync(async () => State(await JobAsync(reader, id)) == "removed");
        Assert.False(File.Exists(samples.Seeded.Services.GetRequiredService<BulkExports>().PathOf(id)));
    }
~~~~

with:

~~~~csharp
        await WaitAsync(async () => State(await JobAsync(reader, id)) == "removed");
        Assert.False(File.Exists(samples.Seeded.Services.GetRequiredService<BulkExportFiles>().PathOf(id)));
    }

    private static async Task<BulkExportJob> FindAsync(WebApplicationFactory<Program> host, Guid id)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return (await scope.ServiceProvider.GetRequiredService<BulkExportQueue>().FindAsync(id))!;
    }

    private static async Task<int> ChunksAsync(WebApplicationFactory<Program> host, Guid id)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<VitalsDbContext>().BulkExportChunks.CountAsync(c => c.JobId == id);
    }
~~~~

Create `tests/Vitals.Api.Tests/BulkExportFilesTests.cs`:

~~~~csharp
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Vitals.Api.Exports;
using Vitals.Data.Attachments;

namespace Vitals.Api.Tests;

/// <summary>
/// The folder where a server makes bulk exports before they go into the database (sub-project 3 spec 3c): only files
/// with the names a bulk export gives are ever deleted, a day old, and never the running job's.
/// </summary>
public sealed class BulkExportFilesTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"vitals-test-bulk-{Guid.CreateVersion7():N}");
    private readonly FakeTimeProvider _clock = new(DateTimeOffset.UtcNow);
    private readonly BulkExportFiles _files;

    public BulkExportFilesTests()
    {
        Directory.CreateDirectory(_folder);
        _files = new BulkExportFiles(Options.Create(new StorageOptions { BulkExportsPath = _folder }), _clock, NullLogger<BulkExportFiles>.Instance);
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private string Write(string name, TimeSpan age)
    {
        var path = Path.Combine(_folder, name);
        File.WriteAllBytes(path, [1]);
        File.SetLastWriteTimeUtc(path, _clock.GetUtcNow().UtcDateTime - age);
        return path;
    }

    [Fact]
    public void A_bulk_export_file_a_day_old_is_removed_but_never_the_running_jobs_or_another_file()
    {
        var running = Guid.CreateVersion7();
        var old = Write($"{Guid.CreateVersion7():N}.zip", TimeSpan.FromDays(1));
        var oldPart = Write($"{Guid.CreateVersion7():N}.envelopes.part", TimeSpan.FromDays(2));
        var young = Write($"{Guid.CreateVersion7():N}.zip.part", TimeSpan.FromHours(23));
        var mine = Write($"{running:N}.zip.part", TimeSpan.FromDays(3));
        var foreign = new[] { "vitals.dev.db", "notes.zip", $"{Guid.CreateVersion7():N}.zip.bak", $"{Guid.CreateVersion7():N}.ZIP" }.Select(name => Write(name, TimeSpan.FromDays(30))).ToList();

        Assert.Equal(2, _files.Sweep(running));

        Assert.Equal(new[] { young, mine }.Concat(foreign).Order(StringComparer.Ordinal), Directory.EnumerateFiles(_folder).Order(StringComparer.Ordinal));
        Assert.False(File.Exists(old) || File.Exists(oldPart));
    }

    [Fact]
    public void A_jobs_files_are_named_for_it_and_deleted_together()
    {
        var id = Guid.CreateVersion7();
        File.WriteAllBytes(_files.PathOf(id), [1]);
        File.WriteAllBytes(_files.ScratchPathOf(id), [1]);

        Assert.True(BulkExportFiles.IsBulkFile(Path.GetFileName(_files.PathOf(id))) && BulkExportFiles.IsBulkFile(Path.GetFileName(_files.ScratchPathOf(id))));
        Assert.True(_files.Delete(id));
        Assert.False(_files.Delete(id));
        Assert.Empty(Directory.EnumerateFiles(_folder));
    }
}
~~~~

Delete `tests/Vitals.Api.Tests/BulkExportsTests.cs` (`git rm -q tests/Vitals.Api.Tests/BulkExportsTests.cs`).

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -E " error " | sed -E "s/ \[[^]]*\]$//; s#^.*/(src|tests)/#\1/#" | sort -u | head -3
~~~~

Expected (the first compile errors):

~~~~text
tests/Vitals.Api.Tests/BulkExportFilesTests.cs(17,22): error CS0246: The type or namespace name 'BulkExportFiles' could not be found (are you missing a using directive or an assembly reference?)
~~~~

- [ ] **Step 3: The worker, the sweeper, the endpoints and the registrations**

In `src/Vitals.Api/Endpoints/BulkExportEndpoints.cs`, replace:

~~~~csharp
/// <c>GET exports/bulk/{id}/file</c> sends its finished .zip once, then removes it: a job is only ever its owner's.
/// Asking and downloading are audited (<c>BulkExport</c>: Create, then Export), and so is each system exported.
/// </summary>
~~~~

with:

~~~~csharp
/// <c>GET exports/bulk/{id}/file</c> sends its finished .zip once, then removes it: a job is only ever its owner's.
/// Asking and downloading are audited (<c>BulkExport</c>: Create, then Export), and so is each system exported. The
/// line is in the database (<see cref="BulkExportQueue"/>), so any server answers for any job, and any server's worker
/// may run it (the multi-server spec, 3.3).
/// </summary>
~~~~

In `src/Vitals.Api/Endpoints/BulkExportEndpoints.cs`, replace:

~~~~csharp
        bulk.MapPost("", async (StartBulkExportRequest request, BulkExports jobs, ExportBuilder builder, ICurrentUser user, ClaimsPrincipal principal, HttpContext context, CancellationToken cancellationToken) =>
            {
~~~~

with:

~~~~csharp
        bulk.MapPost("", async (StartBulkExportRequest request, BulkExportQueue jobs, BulkExportWorker worker, ExportBuilder builder, ICurrentUser user, ClaimsPrincipal principal, HttpContext context, CancellationToken cancellationToken) =>
            {
~~~~

In `src/Vitals.Api/Endpoints/BulkExportEndpoints.cs`, replace:

~~~~csharp
                var start = jobs.Start(format!.Value, request.IncludeArchived, chosen, user.UserId!.Value, user.DisplayName);
                if (start.LineFull)
~~~~

with:

~~~~csharp
                // Recorded in the same transaction as the job: a request that can't be audited doesn't happen.
                var start = await jobs.StartAsync(format!.Value, request.IncludeArchived, chosen, user.UserId!.Value, user.DisplayName, (started, cancel) =>
                {
                    var changes = new JsonObject { ["format"] = ExportFormats.Name(started.Format) };
                    if (started.Chosen is { } systems)
                    {
                        changes["systemIds"] = new JsonArray([.. systems.Select(s => JsonValue.Create(s.Id.ToString()))]);
                    }
                    else
                    {
                        changes["includeArchived"] = started.IncludeArchived;
                    }

                    return builder.AuditBulkAsync(started.Id, AuditAction.Create, changes, cancel);
                }, cancellationToken);
                if (start.LineFull)
~~~~

In `src/Vitals.Api/Endpoints/BulkExportEndpoints.cs`, replace:

~~~~csharp
                // Recorded before it is handed to the worker: a request that can't be audited doesn't happen.
                var changes = new JsonObject { ["format"] = ExportFormats.Name(started.Format) };
                if (started.Chosen is { } systems)
                {
                    changes["systemIds"] = new JsonArray([.. systems.Select(s => JsonValue.Create(s.Id.ToString()))]);
                }
                else
                {
                    changes["includeArchived"] = started.IncludeArchived;
                }

                try
                {
                    await builder.AuditBulkAsync(started.Id, AuditAction.Create, changes, cancellationToken);
                }
                catch
                {
                    jobs.Abandon(started.Id);
                    throw;
                }

                jobs.Run(started.Id);
                var queued = jobs.Find(started.Id) ?? started;
                return TypedResults.Accepted($"/api/v1/exports/bulk/{started.Id}", BulkExportResponse.From(queued, jobs.PlaceInLine(queued)));
            })
~~~~

with:

~~~~csharp
                worker.Wake();
                var queued = await jobs.FindAsync(started.Id, cancellationToken) ?? started;
                return TypedResults.Accepted($"/api/v1/exports/bulk/{started.Id}", BulkExportResponse.From(queued, await jobs.PlaceInLineAsync(queued, cancellationToken)));
            })
~~~~

In `src/Vitals.Api/Endpoints/BulkExportEndpoints.cs`, replace:

~~~~csharp
        bulk.MapGet("/latest", (BulkExports jobs, ICurrentUser user) =>
                TypedResults.Ok(new LatestBulkExportResponse(jobs.Latest(user.UserId!.Value) is { } job ? BulkExportResponse.From(job, jobs.PlaceInLine(job)) : null)))
            .Produces<LatestBulkExportResponse>()
            .WithName("GetLatestBulkExport")
            .WithSummary("Your newest bulk export since VITALS started (waiting, running, ready, failed or removed), or null: what the Systems list shows. Only your own.");

        bulk.MapGet("/{id:guid}", (Guid id, BulkExports jobs, ICurrentUser user) =>
                jobs.Get(id, user.UserId!.Value) is { } job
                    ? (IResult)TypedResults.Ok(BulkExportResponse.From(job, jobs.PlaceInLine(job)))
                    : TypedResults.Problem(statusCode: StatusCodes.Status404NotFound, title: MissingTitle))
~~~~

with:

~~~~csharp
        bulk.MapGet("/latest", async (BulkExportQueue jobs, ICurrentUser user, CancellationToken cancellationToken) =>
                TypedResults.Ok(new LatestBulkExportResponse(await jobs.LatestAsync(user.UserId!.Value, cancellationToken) is { } job ? BulkExportResponse.From(job, await jobs.PlaceInLineAsync(job, cancellationToken)) : null)))
            .Produces<LatestBulkExportResponse>()
            .WithName("GetLatestBulkExport")
            .WithSummary("Your newest bulk export of the last week (waiting, running, ready, failed or removed), or null: what the Systems list shows. Only your own.");

        bulk.MapGet("/{id:guid}", async (Guid id, BulkExportQueue jobs, ICurrentUser user, CancellationToken cancellationToken) =>
                await jobs.GetAsync(id, user.UserId!.Value, cancellationToken) is { } job
                    ? (IResult)TypedResults.Ok(BulkExportResponse.From(job, await jobs.PlaceInLineAsync(job, cancellationToken)))
                    : TypedResults.Problem(statusCode: StatusCodes.Status404NotFound, title: MissingTitle))
~~~~

In `src/Vitals.Api/Endpoints/BulkExportEndpoints.cs`, replace:

~~~~csharp
        bulk.MapGet("/{id:guid}/file", async Task<IResult> (Guid id, BulkExports jobs, ExportBuilder builder, ICurrentUser user, HttpContext context, CancellationToken cancellationToken) =>
            {
                var job = jobs.Get(id, user.UserId!.Value);
                if (job is not { State: BulkExportState.Ready })
~~~~

with:

~~~~csharp
        bulk.MapGet("/{id:guid}/file", async Task<IResult> (Guid id, BulkExportQueue jobs, IServiceScopeFactory scopes, ExportBuilder builder, ICurrentUser user, HttpContext context, CancellationToken cancellationToken) =>
            {
                var job = await jobs.GetAsync(id, user.UserId!.Value, cancellationToken);
                if (job is not { State: BulkExportState.Ready })
~~~~

In `src/Vitals.Api/Endpoints/BulkExportEndpoints.cs`, replace:

~~~~csharp
                // Opened before anything is recorded, and shared for deleting: a file removed meanwhile (a day passed, a
                // newer export replaced it) is a 404, and one being sent can still be removed once its day passes.
                FileStream stream;
                try
                {
                    stream = new FileStream(jobs.PathOf(id), FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete, 64 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan);
                }
                catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
                {
                    jobs.Downloaded(id);
                    return TypedResults.Problem(statusCode: StatusCodes.Status404NotFound, title: GoneTitle);
~~~~

with:

~~~~csharp
                // Opened before anything is recorded: a file whose chunks have gone is a 404. It is read from the
                // database a chunk at a time, whichever server made it; a file removed while it is sent keeps its chunks
                // for an hour, so the download finishes.
                if (await jobs.OpenFileAsync(job, cancellationToken) is not { } stream)
                {
                    return TypedResults.Problem(statusCode: StatusCodes.Status404NotFound, title: GoneTitle);
~~~~

In `src/Vitals.Api/Endpoints/BulkExportEndpoints.cs`, replace:

~~~~csharp
                // Sent once: the file is removed when the download has gone through (an interrupted one can be tried again).
                context.Response.OnCompleted(() =>
                {
                    if (!context.RequestAborted.IsCancellationRequested)
                    {
                        jobs.Downloaded(id);
                    }

                    return Task.CompletedTask;
                });
~~~~

with:

~~~~csharp
                // Sent once: the file is removed when the download has gone through (an interrupted one can be tried
                // again). By then the request's own services may be gone, so in a scope of its own.
                var attempt = job.Attempt;
                context.Response.OnCompleted(async () =>
                {
                    if (!context.RequestAborted.IsCancellationRequested)
                    {
                        await using var scope = scopes.CreateAsyncScope();
                        await scope.ServiceProvider.GetRequiredService<BulkExportQueue>().DownloadedAsync(id, attempt, CancellationToken.None);
                    }
                });
~~~~

Create `src/Vitals.Api/Exports/BulkExportFiles.cs`:

~~~~csharp
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using Vitals.Data.Attachments;

namespace Vitals.Api.Exports;

/// <summary>
/// The folder where this server makes bulk exports' .zip files before they go into the database
/// (<see cref="StorageOptions.BulkExportsPath"/>, the server's own): a job's <c>{id}.zip.part</c> and its
/// <c>{id}.envelopes.part</c> (and <c>{id}.zip</c>, left by earlier versions). Only files with those names are ever
/// deleted, whatever else the folder holds.
/// </summary>
public sealed partial class BulkExportFiles(IOptions<StorageOptions> storage, TimeProvider clock, ILogger<BulkExportFiles> logger)
{
    public string Folder => storage.Value.BulkExportsPath;

    /// <summary>The largest a bulk export's .zip may grow (Storage:MaxBulkExportBytes).</summary>
    public long MaxBytes => storage.Value.MaxBulkExportBytes;

    /// <summary>Where a job's .zip is written while it is made.</summary>
    public string PathOf(Guid id) => Path.Combine(Folder, $"{id:N}.zip.part");

    /// <summary>Where a running job keeps its systems' envelopes until vitals-export.json is written.</summary>
    public string ScratchPathOf(Guid id) => Path.Combine(Folder, $"{id:N}.envelopes.part");

    /// <summary>Whether a file name is one these files have: a job's .zip, its .zip.part or its envelopes.part.</summary>
    public static bool IsBulkFile(string fileName) => BulkFileName().IsMatch(fileName);

    /// <summary>Deletes a job's files here; false when there were none or they couldn't be deleted.</summary>
    public bool Delete(Guid id) => TryDelete(PathOf(id)) | TryDelete(ScratchPathOf(id)) | TryDelete(Path.Combine(Folder, $"{id:N}.zip"));

    /// <summary>
    /// Removes the bulk export files here that are a day old and aren't <paramref name="running"/>'s: left by a run of
    /// VITALS that stopped without cleaning up, or that a delete couldn't remove at the time. Returns how many went.
    /// </summary>
    public int Sweep(Guid? running)
    {
        var removed = 0;
        var cutoff = clock.GetUtcNow().UtcDateTime - TimeSpan.FromDays(1);
        try
        {
            if (Directory.Exists(Folder))
            {
                foreach (var file in Directory.EnumerateFiles(Folder))
                {
                    var name = Path.GetFileName(file);
                    if (IsBulkFile(name) && name[..32] != running?.ToString("N") && File.GetLastWriteTimeUtc(file) <= cutoff && TryDelete(file))
                    {
                        removed++;
                    }
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "The bulk exports folder {Folder} could not be read; the next sweep tries again.", Folder);
        }

        return removed;
    }

    private bool TryDelete(string path)
    {
        try
        {
            if (!File.Exists(path))
            {
                return false;
            }

            File.Delete(path);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Left for the sweep, which tries again once the file is a day old.
            logger.LogWarning(ex, "The bulk export file {Path} could not be deleted; the sweep will try again.", path);
            return false;
        }
    }

    [GeneratedRegex("^[0-9a-f]{32}\\.(zip|zip\\.part|envelopes\\.part)$")]
    private static partial Regex BulkFileName();
}
~~~~

In `src/Vitals.Api/Exports/BulkExportQueue.cs`, replace:

~~~~csharp
namespace Vitals.Api.Exports;
~~~~

with:

~~~~csharp
namespace Vitals.Api.Exports;

/// <summary>A system chosen for a bulk export, with the name it had when it was chosen.</summary>
public sealed record ChosenSystem(Guid Id, string Name);

/// <summary>
/// A bulk export (sub-project 3 spec 3c, 9): whose it is, when it was asked for, of which systems (the chosen ones, or
/// every system), and how far it has got, as read from the line (<see cref="BulkExportQueue"/>).
/// </summary>
public sealed record BulkExportJob
{
    public required Guid Id { get; init; }

    public required ExportFormat Format { get; init; }

    /// <summary>Every system, archived ones too (only when <see cref="Chosen"/> is null).</summary>
    public required bool IncludeArchived { get; init; }

    /// <summary>The systems the person chose, by name; null for every system (Administrators only).</summary>
    public required IReadOnlyList<ChosenSystem>? Chosen { get; init; }

    /// <summary>When it was asked for.</summary>
    public required DateTime StartedAt { get; init; }

    /// <summary>Whose it is: only they see it and download its file.</summary>
    public required Guid StartedById { get; init; }

    public required string StartedBy { get; init; }

    public BulkExportState State { get; init; } = BulkExportState.Waiting;

    /// <summary>Its place in the line of bulk exports: the order they were asked for.</summary>
    public long Ticket { get; init; }

    /// <summary>How many times a worker has taken it; only that attempt may change it or store its file.</summary>
    public int Attempt { get; init; }

    /// <summary>How many systems it exports (known once it runs).</summary>
    public int Total { get; init; }

    /// <summary>How many systems' files are in the .zip.</summary>
    public int Done { get; init; }

    /// <summary>The system being exported now, or the one whose file couldn't be made.</summary>
    public string? Current { get; init; }

    /// <summary>Why it stopped, when it failed.</summary>
    public BulkExportFailure? Failure { get; init; }

    public DateTime? FinishedAt { get; init; }

    /// <summary>When a ready file is removed if nobody has downloaded it: a day after it was finished.</summary>
    public DateTime? ExpiresAt { get; init; }

    /// <summary>"vitals-export-2026-10-03.zip".</summary>
    public string? FileName { get; init; }

    public long? SizeBytes { get; init; }

    /// <summary>How many system files the .zip holds, and the sizes of vitals-export.json and README.txt.</summary>
    public int SystemFiles { get; init; }

    public long JsonBytes { get; init; }

    public long ReadmeBytes { get; init; }

    /// <summary>Chosen systems deleted before they could be exported, by the names they had when chosen.</summary>
    public IReadOnlyList<string> NotExported { get; init; } = [];

    public DateTime? RemovedAt { get; init; }

    public BulkExportRemoval? RemovedBecause { get; init; }

    /// <summary>Waiting or running: the one bulk export a person may have at a time.</summary>
    public bool IsActive => State is BulkExportState.Waiting or BulkExportState.Running;
}

/// <summary>How a request for a bulk export went: the new job, the person's own job already under way, or a full line.</summary>
public sealed record BulkExportStart(BulkExportJob? Started, BulkExportJob? Active, bool LineFull);
~~~~

Replace the whole of `src/Vitals.Api/Exports/BulkExportSweeper.cs` with:

~~~~csharp
namespace Vitals.Api.Exports;

/// <summary>
/// The clean-up of bulk exports (sub-project 3 spec 3c; the multi-server spec, 3.3), on every server, every ten
/// minutes: in the database, files whose day has passed are removed and the chunks and jobs nothing needs are deleted
/// (<see cref="BulkExportQueue.SweepAsync"/>, safe when two servers sweep together); in this server's folder, bulk
/// export files a day old that the job running here doesn't own (<see cref="BulkExportFiles.Sweep"/>).
/// </summary>
public sealed class BulkExportSweeper(IServiceScopeFactory scopes, BulkExportFiles files, BulkExportWorker worker, TimeProvider clock, ILogger<BulkExportSweeper> logger) : BackgroundService
{
    public static readonly TimeSpan Every = TimeSpan.FromMinutes(10);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Every, clock);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var (expired, chunks) = await scope.ServiceProvider.GetRequiredService<BulkExportQueue>().SweepAsync(stoppingToken);
                var local = files.Sweep(worker.Current);
                if (expired + chunks + local > 0)
                {
                    logger.LogInformation("Removed {Expired} bulk export files a day old, {Chunks} stored chunks nothing needs and {Local} files left in this server's folder.", expired, chunks, local);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "The bulk exports could not be swept; the next sweep tries again.");
            }
        }
    }
}
~~~~

Replace the whole of `src/Vitals.Api/Exports/BulkExportWorker.cs` with:

~~~~csharp
using Microsoft.AspNetCore.Identity;
using Vitals.Api.Auth;
using Vitals.Api.Endpoints;
using Vitals.Core.Export;
using Vitals.Data.Entities;
using Vitals.Data.Export;
using Vitals.Data.Settings;
using Vitals.Export;
using Vitals.Export.Bulk;

namespace Vitals.Api.Exports;

/// <summary>
/// This server's bulk export worker (sub-project 3 spec 3c, 8, 9; the multi-server spec, 3.3). Every few seconds, and at
/// once when a bulk export is asked for on this server, it takes the next job from the line in the database
/// (<see cref="BulkExportQueue.TakeAsync"/>): only while no other server runs one. While it runs the job it renews the
/// job's lease every <see cref="BulkExportQueue.RenewEvery"/>; if another server took the job over (this server's lease
/// ran out), it stops and discards what it made. Making the file is as before: it checks the person who asked can
/// still sign in, lists the systems (the chosen ones as they are now, or every system, the archived ones too when
/// asked), exports each with its components and knowledge entries but never attachments or sensitive fields, as the
/// person who asked, in the stored theme, into a <c>.zip</c> in this server's bulk exports folder (readable by VITALS'
/// own account only), audits each system, and reports its progress system by system. The finished .zip goes into the
/// database, 4 MB a chunk, and the job is ready on every server. A system that can't be exported, a disk that fills, or
/// a .zip that grows past <see cref="BulkExportFiles.MaxBytes"/> stops the job: it fails saying why (and at which
/// system), its partial files are deleted, and the reason is logged. When VITALS stops, a running job's partial files
/// are deleted at once and the job goes back to the front of the line, so another server starts it again.
/// </summary>
public sealed class BulkExportWorker(IServiceScopeFactory scopes, BulkExportFiles files, IExportRenderer renderer, ILogger<BulkExportWorker> logger) : BackgroundService
{
    /// <summary>The free space a bulk export needs before it starts.</summary>
    public const long MinFreeBytes = 256L * 1024 * 1024;

    /// <summary>The free space a running bulk export leaves before it stops: a quarter of what it needs to start.</summary>
    public const long MinFreeWhileRunningBytes = MinFreeBytes / 4;

    /// <summary>How often the worker looks for a job when nothing asks it to.</summary>
    public static readonly TimeSpan PollEvery = TimeSpan.FromSeconds(5);

    private readonly SemaphoreSlim _asked = new(0, 1);
    private readonly SemaphoreSlim _running = new(1, 1);

    /// <summary>The name this server's worker holds leases under, as the logs and the job show it.</summary>
    public string Owner { get; } = $"{Environment.MachineName}/{Environment.ProcessId}/{Guid.NewGuid():N}";

    /// <summary>The job this worker is running now, if any.</summary>
    public Guid? Current { get; private set; }

    /// <summary>A bulk export was asked for on this server: look for it now rather than at the next poll.</summary>
    public void Wake()
    {
        if (_asked.CurrentCount == 0)
        {
            try
            {
                _asked.Release();
            }
            catch (SemaphoreFullException)
            {
                // Already woken.
            }
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                while (await RunOnceAsync(stoppingToken))
                {
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "The bulk export line could not be read; trying again in a few seconds.");
            }

            try
            {
                await _asked.WaitAsync(PollEvery, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    /// <summary>Takes the next job, if there is one this server may run, and runs it. True when it ran one. Never two at once.</summary>
    public async Task<bool> RunOnceAsync(CancellationToken cancellationToken = default)
    {
        await _running.WaitAsync(cancellationToken);
        try
        {
            BulkExportJob? job;
            await using (var scope = scopes.CreateAsyncScope())
            {
                job = await scope.ServiceProvider.GetRequiredService<BulkExportQueue>().TakeAsync(Owner, cancellationToken);
            }

            if (job is null)
            {
                return false;
            }

            Current = job.Id;
            try
            {
                await RunAsync(job, cancellationToken);
            }
            finally
            {
                Current = null;
            }

            return true;
        }
        finally
        {
            _running.Release();
        }
    }

    /// <summary>Runs a job this worker took, renewing its lease meanwhile; a lease another server took over stops it.</summary>
    private async Task RunAsync(BulkExportJob job, CancellationToken stoppingToken)
    {
        using var lease = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        using var done = new CancellationTokenSource();
        var renewing = RenewAsync(job, lease, done.Token);
        try
        {
            await ExportAsync(job, lease, stoppingToken);
        }
        finally
        {
            await done.CancelAsync();
            await renewing;
        }
    }

    /// <summary>Renews the job's lease until it is done; when the lease is lost, the job is told to stop.</summary>
    private async Task RenewAsync(BulkExportJob job, CancellationTokenSource lease, CancellationToken done)
    {
        while (!done.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(BulkExportQueue.RenewEvery, done);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            try
            {
                await using var scope = scopes.CreateAsyncScope();
                if (!await scope.ServiceProvider.GetRequiredService<BulkExportQueue>().RenewAsync(job.Id, job.Attempt, CancellationToken.None))
                {
                    await lease.CancelAsync();
                    return;
                }
            }
            catch (Exception ex)
            {
                // The database is busy or away for a moment: the lease lasts longer than one renewal.
                logger.LogWarning(ex, "The lease on bulk export {JobId} could not be renewed; trying again.", job.Id);
            }
        }
    }

    /// <summary>
    /// Makes one job's file. Exceptions never leave, but VITALS stopping: the job fails instead, with why
    /// (<see cref="BulkExportFailure"/>): a system's file that couldn't be made (and which), the .zip that couldn't be
    /// written or stored, the start, or the size.
    /// </summary>
    private async Task ExportAsync(BulkExportJob job, CancellationTokenSource lease, CancellationToken stoppingToken)
    {
        var (id, attempt) = (job.Id, job.Attempt);
        var cancellationToken = lease.Token;
        var path = files.PathOf(id);
        var phase = BulkExportFailure.Start;
        string? current = null;
        using var acting = HttpCurrentUser.ActAs(job.StartedById, job.StartedBy);
        try
        {
            IReadOnlyList<(Guid Id, string Name)> systems;
            ExportTheme theme;
            using (var scope = scopes.CreateScope())
            {
                // Asked for while the account could sign in; made only if it still can.
                if (await scope.ServiceProvider.GetRequiredService<UserManager<VitalsUser>>().FindByIdAsync(job.StartedById.ToString()) is not { IsActive: true })
                {
                    throw new InvalidOperationException($"The account {job.StartedById} is no longer active.");
                }

                var builder = scope.ServiceProvider.GetRequiredService<ExportBuilder>();
                systems = job.Chosen is { } chosen
                    ? await builder.SystemsAsync([.. chosen.Select(s => s.Id)], cancellationToken)
                    : await builder.SystemsAsync(job.IncludeArchived, cancellationToken);
                theme = ExportThemeEndpoints.ForRendering(await scope.ServiceProvider.GetRequiredService<ExportThemeService>().LoadAsync(cancellationToken));
            }

            // A chosen system deleted since it was chosen is named in the README, by the name it had when it was chosen.
            var notExported = job.Chosen?.Where(c => systems.All(s => s.Id != c.Id)).Select(c => c.Name).ToList() ?? [];
            await ProgressAsync(job, lease, systems.Count, 0, null);
            phase = BulkExportFailure.Storage;
            Directory.CreateDirectory(files.Folder);
            CheckFreeSpace(MinFreeBytes);

            var options = BulkExportZip.Options(job.Format);
            var exported = 0;
            long jsonBytes, readmeBytes;
            await using (var stream = new FileStream(path, Owned(FileMode.Create, FileAccess.Write, FileOptions.None)))
            await using (var scratch = new FileStream(files.ScratchPathOf(id), Owned(FileMode.Create, FileAccess.ReadWrite, FileOptions.DeleteOnClose)))
            {
                using var zip = new BulkExportZip(stream, job.StartedAt, scratch);
                foreach (var (index, (systemId, name)) in systems.Index())
                {
                    current = name;
                    await ProgressAsync(job, lease, systems.Count, index, name);
                    phase = BulkExportFailure.Storage;
                    CheckFreeSpace(MinFreeWhileRunningBytes);
                    phase = BulkExportFailure.System;
                    using var scope = scopes.CreateScope();
                    var builder = scope.ServiceProvider.GetRequiredService<ExportBuilder>();
                    var built = await builder.BuildAsync(systemId, options, cancellationToken);
                    if (built.IsOk)
                    {
                        var file = renderer.Render(built.Value, theme);
                        phase = BulkExportFailure.Storage;
                        var entry = zip.Add(built.Value, file);
                        exported++;
                        if (stream.Length + scratch.Length > files.MaxBytes)
                        {
                            phase = BulkExportFailure.Size;
                            throw new InvalidOperationException($"The bulk export passed {files.MaxBytes} bytes at {name}.");
                        }

                        phase = BulkExportFailure.System;
                        await builder.AuditInBulkAsync(built.Value, entry, id, cancellationToken);
                    }
                    else if (job.Chosen is not null)
                    {
                        // Deleted since the list was made: there is nothing to export, and the README says so.
                        notExported.Add(name);
                    }

                    // Either way the next system waits a moment, so exports people make meanwhile get their turn at the
                    // PDF layout.
                    await Task.Yield();
                }

                phase = BulkExportFailure.Storage;
                current = null;
                zip.Finish(new BulkExportFacts(job.StartedAt, job.StartedBy, job.Format, job.Chosen is not null, job.IncludeArchived, theme.OrganizationName) { NotExported = notExported });
                jsonBytes = zip.Files.Single(f => f.Name == BulkExportZip.JsonEntry).Size;
                readmeBytes = zip.Files.Single(f => f.Name == BulkExportZip.ReadmeEntry).Size;
                await stream.FlushAsync(cancellationToken);
            }

            // Into the database, so any server sends it; then this server's copy goes.
            await using (var scope = scopes.CreateAsyncScope())
            {
                var queue = scope.ServiceProvider.GetRequiredService<BulkExportQueue>();
                long size;
                await using (var read = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 64 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan))
                {
                    size = await queue.StoreFileAsync(id, attempt, read, cancellationToken);
                }

                if (!await queue.FinishAsync(id, attempt, new BulkExportFinished(BulkExportZip.FileName(job.StartedAt), size, exported, notExported, jsonBytes, readmeBytes), cancellationToken))
                {
                    await lease.CancelAsync();
                    cancellationToken.ThrowIfCancellationRequested();
                }
            }

            files.Delete(id);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // VITALS is stopping: the partial files go now, and another server starts the job again at once.
            files.Delete(id);
            await InScopeAsync(queue => queue.ReleaseAsync(id, attempt));
            throw;
        }
        catch (OperationCanceledException) when (lease.IsCancellationRequested)
        {
            // Another server took the job over after this server's lease ran out: what was made here is discarded.
            files.Delete(id);
            logger.LogWarning("The bulk export {JobId} was taken over by another server (attempt {Attempt} lost its lease); this server stopped it.", id, attempt);
        }
        catch (Exception ex) when (stoppingToken.IsCancellationRequested)
        {
            // VITALS is stopping, and the cancellation came out as another error (a database or file call cut short).
            files.Delete(id);
            await InScopeAsync(queue => queue.ReleaseAsync(id, attempt));
            logger.LogInformation(ex, "The bulk export {JobId} was given back as VITALS stopped.", id);
        }
        catch (Exception ex) when (lease.IsCancellationRequested)
        {
            files.Delete(id);
            logger.LogWarning(ex, "The bulk export {JobId} was taken over by another server (attempt {Attempt} lost its lease); this server stopped it.", id, attempt);
        }
        catch (Exception ex)
        {
            // A file that couldn't be read or written is the storage's fault, whichever system was being exported.
            var failure = phase != BulkExportFailure.Size && ex is IOException or UnauthorizedAccessException ? BulkExportFailure.Storage : phase;
            var at = failure is BulkExportFailure.System or BulkExportFailure.Size ? current : null;
            files.Delete(id);
            await InScopeAsync(queue => queue.FailAsync(id, attempt, failure, at, CancellationToken.None));
            logger.LogError(ex, "The bulk export {JobId} stopped ({Failure}) at {System}.", id, failure, at ?? "no system");
        }
    }

    /// <summary>Records the job's progress; a job this attempt no longer holds stops here.</summary>
    private async Task ProgressAsync(BulkExportJob job, CancellationTokenSource lease, int total, int done, string? current)
    {
        await using var scope = scopes.CreateAsyncScope();
        if (!await scope.ServiceProvider.GetRequiredService<BulkExportQueue>().ProgressAsync(job.Id, job.Attempt, total, done, current, lease.Token))
        {
            await lease.CancelAsync();
            lease.Token.ThrowIfCancellationRequested();
        }
    }

    private async Task InScopeAsync(Func<BulkExportQueue, Task> work)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await work(scope.ServiceProvider.GetRequiredService<BulkExportQueue>());
        }
        catch (Exception ex)
        {
            // The lease runs out on its own and the sweep tidies up.
            logger.LogWarning(ex, "The bulk export line could not be updated.");
        }
    }

    /// <summary>Stops the job (as storage) when the folder's disk has less free space than this.</summary>
    private void CheckFreeSpace(long needed)
    {
        long free;
        try
        {
            free = new DriveInfo(Path.GetFullPath(files.Folder)).AvailableFreeSpace;
        }
        catch (ArgumentException ex)
        {
            // A folder whose drive can't be told (a network share on some systems): its free space goes unchecked.
            logger.LogDebug(ex, "The free space of {Folder} could not be read.", files.Folder);
            return;
        }

        if (free < needed)
        {
            throw new IOException($"Less than {needed / (1024 * 1024)} MB is free in {files.Folder}.");
        }
    }

    /// <summary>A bulk export's file, readable and writable by VITALS' own account only where the system has such permissions.</summary>
    private static FileStreamOptions Owned(FileMode mode, FileAccess access, FileOptions options)
    {
        var stream = new FileStreamOptions { Mode = mode, Access = access, Share = FileShare.None, BufferSize = 64 * 1024, Options = options };
        if (!OperatingSystem.IsWindows())
        {
            stream.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        }

        return stream;
    }
}
~~~~

Delete `src/Vitals.Api/Exports/BulkExports.cs` (`git rm -q src/Vitals.Api/Exports/BulkExports.cs`).

In `src/Vitals.Api/Hosting/StorageSetup.cs`, replace:

~~~~csharp
                var foreign = Directory.EnumerateFiles(folder).Select(Path.GetFileName).FirstOrDefault(name => !BulkExports.IsBulkFile(name!) && !IsSystemFile(Path.Combine(folder, name!)));
                if (foreign is not null)
~~~~

with:

~~~~csharp
                var foreign = Directory.EnumerateFiles(folder).Select(Path.GetFileName).FirstOrDefault(name => !BulkExportFiles.IsBulkFile(name!) && !IsSystemFile(Path.Combine(folder, name!)));
                if (foreign is not null)
~~~~

In `src/Vitals.Api/Program.cs`, replace:

~~~~csharp
builder.Services.AddSingleton<IOnCallRenderer, OnCallRenderer>();
builder.Services.AddSingleton<BulkExports>();
if (!BuildTimeDocument.IsGenerating)
{
    builder.Services.AddHostedService<BulkExportWorker>();
    builder.Services.AddHostedService<BulkExportSweeper>();
~~~~

with:

~~~~csharp
builder.Services.AddSingleton<IOnCallRenderer, OnCallRenderer>();
builder.Services.AddScoped<BulkExportQueue>();
builder.Services.AddSingleton<BulkExportFiles>();
builder.Services.AddSingleton<BulkExportWorker>();
if (!BuildTimeDocument.IsGenerating)
{
    builder.Services.AddHostedService(services => services.GetRequiredService<BulkExportWorker>());
    builder.Services.AddHostedService<BulkExportSweeper>();
~~~~

- [ ] **Step 4: Run the tests, regenerate the client's types and see them pass**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\(" | sort -u
dotnet test Vitals.slnx --no-build 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+" | sort
(cd client && npm run generate:api > /dev/null && git diff --stat -- src/app/api/schema.d.ts | tail -1 && npm run check:api 2>&1 | tail -1)
~~~~

Expected:

~~~~text
    0 Error(s)
    0 Warning(s)
Passed!  - Failed:     0, Passed:    99, Skipped:     0, Total:    99
Passed!  - Failed:     0, Passed:   191, Skipped:     0, Total:   191
Passed!  - Failed:     0, Passed:   565, Skipped:     0, Total:   565
Passed!  - Failed:     0, Passed:   740, Skipped:     0, Total:   740
Passed!  - Failed:     0, Passed:   823, Skipped:     0, Total:   823
 1 file changed, 1 insertion(+), 1 deletion(-)
src/app/api/schema.d.ts matches the API.
~~~~

- [ ] **Step 5: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add client/src/app/api/schema.d.ts
git add src/Vitals.Api/Exports/BulkExportFiles.cs
git add tests/Vitals.Api.Tests/BulkExportFilesTests.cs
git add src/Vitals.Api/Endpoints/BulkExportEndpoints.cs
git add src/Vitals.Api/Exports/BulkExportQueue.cs
git add src/Vitals.Api/Exports/BulkExportSweeper.cs
git add src/Vitals.Api/Exports/BulkExportWorker.cs
git add src/Vitals.Api/Hosting/StorageSetup.cs
git add src/Vitals.Api/Program.cs
git add tests/Vitals.Api.Tests/BulkExportEndpointsTests.cs
git commit -q -F - <<'EOF'
feat(api): bulk exports run from the line in the database on whichever server takes them, renew their lease, are taken over when a server stops, and download from any server; client types regenerated

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 10: The startup lock

Decision 76. Startup work runs under `IStartupLock`: `SqlServerStartupLock` (`sp_getapplock`) on SQL Server,
`NoStartupLock` on SQLite. The tests check the SQL Server lock's command and how its answer is read, which lock each
provider gets, that the timeout is checked, that SQLite's lock waits for nothing, that migrations and seeding happen
inside the lock, and that a lock that can't be taken stops startup with a critical log line.

**Files:**
- Create: `src/Vitals.Api/Hosting/StartupLock.cs`
- Modify: `src/Vitals.Api/Hosting/DatabaseSetup.cs`, `src/Vitals.Api/Hosting/StartupWork.cs`
- Test: `tests/Vitals.Api.Tests/StartupLockTests.cs`

- [ ] **Step 1: The failing tests**

Create `tests/Vitals.Api.Tests/StartupLockTests.cs`:

~~~~csharp
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Vitals.Api.Hosting;
using Vitals.Api.Tests.Support;

namespace Vitals.Api.Tests;

/// <summary>
/// The startup lock (the multi-server spec, 3.5): on SQL Server an application lock of VITALS' own, taken with a
/// timeout, so two servers never migrate or seed at once; on SQLite nothing to wait for. SQL Server isn't available
/// where VITALS is built, so its lock is checked by the command it sends and by how it reads the answer.
/// </summary>
public class StartupLockTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Fact]
    public void On_sql_server_the_lock_is_an_exclusive_session_lock_of_its_own_waited_for_up_to_the_timeout()
    {
        var (text, parameters, commandTimeout) = SqlServerStartupLock.AcquireCommand(TimeSpan.FromSeconds(300));

        Assert.Equal(
            """
            DECLARE @result int;
            EXEC @result = sp_getapplock @Resource = @resource, @LockMode = N'Exclusive', @LockOwner = N'Session', @LockTimeout = @timeoutMs;
            SELECT @result;
            """,
            text);
        Assert.Equal(["@resource=VITALS:Startup", "@timeoutMs=300000"], parameters.Select(p => $"{p.ParameterName}={p.Value}"));
        Assert.Equal(330, commandTimeout);
        Assert.Equal("EXEC sp_releaseapplock @Resource = @resource, @LockOwner = N'Session';", SqlServerStartupLock.ReleaseSql);
    }

    [Theory]
    [InlineData(0, null)]
    [InlineData(1, null)]
    [InlineData(-1, "Another VITALS server kept the startup lock (VITALS:Startup) for more than 300 seconds, so this one didn't run migrations alongside it. Start it again once the other has started, or raise Startup:LockTimeoutSeconds.")]
    [InlineData(-2, "Waiting for the startup lock (VITALS:Startup) was cancelled.")]
    [InlineData(-3, "Waiting for the startup lock (VITALS:Startup) was chosen as a deadlock victim.")]
    [InlineData(-999, "SQL Server could not give the startup lock (VITALS:Startup): sp_getapplock returned -999.")]
    public void Only_a_lock_sql_server_gave_lets_startup_go_on(int result, string? refusal)
    {
        var error = Record.Exception(() => SqlServerStartupLock.Check(result, TimeSpan.FromSeconds(300)));

        Assert.Equal(refusal, error?.Message);
    }

    [Fact]
    public void Sql_server_gets_its_lock_and_sqlite_none_and_the_timeout_is_checked()
    {
        static IStartupLock LockFor(string provider, string? timeout = null)
        {
            var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
            builder.Configuration["Database:Provider"] = provider;
            builder.Configuration["ConnectionStrings:Vitals"] = provider == "SqlServer" ? "Server=db.riverton.example;Database=Vitals;Integrated Security=true" : "Data Source=vitals.db";
            builder.Configuration[DatabaseSetup.LockTimeoutKey] = timeout;
            builder.AddVitalsDatabase();
            return builder.Services.BuildServiceProvider().GetRequiredService<IStartupLock>();
        }

        Assert.IsType<SqlServerStartupLock>(LockFor("SqlServer"));
        Assert.IsType<NoStartupLock>(LockFor("Sqlite"));
        Assert.Equal("Startup:LockTimeoutSeconds must be from 1 to 3600, not 0.", Assert.Throws<InvalidOperationException>(() => LockFor("SqlServer", "0")).Message);
    }

    [Fact]
    public async Task On_sqlite_the_lock_is_nothing_to_wait_for()
    {
        var startupLock = factory.Services.GetRequiredService<IStartupLock>();

        var both = await Task.WhenAll(startupLock.AcquireAsync(), startupLock.AcquireAsync()).WaitAsync(TimeSpan.FromSeconds(5));

        Assert.IsType<NoStartupLock>(startupLock);
        foreach (var held in both)
        {
            await held.DisposeAsync();
        }
    }

    [Fact]
    public void A_lock_that_cannot_be_taken_stops_startup_saying_why()
    {
        var logs = new LogCollector();
        var host = factory.With().WithWebHostBuilder(builder =>
        {
            builder.ConfigureLogging(logging => logging.AddProvider(logs));
            builder.ConfigureTestServices(services => services.AddSingleton<IStartupLock>(new RefusedLock()));
        });

        var error = Assert.Throws<InvalidOperationException>(() => host.CreateClient());

        Assert.Equal(RefusedLock.Message, error.Message);
        var critical = Assert.Single(logs.Entries, e => e.Level == LogLevel.Critical);
        Assert.Equal((StartupWork.LoggerName, $"{RefusedLock.Message} VITALS cannot start."), (critical.Category, critical.Message));
    }

    [Fact]
    public async Task Migrations_and_seeding_run_while_the_lock_is_held()
    {
        var recording = new RecordingLock();
        await using var host = factory.With().WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddSingleton<IStartupLock>(provider => recording.For(provider))));

        _ = host.Services;

        Assert.Equal((0, true), (recording.MigrationsWhenTaken, recording.AdminWhenGivenBack));
    }

    /// <summary>Notes what was done when the lock was taken and when it was given back.</summary>
    private sealed class RecordingLock
    {
        public int MigrationsWhenTaken { get; private set; } = -1;

        public bool AdminWhenGivenBack { get; private set; }

        public IStartupLock For(IServiceProvider provider) => new Lock(this, provider);

        private sealed class Lock(RecordingLock recording, IServiceProvider provider) : IStartupLock
        {
            public async Task<IAsyncDisposable> AcquireAsync(CancellationToken cancellationToken = default)
            {
                await using var scope = provider.CreateAsyncScope();
                recording.MigrationsWhenTaken = (await scope.ServiceProvider.GetRequiredService<Vitals.Data.VitalsDbContext>().Database.GetAppliedMigrationsAsync(cancellationToken)).Count();
                return new Held(recording, provider);
            }
        }

        private sealed class Held(RecordingLock recording, IServiceProvider provider) : IAsyncDisposable
        {
            public async ValueTask DisposeAsync()
            {
                await using var scope = provider.CreateAsyncScope();
                var users = scope.ServiceProvider.GetRequiredService<Microsoft.AspNetCore.Identity.UserManager<Vitals.Data.Entities.VitalsUser>>();
                recording.AdminWhenGivenBack = await users.FindByNameAsync("admin") is not null;
            }
        }
    }

    private sealed class RefusedLock : IStartupLock
    {
        public const string Message = "Another VITALS server kept the startup lock (VITALS:Startup) for more than 300 seconds.";

        public Task<IAsyncDisposable> AcquireAsync(CancellationToken cancellationToken = default) => throw new InvalidOperationException(Message);
    }
}
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -E " error " | sed -E "s/ \[[^]]*\]$//; s#^.*/(src|tests)/#\1/#" | sort -u | head -3
~~~~

Expected (the first compile errors):

~~~~text
tests/Vitals.Api.Tests/StartupLockTests.cs(118,16): error CS0246: The type or namespace name 'IStartupLock' could not be found (are you missing a using directive or an assembly reference?)
tests/Vitals.Api.Tests/StartupLockTests.cs(120,89): error CS0246: The type or namespace name 'IStartupLock' could not be found (are you missing a using directive or an assembly reference?)
tests/Vitals.Api.Tests/StartupLockTests.cs(141,40): error CS0246: The type or namespace name 'IStartupLock' could not be found (are you missing a using directive or an assembly reference?)
~~~~

- [ ] **Step 3: The lock, its registration and the startup work under it**

In `src/Vitals.Api/Hosting/DatabaseSetup.cs`, replace:

~~~~csharp
    public const string TestingEnvironment = "Testing";
~~~~

with:

~~~~csharp
    public const string TestingEnvironment = "Testing";

    /// <summary>How long a server waits for another to finish its startup work (SQL Server only): 300 seconds unless set.</summary>
    public const string LockTimeoutKey = "Startup:LockTimeoutSeconds";
~~~~

In `src/Vitals.Api/Hosting/DatabaseSetup.cs`, replace:

~~~~csharp
        builder.Services.AddSingleton<SqliteKeepAlive>();
        return builder;
    }
~~~~

with:

~~~~csharp
        builder.Services.AddSingleton<SqliteKeepAlive>();
        builder.Services.AddSingleton<IStartupLock>(_ => VitalsDbOptions.ReadProvider(configuration) == DatabaseProvider.SqlServer
            ? new SqlServerStartupLock(VitalsDbOptions.ReadConnectionString(configuration), LockTimeout(configuration))
            : new NoStartupLock());
        return builder;
    }

    /// <summary>Startup:LockTimeoutSeconds, from 1 to 3,600 (300 unless set).</summary>
    public static TimeSpan LockTimeout(IConfiguration configuration)
    {
        var seconds = configuration.GetValue(LockTimeoutKey, 300);
        return seconds is >= 1 and <= 3600
            ? TimeSpan.FromSeconds(seconds)
            : throw new InvalidOperationException($"{LockTimeoutKey} must be from 1 to 3600, not {seconds}.");
    }
~~~~

Create `src/Vitals.Api/Hosting/StartupLock.cs`:

~~~~csharp
using System.Globalization;
using Microsoft.Data.SqlClient;

namespace Vitals.Api.Hosting;

/// <summary>
/// Startup work that must not run on two servers at once (the multi-server spec, 3.5): migrations, the roles, the
/// reference data, the admin account and the sample data run while this is held. A server that can't take it within
/// the timeout stops, saying why.
/// </summary>
public interface IStartupLock
{
    /// <summary>Waits for the lock; disposing the result gives it back.</summary>
    Task<IAsyncDisposable> AcquireAsync(CancellationToken cancellationToken = default);
}

/// <summary>SQLite: a database file can't be shared between servers, so there is only ever one, and nothing to wait for.</summary>
public sealed class NoStartupLock : IStartupLock
{
    public Task<IAsyncDisposable> AcquireAsync(CancellationToken cancellationToken = default) => Task.FromResult<IAsyncDisposable>(Nothing.Instance);

    private sealed class Nothing : IAsyncDisposable
    {
        public static readonly Nothing Instance = new();

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}

/// <summary>
/// SQL Server: an application lock (<c>sp_getapplock</c>, exclusive, owned by the session) on a connection of its own,
/// unpooled so the session really ends with it. A second server waits up to the timeout, then finds the work done.
/// The resource is VITALS' own, not the one EF Core's migrations lock.
/// </summary>
public sealed class SqlServerStartupLock(string connectionString, TimeSpan timeout) : IStartupLock
{
    public const string Resource = "VITALS:Startup";

    /// <summary>Takes the lock and returns sp_getapplock's result: 0 or 1 when it is held, below 0 when it isn't.</summary>
    public const string AcquireSql = """
        DECLARE @result int;
        EXEC @result = sp_getapplock @Resource = @resource, @LockMode = N'Exclusive', @LockOwner = N'Session', @LockTimeout = @timeoutMs;
        SELECT @result;
        """;

    public const string ReleaseSql = "EXEC sp_releaseapplock @Resource = @resource, @LockOwner = N'Session';";

    /// <summary>The command that takes the lock: its text, its parameters, and how long it may run (the wait, and some).</summary>
    public static (string Text, IReadOnlyList<SqlParameter> Parameters, int CommandTimeoutSeconds) AcquireCommand(TimeSpan timeout) =>
        (AcquireSql,
        [
            new SqlParameter("@resource", System.Data.SqlDbType.NVarChar, 255) { Value = Resource },
            new SqlParameter("@timeoutMs", System.Data.SqlDbType.Int) { Value = (int)timeout.TotalMilliseconds },
        ],
        (int)timeout.TotalSeconds + 30);

    /// <summary>Throws, saying why, unless sp_getapplock's result means the lock is held.</summary>
    public static void Check(int result, TimeSpan timeout)
    {
        if (result >= 0)
        {
            return;
        }

        var seconds = timeout.TotalSeconds.ToString("N0", CultureInfo.InvariantCulture);
        throw new InvalidOperationException(result switch
        {
            -1 => $"Another VITALS server kept the startup lock ({Resource}) for more than {seconds} seconds, so this one didn't run migrations alongside it. Start it again once the other has started, or raise Startup:LockTimeoutSeconds.",
            -2 => $"Waiting for the startup lock ({Resource}) was cancelled.",
            -3 => $"Waiting for the startup lock ({Resource}) was chosen as a deadlock victim.",
            _ => $"SQL Server could not give the startup lock ({Resource}): sp_getapplock returned {result.ToString(CultureInfo.InvariantCulture)}.",
        });
    }

    public async Task<IAsyncDisposable> AcquireAsync(CancellationToken cancellationToken = default)
    {
        var connection = new SqlConnection(new SqlConnectionStringBuilder(connectionString) { Pooling = false }.ConnectionString);
        try
        {
            await connection.OpenAsync(cancellationToken);
            var (text, parameters, commandTimeout) = AcquireCommand(timeout);
            await using var command = connection.CreateCommand();
            command.CommandText = text;
            command.CommandTimeout = commandTimeout;
            command.Parameters.AddRange([.. parameters]);
            Check(Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken), CultureInfo.InvariantCulture), timeout);
            return new Held(connection);
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }

    private sealed class Held(SqlConnection connection) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            try
            {
                await using var command = connection.CreateCommand();
                command.CommandText = ReleaseSql;
                command.Parameters.Add(new SqlParameter("@resource", System.Data.SqlDbType.NVarChar, 255) { Value = Resource });
                await command.ExecuteNonQueryAsync();
            }
            catch (SqlException)
            {
                // Closing the session below gives the lock back too; an error here must not hide the startup's own.
            }
            finally
            {
                await connection.DisposeAsync();
            }
        }
    }
}
~~~~

In `src/Vitals.Api/Hosting/StartupWork.cs`, replace:

~~~~csharp
    /// migrations, the roles, the reference data, the admin account, the sample data (Seed:SampleData, which stores a
    /// secret value, so the key comes first), then a warning about stored secret values whose key is gone.
    /// </summary>
~~~~

with:

~~~~csharp
    /// migrations, the roles, the reference data, the admin account, the sample data (Seed:SampleData, which stores a
    /// secret value, so the key comes first), all under the startup lock (<see cref="IStartupLock"/>: one server at a
    /// time on SQL Server), then a warning about stored secret values whose key is gone.
    /// </summary>
~~~~

In `src/Vitals.Api/Hosting/StartupWork.cs`, replace:

~~~~csharp
        var services = scope.ServiceProvider;
        try
~~~~

with:

~~~~csharp
        var services = scope.ServiceProvider;

        // One server at a time (the multi-server spec, 3.5); the seeders also cope with another doing the same work.
        IAsyncDisposable held;
        try
        {
            held = await app.Services.GetRequiredService<IStartupLock>().AcquireAsync();
        }
        catch (Exception ex)
        {
            logger.LogCritical(ex, "{Problem} VITALS cannot start.", ex is InvalidOperationException ? ex.Message : "The startup lock could not be taken.");
            throw;
        }

        await using (held)
        {
            await RunUnderLockAsync(app, services, logger);
        }

        await SecretKeySetup.WarnAboutUnreadableValuesAsync(services, logger);
    }

    /// <summary>The work only one server may do at a time: migrations, the roles, reference data, the admin account and sample data.</summary>
    private static async Task RunUnderLockAsync(WebApplication app, IServiceProvider services, ILogger logger)
    {
        try
~~~~

In `src/Vitals.Api/Hosting/StartupWork.cs`, replace:

~~~~csharp
            }
        }

        await SecretKeySetup.WarnAboutUnreadableValuesAsync(services, logger);
    }
~~~~

with:

~~~~csharp
            }
        }
    }
~~~~

- [ ] **Step 4: Run the tests and see them pass**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\(" | sort -u
dotnet test Vitals.slnx --no-build 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+" | sort
~~~~

Expected:

~~~~text
    0 Error(s)
    0 Warning(s)
Passed!  - Failed:     0, Passed:    99, Skipped:     0, Total:    99
Passed!  - Failed:     0, Passed:   191, Skipped:     0, Total:   191
Passed!  - Failed:     0, Passed:   565, Skipped:     0, Total:   565
Passed!  - Failed:     0, Passed:   740, Skipped:     0, Total:   740
Passed!  - Failed:     0, Passed:   834, Skipped:     0, Total:   834
~~~~

- [ ] **Step 5: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add src/Vitals.Api/Hosting/StartupLock.cs
git add tests/Vitals.Api.Tests/StartupLockTests.cs
git add src/Vitals.Api/Hosting/DatabaseSetup.cs
git add src/Vitals.Api/Hosting/StartupWork.cs
git commit -q -F - <<'EOF'
feat(api): startup work runs under a startup lock: sp_getapplock on SQL Server (Startup:LockTimeoutSeconds), nothing to wait for on SQLite

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 11: Forwarded headers from the listed proxies

Decision 77. `Proxy:KnownProxies`, `Proxy:KnownNetworks` and `Proxy:ForwardLimit`. A test server has no client address,
so the tests give each request one from a test header, before anything else sees it; then HTTPS said by a known proxy
is believed (no redirect, HSTS) and by anyone else ignored, each client behind a known proxy is rate limited on its
own, only the address the proxy saw counts, and a bad setting stops startup.

**Files:**
- Create: `src/Vitals.Api/Http/ProxySetup.cs`
- Modify: `src/Vitals.Api/Hosting/StartupWork.cs`, `src/Vitals.Api/Program.cs`
- Test: `tests/Vitals.Api.Tests/ForwardedHeadersTests.cs`

- [ ] **Step 1: The failing tests**

Create `tests/Vitals.Api.Tests/ForwardedHeadersTests.cs`:

~~~~csharp
using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Api.Hosting;
using Vitals.Api.Tests.Support;

namespace Vitals.Api.Tests;

/// <summary>
/// Behind a load balancer (the multi-server spec, 3.6): X-Forwarded-Proto and X-Forwarded-For are believed from the
/// configured proxies only, so HTTPS is recognised and each client is rate limited on its own; from anyone else, and
/// with no proxy configured, they are ignored.
/// </summary>
public class ForwardedHeadersTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    /// <summary>Who the request comes from, as the network would say: a test server has no address of its own.</summary>
    private const string From = "X-Test-Remote-Address";

    private WebApplicationFactory<Program> Host(params (string Key, string? Value)[] settings) => factory.With(settings).WithWebHostBuilder(builder =>
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Vitals", DatabaseSetup.InMemoryConnectionString());
        builder.UseSetting("https_port", "443");
        builder.ConfigureTestServices(services => services.AddSingleton<IStartupFilter, RemoteAddressFromHeader>());
    });

    private static async Task<HttpResponseMessage> GetAsync(WebApplicationFactory<Program> host, string from, string? proto = null, string path = "/api/v1/field-types")
    {
        var client = host.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, BaseAddress = new Uri("http://vitals.example") });
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Add(From, from);
        if (proto is not null)
        {
            request.Headers.Add("X-Forwarded-Proto", proto);
        }

        return await client.SendAsync(request);
    }

    [Theory]
    [InlineData("10.0.0.5", "Proxy:KnownProxies:0", "10.0.0.5")]
    [InlineData("::ffff:10.0.0.5", "Proxy:KnownProxies:0", "10.0.0.5")]
    [InlineData("10.1.2.3", "Proxy:KnownNetworks:0", "10.1.0.0/16")]
    [InlineData("::ffff:10.1.2.3", "Proxy:KnownNetworks:0", "10.1.0.0/16")]
    public async Task Https_said_by_a_known_proxy_is_believed(string from, string key, string value)
    {
        var response = await GetAsync(Host((key, value)), from, proto: "https");

        // Not sent to HTTPS: it reached the API (which wants a sign-in), as HTTPS.
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.True(response.Headers.Contains("Strict-Transport-Security"));
    }

    [Theory]
    [InlineData("10.0.0.9", "Proxy:KnownProxies:0", "10.0.0.5")]
    [InlineData("10.2.0.1", "Proxy:KnownNetworks:0", "10.1.0.0/16")]
    [InlineData("127.0.0.1", "Proxy:KnownProxies:0", "10.0.0.5")]
    [InlineData("127.0.0.1", null, null)]
    public async Task Https_said_by_anyone_else_is_ignored(string from, string? key, string? value)
    {
        var host = key is null ? Host() : Host((key, value));

        var response = await GetAsync(host, from, proto: "https");

        Assert.Equal(HttpStatusCode.TemporaryRedirect, response.StatusCode);
        Assert.Equal("https://vitals.example/api/v1/field-types", response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Each_client_behind_a_known_proxy_is_rate_limited_on_its_own_and_behind_another_all_as_one()
    {
        var known = Host(("Proxy:KnownProxies:0", "10.0.0.5"), ("Api:Limits:UnsafeRequestsPerWindow", "2"));
        var unknown = Host(("Proxy:KnownProxies:0", "10.0.0.5"), ("Api:Limits:UnsafeRequestsPerWindow", "2"));

        async Task<HttpStatusCode> PostAsync(WebApplicationFactory<Program> host, string proxy, string client)
        {
            var http = host.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, BaseAddress = new Uri("https://vitals.example") });
            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/logout");
            request.Headers.Add(From, proxy);
            request.Headers.Add("X-Forwarded-For", client);
            return (await http.SendAsync(request)).StatusCode;
        }

        var first = new[] { await PostAsync(known, "10.0.0.5", "203.0.113.1"), await PostAsync(known, "10.0.0.5", "203.0.113.1"), await PostAsync(known, "10.0.0.5", "203.0.113.1") };
        var other = await PostAsync(known, "10.0.0.5", "203.0.113.2");
        var all = new[] { await PostAsync(unknown, "10.0.0.9", "203.0.113.1"), await PostAsync(unknown, "10.0.0.9", "203.0.113.2"), await PostAsync(unknown, "10.0.0.9", "203.0.113.3") };

        Assert.Equal(HttpStatusCode.TooManyRequests, first[2]);
        Assert.DoesNotContain(HttpStatusCode.TooManyRequests, first[..2]);
        Assert.NotEqual(HttpStatusCode.TooManyRequests, other);
        Assert.Equal(HttpStatusCode.TooManyRequests, all[2]);
    }

    [Fact]
    public async Task Only_the_address_the_proxy_saw_counts_not_what_a_client_wrote_before_it()
    {
        var host = Host(("Proxy:KnownProxies:0", "10.0.0.5"), ("Api:Limits:UnsafeRequestsPerWindow", "2"));
        var http = host.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, BaseAddress = new Uri("https://vitals.example") });

        async Task<HttpStatusCode> PostAsync(string forwardedFor)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/logout");
            request.Headers.Add(From, "10.0.0.5");
            request.Headers.Add("X-Forwarded-For", forwardedFor);
            return (await http.SendAsync(request)).StatusCode;
        }

        // One client, 203.0.113.7, writing a different address of its own in front each time.
        var answers = new[] { await PostAsync("198.51.100.1, 203.0.113.7"), await PostAsync("198.51.100.2, 203.0.113.7"), await PostAsync("198.51.100.3, 203.0.113.7") };

        Assert.Equal(HttpStatusCode.TooManyRequests, answers[2]);
    }

    [Theory]
    [InlineData("Proxy:KnownProxies:0", "lb-01", "Proxy:KnownProxies has \"lb-01\", which isn't an IP address.")]
    [InlineData("Proxy:KnownNetworks:0", "10.1.0.0", "Proxy:KnownNetworks has \"10.1.0.0\", which isn't a network such as 10.0.0.0/24.")]
    [InlineData("Proxy:ForwardLimit", "0", "Proxy:ForwardLimit must be from 1 to 10, not 0.")]
    public void A_proxy_setting_that_isnt_an_address_stops_startup_saying_which(string key, string value, string message)
    {
        var error = Assert.Throws<InvalidOperationException>(() => Host((key, value)).CreateClient());

        Assert.Equal(message, error.Message);
    }

    /// <summary>Gives each request the remote address its test header names, before anything else sees it.</summary>
    private sealed class RemoteAddressFromHeader : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((context, nextMiddleware) =>
            {
                if (context.Request.Headers[From] is [{ } address])
                {
                    context.Connection.RemoteIpAddress = IPAddress.Parse(address);
                }

                return nextMiddleware(context);
            });
            next(app);
        };
    }
}
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\(" | sort -u
dotnet test tests/Vitals.Api.Tests --no-build --filter "FullyQualifiedName~ForwardedHeadersTests" 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+"
~~~~

Expected (they compile, since they use only settings; the five that expect forwarded headers to be ignored pass already, the eight that expect them believed from a listed proxy, or a bad setting refused, fail):

~~~~text
    0 Error(s)
    0 Warning(s)
Failed!  - Failed:     8, Passed:     5, Skipped:     0, Total:    13
~~~~

- [ ] **Step 3: The setup, the pipeline and the startup warning**

In `src/Vitals.Api/Hosting/StartupWork.cs`, replace:

~~~~csharp
using Vitals.Api.Auth;
using Vitals.Api.Search;
~~~~

with:

~~~~csharp
using Vitals.Api.Auth;
using Vitals.Api.Http;
using Vitals.Api.Search;
~~~~

In `src/Vitals.Api/Hosting/StartupWork.cs`, replace:

~~~~csharp
    /// Outside Development the sign-in and antiforgery cookies are HTTPS-only. Once the server is listening, warns when
    /// none of its addresses is HTTPS (and it is not IIS in-process, where IIS holds the certificate).
    /// </summary>
    private static void WarnWhenNotServedOverHttps(WebApplication app, ILogger logger)
    {
        if (app.Environment.IsDevelopment())
        {
~~~~

with:

~~~~csharp
    /// Outside Development the sign-in and antiforgery cookies are HTTPS-only. Once the server is listening, warns when
    /// none of its addresses is HTTPS (and it is not IIS in-process, where IIS holds the certificate, nor behind a listed
    /// proxy, which says when it was reached over HTTPS).
    /// </summary>
    private static void WarnWhenNotServedOverHttps(WebApplication app, ILogger logger)
    {
        if (app.Environment.IsDevelopment() || ProxySetup.IsConfigured(app.Configuration))
        {
~~~~

In `src/Vitals.Api/Hosting/StartupWork.cs`, replace:

~~~~csharp
                    "VITALS is not listening on an HTTPS address. Outside Development, sign-in and every change need HTTPS: serve it directly over HTTPS, "
                    + "run it in-process in IIS, or put it behind a proxy that terminates TLS (forwarded headers are not supported yet, so that does not work for now).");
            }
~~~~

with:

~~~~csharp
                    "VITALS is not listening on an HTTPS address. Outside Development, sign-in and every change need HTTPS: serve it directly over HTTPS, "
                    + "run it in-process in IIS, or put it behind a proxy that terminates TLS and list that proxy in Proxy:KnownProxies or Proxy:KnownNetworks.");
            }
~~~~

Create `src/Vitals.Api/Http/ProxySetup.cs`:

~~~~csharp
using System.Globalization;
using System.Net;
using Microsoft.AspNetCore.HttpOverrides;

namespace Vitals.Api.Http;

/// <summary>
/// Proxy: the load balancers or reverse proxies in front of VITALS (the multi-server spec, 3.6), whose
/// <c>X-Forwarded-For</c> and <c>X-Forwarded-Proto</c> are believed: by address (<see cref="KnownProxies"/>) or by
/// network in CIDR form (<see cref="KnownNetworks"/>). <see cref="ForwardLimit"/> is how many proxies in a row may
/// have added to the headers (1 unless set).
/// </summary>
public sealed class ProxySettings
{
    public const string Section = "Proxy";

    public string[] KnownProxies { get; set; } = [];

    public string[] KnownNetworks { get; set; } = [];

    public int ForwardLimit { get; set; } = 1;
}

/// <summary>
/// Forwarded headers, from the configured proxies only. With a proxy listed, a request it forwarded keeps the scheme
/// and client address the proxy saw, so HTTPS is recognised (no redirect loop, HSTS, Secure cookies) and the rate limit
/// counts each client, not the proxy. With none listed (and by default) the headers are ignored, as before: ASP.NET
/// Core's own default trust of the loopback address is cleared. A setting that isn't an address or a network stops
/// startup, saying which.
/// </summary>
public static class ProxySetup
{
    public static IServiceCollection AddVitalsProxies(this IServiceCollection services, IConfiguration configuration)
    {
        var settings = Read(configuration);
        var problems = new List<string>();
        var proxies = new List<IPAddress>();
        foreach (var proxy in settings.KnownProxies)
        {
            if (IPAddress.TryParse(proxy.Trim(), out var address))
            {
                proxies.Add(address);
            }
            else
            {
                problems.Add($"{ProxySettings.Section}:KnownProxies has \"{proxy}\", which isn't an IP address.");
            }
        }

        var networks = new List<System.Net.IPNetwork>();
        foreach (var network in settings.KnownNetworks)
        {
            if (System.Net.IPNetwork.TryParse(network.Trim(), out var parsed))
            {
                networks.Add(parsed);
            }
            else
            {
                problems.Add($"{ProxySettings.Section}:KnownNetworks has \"{network}\", which isn't a network such as 10.0.0.0/24.");
            }
        }

        if (settings.ForwardLimit is < 1 or > 10)
        {
            problems.Add($"{ProxySettings.Section}:ForwardLimit must be from 1 to 10, not {settings.ForwardLimit.ToString(CultureInfo.InvariantCulture)}.");
        }

        if (problems.Count > 0)
        {
            throw new InvalidOperationException(string.Join(" ", problems));
        }

        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            options.ForwardLimit = settings.ForwardLimit;
            options.KnownProxies.Clear();
            options.KnownIPNetworks.Clear();
            foreach (var proxy in proxies)
            {
                options.KnownProxies.Add(proxy);

                // A proxy's IPv4 address may reach a dual-stack server as an IPv4-mapped IPv6 address.
                if (proxy.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                {
                    options.KnownProxies.Add(proxy.MapToIPv6());
                }
            }

            foreach (var network in networks)
            {
                options.KnownIPNetworks.Add(network);
            }
        });
        return services;
    }

    /// <summary>Whether any proxy is listed.</summary>
    public static bool IsConfigured(IConfiguration configuration) => Read(configuration) is { } settings && (settings.KnownProxies.Length > 0 || settings.KnownNetworks.Length > 0);

    /// <summary>First in the pipeline, so everything after it sees what the proxy saw. Nothing when no proxy is listed.</summary>
    public static IApplicationBuilder UseVitalsForwardedHeaders(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);
        return IsConfigured(app.Configuration) ? app.UseForwardedHeaders() : app;
    }

    private static ProxySettings Read(IConfiguration configuration) =>
        configuration.GetSection(ProxySettings.Section).Get<ProxySettings>() ?? new ProxySettings();
}
~~~~

In `src/Vitals.Api/Program.cs`, replace:

~~~~csharp
builder.Services.AddVitalsRequestLimits();
builder.Services.AddVitalsSpa();
~~~~

with:

~~~~csharp
builder.Services.AddVitalsRequestLimits();
builder.Services.AddVitalsProxies(builder.Configuration);
builder.Services.AddVitalsSpa();
~~~~

In `src/Vitals.Api/Program.cs`, replace:

~~~~csharp
app.UseVitalsSecurityHeaders();
~~~~

with:

~~~~csharp
// The proxies' forwarded headers come first, so everything after sees the scheme and client address they saw.
app.UseVitalsForwardedHeaders();
app.UseVitalsSecurityHeaders();
~~~~

- [ ] **Step 4: Run the tests and see them pass**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\(" | sort -u
dotnet test Vitals.slnx --no-build 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+" | sort
~~~~

Expected:

~~~~text
    0 Error(s)
    0 Warning(s)
Passed!  - Failed:     0, Passed:    99, Skipped:     0, Total:    99
Passed!  - Failed:     0, Passed:   191, Skipped:     0, Total:   191
Passed!  - Failed:     0, Passed:   565, Skipped:     0, Total:   565
Passed!  - Failed:     0, Passed:   740, Skipped:     0, Total:   740
Passed!  - Failed:     0, Passed:   847, Skipped:     0, Total:   847
~~~~

- [ ] **Step 5: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add src/Vitals.Api/Http/ProxySetup.cs
git add tests/Vitals.Api.Tests/ForwardedHeadersTests.cs
git add src/Vitals.Api/Hosting/StartupWork.cs
git add src/Vitals.Api/Program.cs
git commit -q -F - <<'EOF'
feat(api): forwarded headers from the proxies in Proxy:KnownProxies and Proxy:KnownNetworks only, so HTTPS and client addresses are right behind a load balancer

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 12: `GET health/ready`

Decision 78. Readiness after the startup work and the first index build, 503 while stopping; the health endpoints are
never redirected to HTTPS. The test holds the server's index from outside (as another process could), so the server is
surely not ready, then lets it go. The client's types gain the endpoint.

**Files:**
- Create: `src/Vitals.Api/Hosting/ServerReadiness.cs`
- Modify: `src/Vitals.Api/Endpoints/SystemEndpoints.cs`, `src/Vitals.Api/Hosting/StartupWork.cs`, `src/Vitals.Api/Program.cs`, `src/Vitals.Api/Search/SearchIndexer.cs`
- Test: `tests/Vitals.Api.Tests/ReadinessTests.cs`, `tests/Vitals.Api.Tests/EndpointProtectionTests.cs`, `tests/Vitals.Api.Tests/HttpsTests.cs`

- [ ] **Step 1: The failing tests**

In `tests/Vitals.Api.Tests/EndpointProtectionTests.cs`, replace:

~~~~csharp
{
    private static readonly string[] AnonymousEndpoints = ["GET api/v1/health", "GET api/v1/auth/antiforgery", "POST api/v1/auth/login"];
~~~~

with:

~~~~csharp
{
    private static readonly string[] AnonymousEndpoints = ["GET api/v1/health", "GET api/v1/health/ready", "GET api/v1/auth/antiforgery", "POST api/v1/auth/login"];
~~~~

In `tests/Vitals.Api.Tests/HttpsTests.cs`, replace:

~~~~csharp
    {
        var response = await ClientFor(Host("Testing"), Plain).GetAsync("/api/v1/health?x=1");

        Assert.Equal(HttpStatusCode.TemporaryRedirect, response.StatusCode);
        Assert.Equal("https://vitals.example/api/v1/health?x=1", response.Headers.Location?.OriginalString);
    }
~~~~

with:

~~~~csharp
    {
        var response = await ClientFor(Host("Testing"), Plain).GetAsync("/api/v1/field-types?x=1");

        Assert.Equal(HttpStatusCode.TemporaryRedirect, response.StatusCode);
        Assert.Equal("https://vitals.example/api/v1/field-types?x=1", response.Headers.Location?.OriginalString);
    }

    [Theory]
    [InlineData("/api/v1/health")]
    [InlineData("/api/v1/health/ready")]
    public async Task Outside_development_a_load_balancers_probe_over_plain_http_gets_its_answer_not_a_redirect(string path)
    {
        var response = await ClientFor(Host("Testing"), Plain).GetAsync(path);

        Assert.NotEqual(HttpStatusCode.TemporaryRedirect, response.StatusCode);
        Assert.Null(response.Headers.Location);
    }
~~~~

Create `tests/Vitals.Api.Tests/ReadinessTests.cs`:

~~~~csharp
using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Vitals.Api.Contracts;
using Vitals.Api.Hosting;
using Vitals.Api.Search;
using Vitals.Api.Tests.Support;
using Vitals.Search.Index;

namespace Vitals.Api.Tests;

/// <summary>
/// GET api/v1/health/ready (the multi-server spec, 3.6): a load balancer's probe. 503 until the server's startup work
/// is done and its search index has been built or brought up to date, then 200, and 503 again while it stops; anyone
/// may ask. GET api/v1/health stays a plain "it is running".
/// </summary>
public class ReadinessTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Fact]
    public async Task A_server_is_ready_once_its_search_index_is_built_and_not_before()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}");
        try
        {
            // Another process holds the index, so this server can't build it yet.
            var holder = new SearchIndex(folder);
            Assert.Equal(IndexOpening.Opened, holder.Open());
            await using var host = factory.With(("Search:IndexPath", folder));
            var anonymous = host.CreateClient(new() { BaseAddress = ApiSession.BaseAddress });
            var indexer = host.Services.GetRequiredService<SearchIndexer>();
            Assert.False(await indexer.RunOnceAsync());

            var starting = await anonymous.GetAsync("/api/v1/health/ready");
            var alive = await anonymous.GetAsync("/api/v1/health");

            Assert.Equal(HttpStatusCode.ServiceUnavailable, starting.StatusCode);
            Assert.Equal("starting", (await starting.Content.ReadFromJsonAsync<HealthResponse>())!.Status);
            Assert.True(starting.Headers.CacheControl!.NoStore);
            Assert.Equal(HttpStatusCode.OK, alive.StatusCode);

            holder.Dispose();
            Assert.True(await indexer.RunOnceAsync());

            var ready = await anonymous.GetAsync("/api/v1/health/ready");
            Assert.Equal(HttpStatusCode.OK, ready.StatusCode);
            Assert.Equal("ready", (await ready.Content.ReadFromJsonAsync<HealthResponse>())!.Status);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void A_server_that_is_stopping_is_no_longer_ready()
    {
        var lifetime = new Lifetime();
        var readiness = new ServerReadiness(lifetime);
        Assert.False(readiness.IsReady);
        readiness.StartupDone();
        Assert.False(readiness.IsReady);
        readiness.SearchReady();
        Assert.True(readiness.IsReady);

        lifetime.Stop();

        Assert.False(readiness.IsReady);
    }

    private sealed class Lifetime : IHostApplicationLifetime
    {
        private readonly CancellationTokenSource _stopping = new();

        public CancellationToken ApplicationStarted => CancellationToken.None;

        public CancellationToken ApplicationStopping => _stopping.Token;

        public CancellationToken ApplicationStopped => CancellationToken.None;

        public void Stop() => _stopping.Cancel();

        public void StopApplication() => Stop();
    }
}
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -E " error " | sed -E "s/ \[[^]]*\]$//; s#^.*/(src|tests)/#\1/#" | sort -u | head -3
~~~~

Expected (the first compile errors):

~~~~text
tests/Vitals.Api.Tests/ReadinessTests.cs(59,29): error CS0246: The type or namespace name 'ServerReadiness' could not be found (are you missing a using directive or an assembly reference?)
~~~~

- [ ] **Step 3: Readiness, the endpoint, the indexer and the redirect**

In `src/Vitals.Api/Endpoints/SystemEndpoints.cs`, replace:

~~~~csharp
using Vitals.Api.Contracts;
using Vitals.Core.Fields;
~~~~

with:

~~~~csharp
using Vitals.Api.Contracts;
using Vitals.Api.Hosting;
using Vitals.Core.Fields;
~~~~

In `src/Vitals.Api/Endpoints/SystemEndpoints.cs`, replace:

~~~~csharp
            .WithSummary("Reports that the API is running.");
~~~~

with:

~~~~csharp
            .WithSummary("Reports that the API is running.");

        // For a load balancer's health probe: 503 until this server can take people (and again while it stops).
        api.MapGet("/health/ready", (ServerReadiness readiness, HttpResponse response) =>
            {
                response.Headers.CacheControl = "no-store";
                return readiness.IsReady
                    ? Results.Ok(new HealthResponse("ready"))
                    : Results.Json(new HealthResponse("starting"), statusCode: StatusCodes.Status503ServiceUnavailable);
            })
            .AllowAnonymous()
            .Produces<HealthResponse>()
            .Produces<HealthResponse>(StatusCodes.Status503ServiceUnavailable)
            .WithName("GetReadiness")
            .WithTags("System")
            .WithSummary("Whether this server is ready to take people: 200 once its startup work is done and its search index has been built or brought up to date, 503 (status \"starting\") before then and while it stops. For a load balancer's health probe.");
~~~~

Create `src/Vitals.Api/Hosting/ServerReadiness.cs`:

~~~~csharp
namespace Vitals.Api.Hosting;

/// <summary>
/// Whether this server is ready for a load balancer to send it people (the multi-server spec, 3.6): its startup work is
/// done (migrations and seeding, under the startup lock) and its search index has been built or brought up to date at
/// least once; and it isn't stopping, so a load balancer drains it first. <c>GET api/v1/health/ready</c> answers from it.
/// </summary>
public sealed class ServerReadiness(IHostApplicationLifetime lifetime)
{
    private volatile bool _startupDone;
    private volatile bool _searchReady;

    public bool IsReady => _startupDone && _searchReady && !lifetime.ApplicationStopping.IsCancellationRequested;

    /// <summary>Migrations and seeding are done.</summary>
    public void StartupDone() => _startupDone = true;

    /// <summary>This server's search index has been built, or brought up to date, once.</summary>
    public void SearchReady() => _searchReady = true;
}
~~~~

In `src/Vitals.Api/Hosting/StartupWork.cs`, replace:

~~~~csharp
        await SecretKeySetup.WarnAboutUnreadableValuesAsync(services, logger);
    }
~~~~

with:

~~~~csharp
        await SecretKeySetup.WarnAboutUnreadableValuesAsync(services, logger);
        app.Services.GetRequiredService<ServerReadiness>().StartupDone();
    }
~~~~

In `src/Vitals.Api/Program.cs`, replace:

~~~~csharp
builder.Services.AddScoped<UserAdministration>();
builder.Services.AddSingleton<IExportRenderer, ExportRenderer>();
~~~~

with:

~~~~csharp
builder.Services.AddScoped<UserAdministration>();
builder.Services.AddSingleton<ServerReadiness>();
builder.Services.AddSingleton<IExportRenderer, ExportRenderer>();
~~~~

In `src/Vitals.Api/Program.cs`, replace:

~~~~csharp
    app.UseHsts();
    app.UseHttpsRedirection();
}
~~~~

with:

~~~~csharp
    app.UseHsts();

    // A load balancer's probe over plain HTTP gets the server's state, never a redirect it would count as down.
    app.UseWhen(context => !context.Request.Path.StartsWithSegments("/api/v1/health"), branch => branch.UseHttpsRedirection());
}
~~~~

In `src/Vitals.Api/Search/SearchIndexer.cs`, replace:

~~~~csharp
using Microsoft.Extensions.Options;
using Vitals.Core.Search;
~~~~

with:

~~~~csharp
using Microsoft.Extensions.Options;
using Vitals.Api.Hosting;
using Vitals.Core.Search;
~~~~

In `src/Vitals.Api/Search/SearchIndexer.cs`, replace:

~~~~csharp
    IOptions<SearchOptions> options,
    TimeProvider clock,
~~~~

with:

~~~~csharp
    IOptions<SearchOptions> options,
    ServerReadiness readiness,
    TimeProvider clock,
~~~~

In `src/Vitals.Api/Search/SearchIndexer.cs`, replace:

~~~~csharp
                index.Rebuilding = false;
            }

            var now = clock.GetUtcNow().UtcDateTime;
~~~~

with:

~~~~csharp
                index.Rebuilding = false;
            }

            // Built or brought up to date once: this server can take people (GET health/ready).
            readiness.SearchReady();

            var now = clock.GetUtcNow().UtcDateTime;
~~~~

- [ ] **Step 4: Run the tests, regenerate the client's types and see them pass**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\(" | sort -u
dotnet test Vitals.slnx --no-build 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+" | sort
(cd client && npm run generate:api > /dev/null && git diff --stat -- src/app/api/schema.d.ts | tail -1 && npm run check:api 2>&1 | tail -1)
~~~~

Expected:

~~~~text
    0 Error(s)
    0 Warning(s)
Passed!  - Failed:     0, Passed:    99, Skipped:     0, Total:    99
Passed!  - Failed:     0, Passed:   191, Skipped:     0, Total:   191
Passed!  - Failed:     0, Passed:   565, Skipped:     0, Total:   565
Passed!  - Failed:     0, Passed:   740, Skipped:     0, Total:   740
Passed!  - Failed:     0, Passed:   851, Skipped:     0, Total:   851
 1 file changed, 46 insertions(+)
src/app/api/schema.d.ts matches the API.
~~~~

- [ ] **Step 5: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add client/src/app/api/schema.d.ts
git add src/Vitals.Api/Hosting/ServerReadiness.cs
git add tests/Vitals.Api.Tests/ReadinessTests.cs
git add src/Vitals.Api/Endpoints/SystemEndpoints.cs
git add src/Vitals.Api/Hosting/StartupWork.cs
git add src/Vitals.Api/Program.cs
git add src/Vitals.Api/Search/SearchIndexer.cs
git add tests/Vitals.Api.Tests/EndpointProtectionTests.cs
git add tests/Vitals.Api.Tests/HttpsTests.cs
git commit -q -F - <<'EOF'
feat(api): GET health/ready for load balancers: 503 until startup work is done and the search index is built, and while the server stops; client types regenerated

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 13: Two servers on one database

Decision 79. The end-to-end proof: a sign-in on one server is good on the other (their changes too, with the same
antiforgery token), a file uploaded on one downloads from the other, a bulk export asked for on one runs exactly once
(attempt 1, each system's `Export` event once) and downloads from the other, and one whose server dies is taken over,
finished and downloaded from the other, while the first server, back to life, discards what it made. No code changes:
this task only adds tests, which pass at once.

**Files:**
- Test: `tests/Vitals.Api.Tests/MultiServerTests.cs`

- [ ] **Step 1: The tests**

Create `tests/Vitals.Api.Tests/MultiServerTests.cs`:

~~~~csharp
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Api.Auth;
using Vitals.Api.Exports;
using Vitals.Api.Hosting;
using Vitals.Api.Tests.Support;
using Vitals.Core.Export;
using Vitals.Data;
using Vitals.Data.Entities;
using Vitals.Export;

namespace Vitals.Api.Tests;

/// <summary>
/// Two servers on one database (the multi-server spec, 6): someone signed in on one is signed in on the other, a file
/// uploaded on one downloads from the other, and a bulk export asked for on one runs once, on whichever server takes
/// it, and downloads from the other, even when the server running it stops halfway.
/// </summary>
public sealed class MultiServerTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>, IDisposable
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, 0x49, 0x48, 0x44, 0x52];

    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}");

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    /// <summary>A server on the shared database, with the keys in the database as every real server has them.</summary>
    private WebApplicationFactory<Program> Server(Action<IServiceCollection>? services = null) =>
        factory.With(
                ("ConnectionStrings:Vitals", $"Data Source={Path.Combine(_folder, "vitals.db")};Pooling=False"),
                (DataProtectionSetup.DatabaseKeysInTestsKey, "true"),
                ("Storage:BulkExportsPath", Path.Combine(_folder, $"bulk-{Guid.CreateVersion7():N}")))
            .WithWebHostBuilder(builder => builder.ConfigureTestServices(services ?? (_ => { })));

    /// <summary>The same browser, sent to the other server by the load balancer: the same cookies.</summary>
    private static ApiSession SameBrowser(ApiSession session, WebApplicationFactory<Program> server)
    {
        var other = new ApiSession(server);
        other.Cookies.Add(session.Cookies.GetAllCookies());
        return other;
    }

    private static async Task<JsonObject> FinishedAsync(ApiSession session, Guid id)
    {
        for (var tries = 0; tries < 600; tries++)
        {
            var job = (await session.Client.GetFromJsonAsync<JsonObject>($"/api/v1/exports/bulk/{id}"))!;
            if (job["state"]!.GetValue<string>() is not ("waiting" or "running"))
            {
                return job;
            }

            await Task.Delay(100);
        }

        throw new TimeoutException("The bulk export didn't finish in a minute.");
    }

    private static async Task<T> InScopeAsync<T>(WebApplicationFactory<Program> host, Func<IServiceProvider, Task<T>> work)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await work(scope.ServiceProvider);
    }

    [Fact]
    public async Task Someone_signed_in_on_one_server_is_signed_in_on_the_other_and_their_changes_are_accepted_there()
    {
        await using var first = Server();
        await using var second = Server();
        var templates = await first.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(first, Roles.Editor);

        var onSecond = SameBrowser(editor, second);
        var me = await onSecond.Client.GetAsync("/api/v1/me");
        var created = await onSecond.Client.PostAsJsonAsync("/api/v1/systems", RecordApi.NewSystem(templates.System, "Harbor HR"));

        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal("Harbor HR", (await editor.Client.GetFromJsonAsync<JsonObject>($"/api/v1/systems/{(await created.JsonAsync()).Id()}"))!["name"]!.GetValue<string>());
    }

    [Fact]
    public async Task A_file_uploaded_on_one_server_downloads_from_the_other()
    {
        await using var first = Server();
        await using var second = Server();
        var templates = await first.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(first, Roles.Editor);
        var system = await editor.CreateSystemAsync(templates.System, "Harbor HR");
        var file = new ByteArrayContent(Png);
        file.Headers.ContentType = MediaTypeHeaderValue.Parse("image/png");

        var uploaded = await (await editor.Client.PostAsync($"/api/v1/records/{system.Id()}/attachments", new MultipartFormDataContent { { file, "file", "diagram.png" } })).JsonAsync();
        var download = await SameBrowser(editor, second).Client.GetAsync($"/api/v1/attachments/{uploaded.Id()}");

        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal(Png, await download.Content.ReadAsByteArrayAsync());
    }

    [Fact]
    public async Task A_bulk_export_asked_for_on_one_server_runs_once_and_downloads_from_the_other()
    {
        await using var first = Server();
        await using var second = Server();
        var templates = await first.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(first, Roles.Editor);
        Guid[] systems = [(await editor.CreateSystemAsync(templates.System, "Harbor HR")).Id(), (await editor.CreateSystemAsync(templates.System, "Keystone Access")).Id()];
        var reader = await ApiSession.WithRoleAsync(first, Roles.Reader);

        var id = (await (await reader.Client.PostAsJsonAsync("/api/v1/exports/bulk", new { format = "json", systemIds = systems })).JsonAsync()).Id();
        var onSecond = SameBrowser(reader, second);
        var ready = await FinishedAsync(onSecond, id);
        var download = await onSecond.Client.GetAsync($"/api/v1/exports/bulk/{id}/file");

        Assert.Equal(("ready", 2), (ready["state"]!.GetValue<string>(), ready["systemFiles"]!.GetValue<int>()));
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal(ready["sizeBytes"]!.GetValue<long>(), (await download.Content.ReadAsByteArrayAsync()).LongLength);
        var (attempt, exports) = await InScopeAsync(first, async s =>
        {
            var db = s.GetRequiredService<VitalsDbContext>();
            var job = await db.BulkExportJobs.SingleAsync(j => j.Id == id);
            var audited = await db.AuditEvents.CountAsync(e => e.EntityType == "System" && e.Action == AuditAction.Export && e.Changes.Contains(id.ToString()));
            return (job.Attempt, audited);
        });
        Assert.Equal((1, 2), (attempt, exports));
    }

    [Fact]
    public async Task A_bulk_export_whose_server_stops_halfway_is_taken_over_by_another_and_downloads_from_it()
    {
        var gate = new GateRenderer();
        await using var first = Server(services => services.AddSingleton<IExportRenderer>(gate));
        await using var second = Server();
        var templates = await first.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(first, Roles.Editor);
        Guid[] systems = [(await editor.CreateSystemAsync(templates.System, "Harbor HR")).Id(), (await editor.CreateSystemAsync(templates.System, "Keystone Access")).Id()];
        var reader = await ApiSession.WithRoleAsync(first, Roles.Reader);
        var id = (await (await reader.Client.PostAsJsonAsync("/api/v1/exports/bulk", new { format = "md", systemIds = systems })).JsonAsync()).Id();
        var onSecond = SameBrowser(reader, second);
        JsonObject ready;
        try
        {
            await gate.Entered.WaitAsync(TimeSpan.FromSeconds(30));

            // The first server stops answering: its lease runs out, as when it dies (it renews only every 30 seconds).
            await InScopeAsync(first, s => s.GetRequiredService<VitalsDbContext>().BulkExportJobs.Where(j => j.Id == id)
                .ExecuteUpdateAsync(u => u.SetProperty(j => j.LeaseUntil, DateTime.UtcNow.AddSeconds(-1))));
            await second.Services.GetRequiredService<BulkExportWorker>().RunOnceAsync();
            ready = await FinishedAsync(onSecond, id);
        }
        catch
        {
            gate.Open();
            throw;
        }

        Assert.Equal(("ready", 2), (ready["state"]!.GetValue<string>(), ready["systemFiles"]!.GetValue<int>()));
        var download = await onSecond.Client.GetAsync($"/api/v1/exports/bulk/{id}/file");
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal(ready["sizeBytes"]!.GetValue<long>(), (await download.Content.ReadAsByteArrayAsync()).LongLength);

        // The first server comes back to life: it finds the job taken over, discards what it made and changes nothing.
        gate.Open();
        var worker = first.Services.GetRequiredService<BulkExportWorker>();
        for (var tries = 0; tries < 200 && worker.Current is not null; tries++)
        {
            await Task.Delay(50);
        }

        var job = (await InScopeAsync(second, s => s.GetRequiredService<BulkExportQueue>().FindAsync(id)))!;
        Assert.Null(worker.Current);
        Assert.Equal(2, job.Attempt);
        Assert.Contains(job.State, new[] { BulkExportState.Ready, BulkExportState.Removed });
        Assert.False(File.Exists(first.Services.GetRequiredService<BulkExportFiles>().PathOf(id)));
        Assert.Equal(0, await InScopeAsync(second, s => s.GetRequiredService<VitalsDbContext>().BulkExportChunks.CountAsync(c => c.JobId == id && c.Attempt == 1)));
    }

    /// <summary>Holds every system's file until the test opens it, so a job is surely running.</summary>
    private sealed class GateRenderer : IExportRenderer
    {
        private readonly TaskCompletionSource _open = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly SemaphoreSlim _entered = new(0);

        public Task Entered => _entered.WaitAsync();

        public void Open() => _open.TrySetResult();

        public RenderedExport Render(ExportBundle bundle, ExportTheme theme)
        {
            _entered.Release();
            _open.Task.Wait();
            return new ExportRenderer().Render(bundle, theme);
        }
    }
}
~~~~

- [ ] **Step 2: Run them and see them pass**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\(" | sort -u
dotnet test Vitals.slnx --no-build 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+" | sort
~~~~

Expected:

~~~~text
    0 Error(s)
    0 Warning(s)
Passed!  - Failed:     0, Passed:    99, Skipped:     0, Total:    99
Passed!  - Failed:     0, Passed:   191, Skipped:     0, Total:   191
Passed!  - Failed:     0, Passed:   565, Skipped:     0, Total:   565
Passed!  - Failed:     0, Passed:   740, Skipped:     0, Total:   740
Passed!  - Failed:     0, Passed:   855, Skipped:     0, Total:   855
~~~~

- [ ] **Step 3: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add tests/Vitals.Api.Tests/MultiServerTests.cs
git commit -q -F - <<'EOF'
test(api): two servers on one database: a sign-in, a file and a bulk export made on one are good on the other, and a bulk export whose server stops is taken over

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 14: The README and the design log

The README gets "Two or more servers" (3.7), the new settings and the deployment notes changed by both plans; the design
log gets the decisions of both plans (65 to 80) and what was accepted for now.

**Files:**
- Modify: `README.md`, `docs/design-log.md`

- [ ] **Step 1: The README and the design log**

In `README.md`, replace:

~~~~markdown
The extension must be allowed (`Storage:AllowedExtensions`) and the content must match it: a PNG must really be a PNG. SVG and HTML are never allowed, and neither are `docx`, `xlsx`, `pptx` and `vsdx` files that contain a macro project (`vbaProject.bin`). The legacy `doc`, `xls` and `ppt` formats can carry macros too and are not in the default list; if an administrator allows them, only their signature is checked, so allow them only if that is acceptable. The content type always comes from the extension. Downloads are sent with `X-Content-Type-Options: nosniff` and a Content-Security-Policy that runs nothing; PNG, JPEG, GIF and WebP images are shown inline and everything else downloads. An attachment that the record still uses cannot be deleted, and archived records keep their attachments readable but take no changes. `GET attachments/limits` gives any reader the size limit and the allowed extensions, so the app refuses a file of the wrong type or size before sending it.
~~~~

with:

~~~~markdown
The extension must be allowed (`Storage:AllowedExtensions`) and the content must match it: a PNG must really be a PNG. SVG and HTML are never allowed, and neither are `docx`, `xlsx`, `pptx` and `vsdx` files that contain a macro project (`vbaProject.bin`). The legacy `doc`, `xls` and `ppt` formats can carry macros too and are not in the default list; if an administrator allows them, only their signature is checked, so allow them only if that is acceptable. The content type always comes from the extension. Downloads are sent with `X-Content-Type-Options: nosniff` and a Content-Security-Policy that runs nothing; PNG, JPEG, GIF and WebP images are shown inline and everything else downloads. An attachment that the record still uses cannot be deleted, and archived records keep their attachments readable but take no changes. Files are kept in the database (in 4 MB chunks), so every server reads the same ones; an attachment whose file couldn't be moved there from the folder it was kept in before (see "Two or more servers") is listed with `available: false` and shows as "File unavailable" until an editor uploads it again. `GET attachments/limits` gives any reader the size limit and the allowed extensions, so the app refuses a file of the wrong type or size before sending it.
~~~~

In `README.md`, replace:

~~~~markdown
Anyone can export several systems at once: tick them on the Systems list (or filter it and "Select all N matching these filters", up to 1,000) and choose "Export N systems". Administrators can also export every system with Bulk export (archived systems only when asked for). Either way it is one `.zip` with a file for each system in the chosen format (with its components and knowledge entries), `vitals-export.json` (each system's `vitals.export/v1` envelope, in a list) and `README.txt` (what is inside and which systems; a chosen system deleted meanwhile is named there). Attachments and sensitive fields are always left out. Bulk exports run in the background, one at a time for everyone, in the order they were asked for: each person has one waiting or running at a time, sees its place in line, and only they can see or download it. The finished file waits in `Storage:BulkExportsPath` until it is downloaded once or a day has passed. Asking, downloading and each system exported are in the audit log (`BulkExport`, and each system's `Export`).
~~~~

with:

~~~~markdown
Anyone can export several systems at once: tick them on the Systems list (or filter it and "Select all N matching these filters", up to 1,000) and choose "Export N systems". Administrators can also export every system with Bulk export (archived systems only when asked for). Either way it is one `.zip` with a file for each system in the chosen format (with its components and knowledge entries), `vitals-export.json` (each system's `vitals.export/v1` envelope, in a list) and `README.txt` (what is inside and which systems; a chosen system deleted meanwhile is named there). Attachments and sensitive fields are always left out. Bulk exports run in the background, one at a time for everyone (whichever server runs them), in the order they were asked for: each person has one waiting or running at a time, sees its place in line, and only they can see or download it. The finished file waits in the database until it is downloaded once or a day has passed; any server sends it. Asking, downloading and each system exported are in the audit log (`BulkExport`, and each system's `Export`).
~~~~

In `README.md`, replace:

~~~~markdown
The end-to-end tests start the API on port 5180 and the dev server on 4200, so those need to be free: stop your own `dotnet run` first, or give the run other ports (`VITALS_E2E_API_PORT=5380 VITALS_E2E_WEB_PORT=4400 npm run e2e`). They never touch your database, attachments, user-secrets or `~/.aspnet`: `e2e/start-vitals.mjs` gives the run a new temporary folder with its own SQLite database, attachments and bulk exports folders, secret key and home folder, and removes it afterwards. The browser goes where Playwright keeps browsers (`PLAYWRIGHT_BROWSERS_PATH`, or its default cache folder).
~~~~

with:

~~~~markdown
The end-to-end tests start the API on port 5180 and the dev server on 4200, so those need to be free: stop your own `dotnet run` first, or give the run other ports (`VITALS_E2E_API_PORT=5380 VITALS_E2E_WEB_PORT=4400 npm run e2e`). They never touch your database, attachments, user-secrets or `~/.aspnet`: `e2e/start-vitals.mjs` gives the run a new temporary folder with its own SQLite database (attachments included), bulk exports folder, secret key and home folder, and removes it afterwards. The browser goes where Playwright keeps browsers (`PLAYWRIGHT_BROWSERS_PATH`, or its default cache folder).
~~~~

In `README.md`, replace:

~~~~markdown
| `Secrets:ActiveKeyId` | Development: created with the key | The key new values are encrypted with. Values written with other configured keys stay readable. |
| `Storage:AttachmentsPath` | `App_Data/attachments` | The folder attachments are stored in, under generated names. A relative path is relative to the API project folder. |
| `Storage:BulkExportsPath` | `App_Data/bulk-exports` | The folder a bulk export's `.zip` waits in until it is downloaded or a day has passed. It must be a folder of its own: startup stops when it is, holds or is held by the attachments folder, when it holds VITALS itself or is inside the folder VITALS serves its pages from, or when it holds a file that isn't a bulk export's (hidden and system files such as `.DS_Store` and `Thumbs.db`, and subfolders, don't count). A relative path is relative to the API project folder. |
| `Storage:MaxBulkExportBytes` | `1073741824` (1 GB) | The largest a bulk export's `.zip` may grow: one that passes it stops and says so ("Export fewer systems at a time"). At most 64 GB. |
~~~~

with:

~~~~markdown
| `Secrets:ActiveKeyId` | Development: created with the key | The key new values are encrypted with. Values written with other configured keys stay readable. |
| `Storage:AttachmentsPath` | `App_Data/attachments` | The folder attachments were kept in before they moved into the database: read once, by the move of its files into the database, and never written or deleted. Startup doesn't need it. A relative path is relative to the API project folder. |
| `DataProtection:CertificateThumbprint` | (none) | A certificate in the CurrentUser or LocalMachine personal store, with its private key, that encrypts the data-protection keys (behind sign-in cookies and antiforgery tokens) in the database. Without it, or `CertificatePath`, the keys are kept unencrypted and the API warns at startup outside Development. |
| `DataProtection:CertificatePath`, `DataProtection:CertificatePassword` | (none) | The same from a PFX file and its password (set the password as an environment variable or in a secret store). Not with `CertificateThumbprint`. |
| `Proxy:KnownProxies`, `Proxy:KnownNetworks` | (none) | The load balancers or proxies in front of VITALS, by IP address (`Proxy__KnownProxies__0=10.0.0.5`) or network (`Proxy__KnownNetworks__0=10.0.0.0/24`): their `X-Forwarded-For` and `X-Forwarded-Proto` are believed, nobody else's. With none listed the headers are ignored. A value that isn't an address or a network stops startup. |
| `Proxy:ForwardLimit` | `1` | How many proxies in a row may have added to the forwarded headers (1 to 10), when one sits in front of another. |
| `Startup:LockTimeoutSeconds` | `300` | SQL Server: how long a server waits for another to finish migrating and seeding before it stops (1 to 3,600). |
| `Storage:BulkExportsPath` | `App_Data/bulk-exports` | This server's folder where a bulk export's `.zip` is made before it goes into the database. It must be a folder of its own: startup stops when it is, holds or is held by the attachments folder, when it holds VITALS itself or is inside the folder VITALS serves its pages from, or when it holds a file that isn't a bulk export's (hidden and system files such as `.DS_Store` and `Thumbs.db`, and subfolders, don't count). A relative path is relative to the API project folder. |
| `Storage:MaxBulkExportBytes` | `1073741824` (1 GB) | The largest a bulk export's `.zip` may grow: one that passes it stops and says so ("Export fewer systems at a time"). At most 64 GB. |
~~~~

In `README.md`, replace:

~~~~markdown
- Never deploy the Development environment. It has an administrator password committed to the repository, cookies that are not HTTPS-only and the developer exception page.
- Outside Development the API must see HTTPS: serve it directly over HTTPS or run it in-process in IIS. Sign-in and every change need it, and the API logs a warning at startup when it is not listening on an HTTPS address. A proxy that terminates TLS does not work yet, because forwarded headers are not supported.
- Keep at least two active administrators. A lockout ends by itself after 15 minutes, but anyone who knows the user name can keep a single administrator locked out with five wrong guesses every 15 minutes. With two administrators, the other one can reset the password and clear the lockout.
- Persist the ASP.NET Core data protection keys (for example in a shared folder or in the database). Without that, every restart, and every second instance, signs everyone out and invalidates antiforgery tokens.
- SQLite: if a process is killed in the middle of a migration, a leftover row in the `__EFMigrationsLock` table can stop the next start. Delete that row.
- Set the secret key as environment variables or in a secret store, never in a file in the repository. Make a key with `openssl rand -base64 32`, then set `Secrets__ActiveKeyId=k1` and `Secrets__Keys__k1=<the key>`. Back the key up with the database backups: secret values cannot be read without it.
- Set `Storage:AttachmentsPath` to an absolute folder outside the application folder, so a redeployment that replaces the application folder cannot delete the attachments, and outside any folder a web server publishes. The API creates the folder if needed and does not start when it cannot write there. Back it up with the database: the database holds each file's name and hash, the folder holds its content. Watch its free space: nothing limits how much the editors upload in total.
- Set `Storage:BulkExportsPath` to an absolute folder of its own outside the application folder, with room for a bulk export of every system (one with less than 256 MB free fails at once). Bulk exports are kept in memory by the one instance VITALS runs as and run one at a time: a restart forgets them, waiting ones too (a finished file is then swept a day later), and a second instance would not see the first one's. At most 20 wait at once; more are refused until the line moves. A bulk export's file is removed once a download of it has been sent in full; a proxy that buffers responses can make a failed download look sent, so start another if that happens.
- Set `Search:IndexPath` on each server to an absolute folder of its own on that server's local disk (not a network share: Lucene's locking and file handling need a local file system), outside the application folder and outside any folder a web server publishes (the index holds the text of every record and attachment). The API creates it readable by its own account only (where the system has such permissions; on Windows set the folder's permissions), and the index's files follow the account's default permissions (`umask`), so run VITALS under an account of its own. The index is made from the database: there is no need to back it up, and deleting it (with VITALS stopped) makes the server rebuild it. Search is ready for several servers; the bulk export queue, the data-protection keys, the attachments folder and the rate limits are still each server's own (a separate deployment task).
- The change feed (`SearchChanges`) keeps a week of changes; a server whose index is further behind than that rebuilds it when it starts.
- Behind IIS, raise the request filtering limit (`maxAllowedContentLength` in `web.config`, 30 MB by default) to at least `Storage:MaxAttachmentBytes` plus 64 KB, or larger uploads are refused before they reach VITALS.
- The framework buffers an upload larger than 64 KB in a temporary file (in `ASPNETCORE_TEMP` if set, otherwise the system temporary folder) until the request ends, and VITALS then stores it, so each upload briefly needs about twice its size in free space. On Linux, point `ASPNETCORE_TEMP` at a folder on a disk, not on a RAM-backed `tmpfs` (`/tmp` often is one), or large uploads use memory. Watch the free space of both folders: there is no total quota.
- To rotate the key, add a new one (`Secrets__Keys__k2`) and make it the active one (`Secrets__ActiveKeyId=k2`). New values use the new key; values stored before stay readable while the old key is configured, and the API warns at startup about stored values whose key is missing. Re-encrypting old values with the new key is not available yet, so keep old keys. Revealing a value whose key is no longer configured (or whose stored bytes were changed) answers 409; the reason is in the API's log. Key ids ignore case: `K1` and `k1` are the same key.
~~~~

with:

~~~~markdown
- Never deploy the Development environment. It has an administrator password committed to the repository, cookies that are not HTTPS-only and the developer exception page.
- Outside Development the API must see HTTPS: serve it directly over HTTPS, run it in-process in IIS, or put it behind a proxy or load balancer that terminates TLS and list that proxy in `Proxy:KnownProxies` or `Proxy:KnownNetworks`. Sign-in and every change need it, and the API logs a warning at startup when it is not listening on an HTTPS address and no proxy is listed. Never set `ASPNETCORE_FORWARDEDHEADERS_ENABLED`: it believes forwarded headers from anyone.
- Keep at least two active administrators. A lockout ends by itself after 15 minutes, but anyone who knows the user name can keep a single administrator locked out with five wrong guesses every 15 minutes. With two administrators, the other one can reset the password and clear the lockout.
- The data-protection keys behind sign-in cookies and antiforgery tokens are kept in the database (`DataProtectionKeys`), so a restart signs nobody out and every server reads every cookie. Encrypt them with a certificate (`DataProtection:CertificateThumbprint`, or `CertificatePath` and `CertificatePassword`): without one, anyone who can read the database or a backup of it could sign in as anyone, and the API warns at startup. Keep the certificate (and a copy of it) as long as keys it encrypted are in use; a new certificate can't read keys encrypted with the old one, which signs everyone out once. Upgrading to this version signs everyone out once: the keys used to be each server's own, under each server's install folder as the application's name.
- SQLite: if a process is killed in the middle of a migration, a leftover row in the `__EFMigrationsLock` table can stop the next start. Delete that row.
- Set the secret key as environment variables or in a secret store, never in a file in the repository. Make a key with `openssl rand -base64 32`, then set `Secrets__ActiveKeyId=k1` and `Secrets__Keys__k1=<the key>`. Back the key up with the database backups: secret values cannot be read without it.
- Attachments, the export theme's logo and finished bulk exports are kept in the database, so back up the database: it holds all of them (and the data-protection keys). It grows with them: watch its size, as nothing limits how much the editors upload in total, and a bulk export of up to `Storage:MaxBulkExportBytes` (1 GB) waits there for a day. SQLite's file doesn't shrink after files are deleted until it is vacuumed (`VACUUM`, with VITALS stopped).
- Set `Storage:BulkExportsPath` on each server to an absolute folder of its own outside the application folder, with room for a bulk export of every system (one with less than 256 MB free fails at once): the `.zip` is made there, then stored in the database. Bulk exports are kept in the database and run one at a time across all servers; a restart forgets nothing, and a job whose server stops is started again from the beginning by another server once its lease runs out (two minutes), or at once when the server stopped cleanly (a job taken over three times after its server died stops, as one whose files can't be made does). At most 20 wait at once; more are refused until the line moves. A bulk export's file is removed once a download of it has been sent in full; a proxy that buffers responses can make a failed download look sent, so start another if that happens.
- Set `Search:IndexPath` on each server to an absolute folder of its own on that server's local disk (not a network share: Lucene's locking and file handling need a local file system), outside the application folder and outside any folder a web server publishes (the index holds the text of every record and attachment). The API creates it readable by its own account only (where the system has such permissions; on Windows set the folder's permissions), and the index's files follow the account's default permissions (`umask`), so run VITALS under an account of its own. The index is made from the database: there is no need to back it up, and deleting it (with VITALS stopped) makes the server rebuild it. Each server keeps its own index; see "Two or more servers".
- The change feed (`SearchChanges`) keeps a week of changes; a server whose index is further behind than that rebuilds it when it starts.
- Behind IIS, raise the request filtering limit (`maxAllowedContentLength` in `web.config`, 30 MB by default) to at least `Storage:MaxAttachmentBytes` plus 64 KB, or larger uploads are refused before they reach VITALS.
- The framework buffers an upload larger than 64 KB in a temporary file (in `ASPNETCORE_TEMP` if set, otherwise the system temporary folder) until the request ends, and VITALS then stores it, so each upload briefly needs about twice its size in free space. On Linux, point `ASPNETCORE_TEMP` at a folder on a disk, not on a RAM-backed `tmpfs` (`/tmp` often is one), or large uploads use memory. Watch the free space of both folders: there is no total quota.
- To rotate the key, add a new one (`Secrets__Keys__k2`) and make it the active one (`Secrets__ActiveKeyId=k2`). New values use the new key; values stored before stay readable while the old key is configured, and the API warns at startup about stored values whose key is missing. Re-encrypting old values with the new key is not available yet, so keep old keys. Revealing a value whose key is no longer configured (or whose stored bytes were changed) answers 409; the reason is in the API's log. Key ids ignore case: `K1` and `k1` are the same key.

## Two or more servers

VITALS can run on two or more servers behind a load balancer, sharing one SQL Server database (2016 or later). SQLite can't be shared between servers: with SQLite, run one server.

- **Every server the same:** the same connection string, the same secret key (`Secrets__ActiveKeyId`, `Secrets__Keys__…`), the same `Proxy` settings, the same `DataProtection` settings (the same certificate on each), and the same version of VITALS. Keep their clocks in sync (NTP): bulk export leases compare times written by different servers.
- **The load balancer:** point its health probe at `/api/v1/health/ready`. It answers 503 until the server has migrated and seeded the database and built or brought up to date its search index, then 200, and 503 again while the server stops (only for a moment: let the load balancer drain a server before stopping it); `/api/v1/health` only says the process is running. Both answer over plain HTTP too, never redirecting to HTTPS. No sticky sessions are needed: any server reads any sign-in cookie, file and bulk export. List the load balancer in `Proxy:KnownProxies` or `Proxy:KnownNetworks` (see "Deployment notes"), or every signed-out request seems to come from the load balancer's address, and they share one rate limit.
- **Starting:** servers can start together. On SQL Server only one at a time migrates and seeds the database (an application lock, `VITALS:Startup`); the others wait up to `Startup:LockTimeoutSeconds` (300) and then find the work done. A server that waits longer stops, saying so: start it again.
- **What stays on each server:** the search index (`Search:IndexPath`, on the server's own disk; each server builds it from the database and follows the database's changes every second) and the folder where bulk exports are made (`Storage:BulkExportsPath`).
- **Rate limits count per server:** with two servers a person can make up to twice `Api:Limits:UnsafeRequestsPerWindow` changes and `Api:Limits:SearchRequestsPerWindow` searches in a window. To keep the limits, divide them by the number of servers (`Api__Limits__UnsafeRequestsPerWindow=60` and `Api__Limits__SearchRequestsPerWindow=150` for two).
- **Moving existing attachments:** attachments used to be files in `Storage:AttachmentsPath`. After the upgrade, the first server that has that folder (with files in it) copies each one into the database in the background, checks its size and SHA-256 against what was recorded when it was uploaded, and logs when it has finished. Until then a file not moved yet is read from the folder. A file that is missing or has changed is logged, left where it is and shows as "File unavailable" until an editor uploads it again. VITALS never deletes the folder or its files: once the log says the move has finished and the attachments have been checked, keep a copy and remove the folder. Upgrade one server first (the one with the folder), let the move finish, then add the others; a server without the folder leaves the move to one that has it.
- **Backups:** the database now holds the attachments, the data-protection keys and bulk exports waiting to be downloaded, besides everything else; back it up as before, and the secret key with it.
~~~~

In `docs/design-log.md`, replace:

~~~~markdown
- Each server trims the feed hourly without coordinating with the others; the batches keep that cheap.

~~~~

with:

~~~~markdown
- Each server trims the feed hourly without coordinating with the others; the batches keep that cheap.

## 2026-10-07: Running on two or more servers

**Data-protection keys are in the database, under one application name.** ASP.NET Core's EF Core key store (`Microsoft.AspNetCore.DataProtection.EntityFrameworkCore` 10.0.12, MIT, pinned) keeps them in `DataProtectionKeys`, and every server uses the application name `VITALS`, so a cookie or antiforgery token one server made is read by every other. A certificate (`DataProtection:CertificateThumbprint`, or `CertificatePath` and `CertificatePassword`) encrypts them at rest; a setting that names no usable certificate stops startup, and without one the API warns at every start outside Development. The tests keep in-memory keys unless a test asks for database keys. Key files kept before are not imported: the application name used to be each server's install folder, so nothing they protected could be read under the shared name; everyone signs in again once after the upgrade. *Why:* the multi-server spec, 3.1; the review found that an import could keep nobody signed in, and that imported keys would have stayed unencrypted under a certificate.

**Attachments are in the database, 4 MB a chunk.** `DatabaseAttachmentStore` writes an upload a chunk at a time while counting its size and SHA-256, in one transaction (the caller's when it has one, so the sample data's upload commits or rolls back with it), and stops at the size limit; the checks after it (content signature, text for search) are as before, and a refused file's chunks are deleted. Reading returns a stream that loads one chunk at a time through the caller's context, can seek and knows its length; deleting an attachment removes its row, text and chunks in one transaction. Chunks are keyed by the file's storage name (an attachment's `StoragePath`, or a logo's id), not by the attachment, because they are written before the row exists and a logo has no row. *Why:* the multi-server spec, 3.2.

**The files kept on disk before move into the database once, on one server.** `AttachmentMove` runs in the background at every start until it has finished: on a server whose `Storage:AttachmentsPath` exists and holds files, under a lease (a counter holding when it ends, taken and renewed before each file by a conditional update; another server takes over when it runs out, and stopping gives it back), it copies each attachment and logo not in the database yet, in one transaction each, kept only when its size and SHA-256 are the recorded ones. A missing or changed file is logged and left alone, and the attachment is listed with `available: false` ("File unavailable" on the record's page) until it is uploaded again. Until the move has finished, a file not moved yet is read from disk, and search's one-off text pass leaves a file it can't find for a later start. Disk files are never deleted; the log says when the folder can go. *Why:* the multi-server spec, 3.2; the review found that a server without the folder could otherwise have marked every file missing for good.

**The bulk export line is in the database.** `BulkExportJobs` holds each job (owner, format, chosen systems, place in line, state, lease, attempt, progress, file facts), `BulkExportChunks` its finished `.zip` (4 MB a chunk, by job and attempt). Starting and taking a job each raise the line's counter row first in their transaction, which serialises them across servers (the second waits for the first to commit, under READ COMMITTED with or without row versioning) and gives a start its place in line; a unique index on the active owner is a second safety net. One waiting or running job a person (409), twenty waiting (503), the request's audit event and the replacing of the person's waiting file all commit together. A worker on each server takes the oldest job (or one whose lease ran out) only while no job holds a live lease, so one runs at a time; it renews its two-minute lease every 30 seconds, and each take raises the job's attempt, so only the holder can record progress, fail it, store its file or finish it. A server that stops cleanly puts its job back at the front of the line; one that dies is taken over when its lease runs out, and the job starts again from the beginning (its systems' `Export` events are recorded again); a job taken over three times after its server died fails, but a rolling restart never fails one. Failing or giving back a job only touches its file when that attempt still held it. The `.zip` is still made in the server's own folder (with the free-space checks), then stored; it is ready only when every chunk is there. Any server streams it; it is removed once downloaded, a day after it finished (shown as removed from that moment), or when the person's next export replaces it, and its chunks stay an hour more so a download under way finishes. The sweep (every server, every ten minutes, each step one statement) deletes chunks no running or ready attempt owns and forgets finished jobs after a week. *Why:* the multi-server spec, 3.3; the review's lens on leases and takeovers.

**Startup work runs under a lock.** Migrations, roles, reference data, the admin account and sample data run while `IStartupLock` is held: on SQL Server `sp_getapplock` (exclusive, session-owned, resource `VITALS:Startup`, apart from EF Core's own migration lock) on an unpooled connection of its own, waiting up to `Startup:LockTimeoutSeconds` (300); a result below 0 stops startup with a critical log line saying why. On SQLite it is nothing to wait for. The seeders' tolerance of a second instance stays as a second safety net. *Why:* the multi-server spec, 3.5.

**Forwarded headers from listed proxies only.** `Proxy:KnownProxies` (addresses; an IPv4 one also as its IPv4-mapped IPv6 form) and `Proxy:KnownNetworks` (CIDR) are the only sources believed for `X-Forwarded-For` and `X-Forwarded-Proto`, `Proxy:ForwardLimit` (1) proxies deep; ASP.NET Core's default trust of loopback is cleared, and with none listed the middleware isn't added. It runs first, so HTTPS redirection, HSTS, Secure cookies and the per-address rate limit see what the proxy saw. *Why:* the multi-server spec, 3.6.

**`GET api/v1/health/ready`** answers 503 (`starting`) until the startup work is done and the server's search index has been built or brought up to date once, then 200 (`ready`), and 503 again while the server stops so a load balancer drains it; anyone may call it, it is never cached, and neither it nor `GET api/v1/health` redirects plain HTTP to HTTPS (a probe would count the redirect as down). *Why:* the multi-server spec, 3.6.

**The end-to-end run's ports can be chosen.** `VITALS_E2E_API_PORT` and `VITALS_E2E_WEB_PORT` (5180 and 4200 unless set); the script starts the API with `dotnet run` (no launch profile, so SpaProxy stays out) and the dev server with `npm start` on its port once the API listens. *Why:* a run must be able to stay clear of a VITALS already running on the usual ports.

**An independent review read the plans and code as they were written,** in two rounds, with a security lens on chunked storage, the file move, leases and takeovers, the startup lock, forwarded-header trust and data-protection keys. Its findings are folded in: the move only on a server with the folder, no key import, the line's counter row ensured and checked, a cheap check before taking the lock, a cap on takeovers that a clean restart doesn't count, takes conditioned on the lease as read, a grace before removed files' chunks go, chunk counts checked before a file is ready, failing or giving back a job never deleting another attempt's file, cancellations that surface as other errors, the lock's return code, command timeout and release, the plain-key warning, a moved file re-checked against its row, an export going on without a file deleted while it was read, readiness while stopping, health probes never redirected, and tests for loopback trust, a client-written forwarded address, work done inside the startup lock and a takeover that cleans up.

**Accepted for now (multi-server):**
- Rate limits count per server; the README says how to divide them.
- SQL Server is tested only through its model, the startup lock's SQL and how its answer is read: there is no SQL Server where VITALS is built. The line's tests of two servers asking or taking at once run on SQLite, where every write transaction waits for the one before anyway, so they don't prove the counter row's lock; the "first run on Windows" list has the lock, two servers starting and taking at once with READ_COMMITTED_SNAPSHOT on and off, and a timing of a 1 GB bulk export download.
- A server that lost its lease without knowing yet can record one more system's `Export` event before it stops.
- The 503 while stopping lasts only until the server stops listening: a load balancer should drain a server before it is stopped.
- Leases compare times written by different servers' clocks: keep them in sync. A lease is two minutes, so a skew of seconds does no harm.
- A job taken over is exported again from the start, so its first systems' `Export` audit events appear twice.
- A crash between storing an upload's chunks and saving its row leaves chunks nothing reads (as files on disk could be left before).
- A file's chunks are read with a blocking query when a caller reads synchronously (an upload's content check reads a few bytes that way).
- A certificate can't be rotated without signing everyone out once (only one certificate decrypts the keys).

~~~~

- [ ] **Step 2: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add README.md
git add docs/design-log.md
git commit -q -F - <<'EOF'
docs: README (two or more servers, the new settings, the deployment notes) and design log for running on two or more servers

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

## Exit criteria

Run (Playwright on ports 5380 and 4400, or any free pair):

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\(" | sort -u
dotnet test Vitals.slnx --no-build 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+" | sort
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error" && npm run check:api 2>&1 | tail -1 && npm run build 2>&1 | grep -E "index.html|eval|WARNING")
(cd client && VITALS_E2E_API_PORT=5380 VITALS_E2E_WEB_PORT=4400 npm run e2e 2>&1 | grep -E "^ +[0-9]+ (passed|failed)" | sed -E "s/ \([0-9.]+m?s?\)//")
~~~~

Expected:

~~~~text
    0 Error(s)
    0 Warning(s)
Passed!  - Failed:     0, Passed:    99, Skipped:     0, Total:    99
Passed!  - Failed:     0, Passed:   191, Skipped:     0, Total:   191
Passed!  - Failed:     0, Passed:   565, Skipped:     0, Total:   565
Passed!  - Failed:     0, Passed:   740, Skipped:     0, Total:   740
Passed!  - Failed:     0, Passed:   855, Skipped:     0, Total:   855
      Tests  666 passed (666)
All files pass linting.
src/app/api/schema.d.ts matches the API.
index.html has no inline scripts or event handlers.
No script uses eval or new Function.
  79 passed
~~~~

- `dotnet build` reports 0 warnings; the five .NET test projects pass with the counts above; the client's unit tests, lint, `check:api` and the build checks pass; Playwright passes every test (uploads and bulk exports now go through the database).
- A sign-in, a file and a bulk export made on one server are good on another sharing the database; a bulk export whose server dies is taken over; a server is ready only once it has started; forwarded headers are believed only from listed proxies; startup work runs under the lock.
- `dotnet build` and `dotnet test` still work without Node.js.
- No independent review round and no screenshot sign-off (Michael, 2026-10-05): these checks are the exit criteria. The plans' code was reviewed while they were written (Decision 80).
- [ ] `docs/design-log.md` has the multi-server section (Task 14) and "Status at merge" below is filled in; then a "ready to merge" message with the PR link.

## Status at merge (recorded after execution)

- **Delivery:** `feature/deploy-multi-server`, plans 1 and 2 as one branch. Built from main `c810f73` (before search 4b), then rebased onto main `eee9c7c` once 4b had merged (PR #34). Nothing in the plans' code needed adapting to 4b: no blocks touch the search screens, `SearchContracts` or the search index, and 4b has no migration.
- **Rebase conflicts:** one, in `docs/design-log.md` (Task 14's commit): both branches added a section at the end. Both were kept, in date order: 4b's "Sub-project 4b (search: the screens)" first, then "Running on two or more servers". The README merged without conflicts (4b's search section and Layout, and this plan's settings, deployment notes and "Two or more servers"). `client/src/app/api/schema.d.ts` merged without conflicts too. After the rebase, `npm run generate:api` from a fresh build wrote a file identical to the merged one, so no commit was needed for it. `check:api` passes. The MultiServer migration's model snapshots needed no change: `MigrationTests` checks `HasPendingModelChanges()` on both providers, and those checks pass. 4b's end-to-end tests (`search.spec.ts`, and its additions to `accessibility.spec.ts` and `screens.spec.ts`) use relative URLs, so they honour `VITALS_E2E_API_PORT` and `VITALS_E2E_WEB_PORT` as they are.
- **Final counts** (after the rebase): Search 112, Export 191, Core 571, Data 740, Api 865, with 0 warnings. Task 13's two-server tests (`MultiServerTests`) pass, 4 of 4. The client has 738 tests, lint is clean, `check:api` is up to date, and the build checks pass: no inline scripts and no eval, with an initial bundle of 546.93 kB against the 550 kB budget. Playwright passes 103 tests on ports 5380 and 4400. The expected outputs above predate 4b. 4b adds Search 13, Core 6, Api 10, the client 72 and Playwright 24, so the counts are those outputs plus 4b's.
- **Divergences:** Task 9's Step 5 `git add` list doesn't include the deletion of `src/Vitals.Api/Exports/BulkExports.cs`. The implementer ran `git rm` on the file, so the deletion went into the task's commit (`feat(api): bulk exports run from the line…`). Commit trailers name the model that wrote each commit.
- **Michael's decisions (2026-10-07):**
  - Everyone signs in again once after the upgrade, with no import of old key files (plan 1, Decision 71).
  - "File unavailable" keeps the amber tag reused from the panel's "Used in" tag, with no new sample (plan 1, Decision 70).
  - The extras beyond the spec stay: `Startup:LockTimeoutSeconds`, `Proxy:ForwardLimit`, the takeover cap, finished jobs remembered for a week, readiness's 503 while stopping, health probes never redirected, and the `available` flag.
- **Reviews:** none beyond the review while the plans were written, as Michael chose on 2026-10-05.

## Next

- **First run on Windows with SQL Server** (none of this can run where VITALS is built):
  - the `MultiServer` migration applied to an existing database (the four tables; no table loses data);
  - two servers starting together: one migrates while the other waits on `VITALS:Startup`, and a third with `Startup:LockTimeoutSeconds=1` stops with the critical log line;
  - two servers asking for and taking bulk exports at the same moment, with `READ_COMMITTED_SNAPSHOT` off and on: one running job, one active job a person, at most twenty waiting;
  - a 1 GB bulk export stored and downloaded (SqlClient's large asynchronous reads have been slow in some versions; if so, read chunks with `SequentialAccess`);
  - `DataProtection:CertificateThumbprint` with a certificate in LocalMachine\My under an IIS application pool identity, and `CertificatePath` with `EphemeralKeySet`;
  - IIS behind a load balancer: `Proxy:KnownProxies`, the probe on `/api/v1/health/ready` over HTTP, the HTTPS redirect for everything else.
- **For Michael:**
  - The spec asked to import existing key files so people stay signed in; that can't work (the application name changes on every server), so it isn't done and everyone signs in again once after the upgrade (plan 1, Decision 71). Acceptable?
  - "File unavailable" is a small new state on the Attachments panel with no design sample: an amber tag where Download would be, reusing the panel's "Used in" tag (plan 1, Decision 70). Keep it, or draw a sample?
  - Beyond the spec: `Startup:LockTimeoutSeconds`, `Proxy:ForwardLimit`, the takeover cap (a job taken over three times after its server died fails), finished bulk exports remembered for a week (`latest` survives restarts), readiness's 503 while stopping, health probes never redirected to HTTPS, and the `available` flag on attachments.
  - Keys kept unencrypted now give a warning at every start outside Development; a certificate is strongly advised for a real deployment.
  - What the design log records as accepted for now (Decision 80).
