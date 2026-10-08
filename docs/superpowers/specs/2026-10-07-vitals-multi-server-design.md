# VITALS: running on two or more servers. Design spec

Date: 2026-10-07 · Status: agreed in conversation · Sources:
- the Foundation spec, `docs/superpowers/specs/2026-10-03-vitals-foundation-design.md` ("spec 1"; its single-instance assumption)
- the exports spec, `docs/superpowers/specs/2026-10-06-vitals-exports-design.md` (§3 "3c", §8, §9: the bulk export queue)
- the search spec, `docs/superpowers/specs/2026-10-07-vitals-search-design.md` (§2: Michael's decision that VITALS must run on load-balanced servers, and the deployment task this spec delivers)
- `docs/design-log.md`
- `README.md` ("Deployment")

## 1. Context

VITALS was built for one server. Search (sub-project 4) is already built for several servers: each server keeps a local index fed from a database change table. While deciding that, Michael chose to run VITALS on two or more load-balanced servers. He asked that the remaining single-server pieces be moved to shared storage as a separate deployment task, which this spec covers.

These pieces assume one server today:
- **Data-protection keys** keep people signed in and protect antiforgery tokens. They are stored per server, so a cookie issued by one server is rejected by the other.
- **Attachments** are on each server's local disk.
- **The bulk export queue** and its finished files live in one server's memory and temporary folder.
- **Rate limits** are counted in each server's memory.
- **Startup work** (migrations, starting data, sample data) would run on every server at once.
- **Behind a load balancer:** forwarded headers are not handled, and there is no readiness check.

## 2. Decisions made with the product owner (2026-10-07)

| Question | Decision |
|---|---|
| Where attachments live | **In the database**, in chunks, in their own table. |
| Where finished bulk exports wait | **In the database**, in 4 MB chunks, streamed from whichever server serves the download. |
| Rate limits | **Each server counts on its own**, documented: two servers allow up to twice the limit, and the limits can be halved in configuration. |
| How it is built | In a separate worktree, on a branch from main after search 4a (PR #33) merged. A plan is verified by building it for real, then built. One pull request. It is done when the plan's own checks pass (Michael, 2026-10-05). |

## 3. Design

### 3.1 Data-protection keys in the database
- **Storage:** keys are kept in a `DataProtectionKeys` table through ASP.NET Core's EF Core key store (`PersistKeysToDbContext`), so every server reads the same keys. The application name is set explicitly (`VITALS`) on every server.
- **Existing key files:** any found in the configured or default key folder are imported once, so people stay signed in across the upgrade.
- **Optional encryption:** setting `DataProtection:CertificateThumbprint` (or a certificate path and password) encrypts the keys at rest with that certificate. Without it, the keys are plain XML in the database, and the README says database backups then contain them.
- **Tests:** they keep their in-memory keys.

### 3.2 Attachments in the database
- **Tables:**
  - `AttachmentChunks` holds file contents: attachment id, chunk index, bytes. Chunks are 4 MB. This is a new table.
  - The existing `Attachments` table keeps the file's details: name, type, size and SHA-256.
- **A new store:** `DatabaseAttachmentStore` implements the existing `IAttachmentStore`.
  - **Writing:** an upload is written chunk by chunk while its SHA-256 and size are counted, so the existing checks (size cap, type and content signature, never-allowed types) still apply before anything is kept.
  - **Reading:** a download streams chunk by chunk, so no request holds a whole file in memory.
  - **Deleting:** removing an attachment removes its chunks in the same transaction.
- **Unchanged:**
  - attachment text extraction for search (4a), which reads through the same store;
  - exports, which read attachments through the store;
  - the attachment limits endpoint.
- **Moving existing files:** on the first start after the update, a background pass (any one server, under a lease) copies each attachment from `Storage:AttachmentsPath` into the database and checks its SHA-256.
  - **When a file can't be copied:** a file whose hash doesn't match, or which is missing, is logged and left alone. Its record shows "file unavailable" until an editor uploads it again.
  - **Disk files:** these are never deleted by VITALS. When the pass finishes, the log says the folder can be removed.
- **The setting:** `Storage:AttachmentsPath` is only used for that one-off move. Startup no longer requires the folder to exist and be writable.

### 3.3 Bulk export across servers
- **The queue:** a `BulkExportJobs` table replaces the in-memory queue. Each job has its owner, format, chosen systems, archived flag, status, sequence, lease owner and expiry, progress, error and timestamps.
  - **Taking a job:** a worker on every server takes the oldest waiting job by setting a lease in one conditional update, and only if no other job holds an unexpired lease. So one job runs at a time across all servers.
  - **Renewing the lease:** the worker renews its lease while it works. If a server dies, the lease expires, and another server starts the job again from the beginning.
- **The rules, now kept in the database:**
  - one waiting or running job per person (409 otherwise);
  - at most 20 waiting jobs (503 otherwise);
  - a place in line, from the order jobs were asked for;
  - only the owner can see or download a job (404 for anyone else);
  - starting a new job removes the person's undownloaded file.
- **Files:** `BulkExportChunks` stores the finished `.zip` in 4 MB chunks.
  - Either server streams the download.
  - The 1 GB cap stays.
  - A job's chunks are deleted after its download, or after a day. The clean-up runs on any server and is safe if two run together.
- **The temporary folder:** jobs still build the `.zip` there before storing it, with the free-space check. Partial files are deleted at shutdown, as before.

### 3.4 Rate limits
These stay per server, unchanged in code. The README's deployment notes explain the effect, and how to halve `Api:Limits:UnsafeRequestsPerWindow` and the search limit for two servers.

### 3.5 Startup on several servers
- **One server at a time:** migrations, reference data, the admin account and sample data run under a startup lock, so only one server does them at a time.
  - **SQL Server:** `sp_getapplock` on a dedicated connection, with a timeout. A second server waits, then finds the work done.
  - **SQLite:** single server only. The lock is a no-op, and the README says SQLite can't be shared between servers.
- **Already safe:** the seeders tolerate a concurrent instance (Phase 5a), which stays as a second safety net.

### 3.6 Behind a load balancer
- **Forwarded headers:** handled only from proxies listed in `Proxy:KnownProxies` (IP addresses) and `Proxy:KnownNetworks` (CIDR ranges), for `X-Forwarded-For` and `X-Forwarded-Proto`. This keeps HTTPS detection, HSTS, Secure cookies and client addresses right. With nothing configured, headers are ignored, as today.
- **Readiness:** `GET api/v1/health/ready` answers 503 until startup work (migrations and seeding, and on this server the search index's first build or catch-up) has finished, then 200. Anyone may call it. `GET api/v1/health` stays a plain liveness check.

### 3.7 README: "Two or more servers"
- **Same settings everywhere:** the same connection string (SQL Server 2016 or later), the same secret key (`Secrets__…`), the same proxy settings and the same `DataProtection` settings on every server.
- **The load balancer:** point its health probe at `/api/v1/health/ready`. No sticky sessions are needed.
- **What stays on each server:** the search index on local disk (`Search:IndexPath`) and the temporary folder for bulk exports.
- **Rate limits** count per server (3.4).
- **Moving existing attachments** (3.2), and backups: the database now holds keys, attachments and pending bulk exports.

## 4. Migration
One migration for both providers adds `DataProtectionKeys`, `AttachmentChunks`, `BulkExportJobs` and `BulkExportChunks`. No existing table loses data.

## 5. Errors and safety
- **Attachment checks:** every existing check on uploads still runs before a chunk is kept. A failed upload leaves no chunks behind, because it is written in one transaction or cleaned up.
- **Downloads:** they keep their headers (nosniff, sandbox Content-Security-Policy, no-store, inline only for images).
- **Bulk exports:**
  - A lease expiring mid-job restarts that job on another server. The owner sees "Running" again, and the old partial output is discarded.
  - Downloads stay owner-only.
  - Files never go to a shared disk.
- **Startup lock:** a server that can't get it within the timeout fails startup with a clear log line, rather than running migrations at the same time as another server.
- **Forwarded headers:** trusted only from the configured proxies.

## 6. Testing
- **Data:**
  - `DatabaseAttachmentStore`: chunking at the boundaries, hash and size, streaming, delete, and a failed upload leaving nothing;
  - moving files from disk: success, a hash that doesn't match, a missing file, running twice;
  - the bulk queue: lease taking, renewal, expiry and takeover, one running job, the per-person and waiting caps, the place in line;
  - chunked bulk files and their clean-up.
- **Api:**
  - two API hosts share one SQLite file and check that:
    - a sign-in on one works on the other (shared keys);
    - an upload on one downloads from the other;
    - a bulk job queued on one runs exactly once and downloads from the other;
    - a host that stops mid-job has its job taken over;
  - the readiness endpoint (503, then 200);
  - forwarded headers from a known proxy honoured and from an unknown one ignored;
  - the startup lock on SQLite (a no-op).
  - **SQL Server:** the `sp_getapplock` path is covered by the model check and a unit test of the SQL it issues, because SQL Server isn't available on this Mac. It stays on the "first run on Windows" list.
- **All existing tests** for attachments, exports, bulk export and search still pass against the database store.
- **Playwright:** the existing suite still passes, including uploads and bulk export.

## 7. Out of scope
- Shared rate limits (Redis or the database).
- Object storage for attachments.
- Running the search index on shared storage (each server keeps its own, as 4a decided).
- Container and orchestration manifests.
