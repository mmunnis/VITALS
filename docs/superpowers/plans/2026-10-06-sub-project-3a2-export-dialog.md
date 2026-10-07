# VITALS sub-project 3a-2: the export dialog, its end-to-end tests and the design log. Implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ] `) syntax for tracking.

**Goal:** The client side of sub-project 3a (spec 3 section 3 "3a", sections 4, 6 and 7a), the second of two plans:
- **The download:** `ExportService` posts the choices and receives the file as a blob through `HttpClient` (so the antiforgery header goes with it); a refusal sent as a blob is read as JSON, so a stale token is retried and the dialog can say what failed; `Downloads` hands the file to the browser.
- **The export dialog** (`records/export-dialog`), on system and component pages, for everyone who can read the record: format plates (HTML, Markdown, JSON), Include switches with what each holds on this record, the sensitive notice, the label of what the file will hold, and the preparing, downloaded, failed and stopped states of the approved sample.
- **End-to-end tests:** Harbor HR exported as HTML and checked (the file's policy, no secret value, read offline from disk), Markdown as a `.zip` and JSON as the v1 envelope, axe on the dialog in light and dark, and screenshots beside the sample.
- **The README and the design log's 3a section.**

Plan 3a-1 (`docs/superpowers/plans/2026-10-06-sub-project-3a1-exports-server.md`) comes first: the export document, the renderers and `POST records/{id}/export`.

**Architecture:**
- `client/src/app/records/export.service.ts`: `ExportService.export(recordId, request, fallbackName)` (an `Observable`, so unsubscribing stops the request), `Downloads.save(file)`, `exportFileName`/`exportStem` (the API's naming rule, for the label) and `fileNameOf` (Content-Disposition).
- `client/src/app/auth/antiforgery-retry.interceptor.ts`: `asJsonProblem`, for blob responses' problems.
- `client/src/app/records/export-dialog.ts`: the dialog; `client/src/styles/exports.css` its styles (the sample's), `tokens.css` its two sizes, the `export` icon.
- The record page's toolbar gets Export, beside Edit, for every reader.
- **No server change.**

**Tech Stack:** Angular 22 (standalone, signals, zoneless), Vitest through `ng test`, Playwright with axe. No new packages.

**Spec:** spec 3 (`docs/superpowers/specs/2026-10-06-vitals-exports-design.md`) §3 "3a", §4 (client), §6, §7a; spec 2 §6 (errors on screen). **Approved samples:** `docs/design-samples/sub-project-3/export-dialog.html` (the dialog, its "In the file" label, the sensitive notice, preparing, downloaded and failed) and `exported-system.html` (the file the HTML export makes).

**Out of scope here:** Word and PDF in the dialog (3b); "Export on-call summary", bulk export and the Export theme page (3c).

---

## Binding notes handled here

| Requirement or note (source) | Where |
|---|---|
| The export dialog on system and component pages: format (HTML, Markdown, JSON), include components (systems only), knowledge entries, attachments and sensitive fields; the sensitive notice; download with a safe name (spec 3 §3a, §4) | Task 9, Decisions 13 and 15 |
| Downloads go through `HttpClient` as blobs, so the antiforgery header is sent and errors can be shown (spec 3 §4) | Task 8, Decision 14 |
| A render failure answers a 500 with a plain title and the dialog offers "Try again" (spec 3 §5) | Tasks 8 and 9 |
| After a download the dialog stays open with "Download again"; a slow export can be stopped (spec 3 §7a) | Task 9, Decision 13 |
| The built dialog and the generated HTML match the approved samples (light, dark, 390 px; the document on screen and printed) (the 3a brief) | Tasks 9 and 10 (the sample's classes and tokens; screenshots to put beside the samples) |
| Client unit tests for the dialog (spec 3 §6) | Tasks 8 and 9 |
| Playwright: export Harbor HR as HTML and check the download; axe on the dialog in light and dark (spec 3 §6; PDF follows in 3b) | Task 10 |
| The design log records the plans' decisions; the README says what exports do | Task 11 |
| An independent review of the plans and code (the 3a brief) | Done while the plans were written; its findings are folded into plan 3a-1 |
| Exit criteria are the plan's own checks (Michael, 2026-10-05) | "Sub-project 3a exit criteria" below |

## Decisions this plan makes (not settled by the spec or the design log)

Numbered on from plan 3a-1's. Task 11 records Decisions 1 to 15 in `docs/design-log.md`.

13. **The dialog** is the sample's, in the app's dialog pattern (a native modal `<dialog>`): it opens on HTML with components, knowledge entries and attachments on and sensitive fields off, the chosen format focused. Each switch says what it holds on this record ("3 components, each with its own fields", "6 entries, newest first, including those on its components", the format's attachment sentence, "1 certificate and 2 secrets: names, locations, owners and dates"). Certificates and secrets are counted from the record's own values and, for its components, from the page's expiry list (the page reads no component's values), so a component secret without an expiry date isn't counted. The label predicts a `.zip` from the record's own files; a system whose only files are on its components downloads a `.zip` the label called `.md`, and the Done notice names the file the API sent. The label lists what the file will hold in its order (the sample's `renderLabel`), with the name the API will give it (`Harbor-HR-2026-10-06.html`, `.zip` for Markdown with attachments). While a file is made the options are disabled, the button reads "Preparing…" (and has the focus, after Try again too), the status says "Making …", Cancel and the Close button become Stop, and Escape and the backdrop don't close the dialog; Stop unsubscribes (the request is cancelled), says "Stopped. Nothing was downloaded." and gives the focus to Download. Should the browser close the dialog anyway (Chrome lets a second Escape through), the export stops and says so the same way. After a download the Done notice takes the focus and names the file and its size; Close becomes the main button and Download reads "Download again". A failure says the file couldn't be made, with the sample's text for a 500 and the API's reason otherwise, and offers Try again. Changing the format or an option clears the notice.
14. **The download.** `POST records/{id}/export` with `responseType: 'blob'` and `observe: 'response'`; the file name comes from Content-Disposition (`filename*` first), else the label's. A problem sent as a blob (`application/problem+json`) is read as JSON in the antiforgery interceptor, before its stale-token check and again after its retry, so every caller sees the problem's title. `Downloads.save` makes an object URL of the bytes as `application/octet-stream` (so even a browser that ignored `download` would not show an HTML export inside VITALS), clicks a hidden link with `download`, and lets the URL go a minute later; tests replace it.
15. **Export on the record page** sits in the toolbar just before Edit, for Readers too (the API lets every reader export), with `aria-haspopup="dialog"` and the sample's export icon.

## Conventions for every task

- Start where plan 3a-1 ended: after its pull request merged, on a new branch from `main`: `git fetch origin && git switch -c feature/3a-export-dialog origin/main`. This plan is its own pull request.
- Run every command from the repository root, with .NET 10 and Node.js 24 on the `PATH`. Commit trailers name the model that wrote the commit.
- The client's tests run with `npm test` in `client/`; a task's tests run alone with `npx ng test --watch=false --include …`. A test file that doesn't compile fails its run, so the first error is what a task's "see them fail" step shows.
- Playwright needs ports 5180 and 4200 free: stop any `dotnet run` of your own first.
- **Counts at the start:** Core 501, Data 623, Api 690, Export 81 tests (unchanged here); the client 578; Playwright 63. The expected outputs below show each task's counts.

## File map (created or changed in this plan)

```
client/src/app/records/export.service.ts (new)                    the request, the file name, the download
client/src/app/auth/antiforgery-retry.interceptor.ts               a blob's problem read as JSON
client/src/app/records/export-dialog.ts (new)                      the export dialog
client/src/app/records/record-page.ts, record-page.html            Export in the toolbar, the dialog
client/src/app/shared/icon.ts                                      the export icon
client/src/styles/exports.css (new), tokens.css; client/src/styles.css
client/e2e/exports.spec.ts (new), screens.spec.ts                  the export flows, axe, screenshots
README.md, docs/design-log.md
…spec.ts                                                           the tests of each task
```

---
### Task 8: The export request and the download

Decision 14. `ExportService` posts the choices and gives back the file as a blob with the API's name for it;
`Downloads` hands it to the browser. A problem the API sends to a blob request is read as JSON, so the stale-token
retry works for exports too and the dialog can show the problem's title.

**Files:**
- Create: `client/src/app/records/export.service.ts`
- Modify: `client/src/app/auth/antiforgery-retry.interceptor.ts`
- Test: `client/src/app/records/export.service.spec.ts`, `client/src/app/auth/antiforgery-retry.interceptor.spec.ts`

- [ ] **Step 1: Write the failing tests**

Create `client/src/app/records/export.service.spec.ts`:

~~~~ts
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { type ExportedFile, ExportService, exportFileName, fileNameOf } from './export.service';

describe('export file names', () => {
  it.each([
    ['Harbor HR', 'Harbor-HR-2026-10-06.html'],
    ['  Payroll / export: feed?  ', 'Payroll-export-feed-2026-10-06.html'],
    ['Café Système', 'Cafe-Systeme-2026-10-06.html'],
    ['../../etc/passwd', 'etc-passwd-2026-10-06.html'],
    ['日本語', 'export-2026-10-06.html'],
  ])('names %j as the API does', (name, expected) => {
    expect(exportFileName(name, '2026-10-06', 'html')).toBe(expected);
  });

  it('cuts a long name at 80 characters', () => {
    expect(exportFileName('a'.repeat(200), '2026-10-06', 'md')).toHaveLength(80 + '-2026-10-06.md'.length);
  });

  it('reads the name from Content-Disposition, the UTF-8 form first', () => {
    expect(fileNameOf("attachment; filename=Harbor-HR-2026-10-06.html; filename*=UTF-8''Harbor-HR-2026-10-06.html")).toBe('Harbor-HR-2026-10-06.html');
    expect(fileNameOf('attachment; filename="SQLCLUS01-2026-10-06.zip"')).toBe('SQLCLUS01-2026-10-06.zip');
    expect(fileNameOf(null)).toBeNull();
  });
});

describe('ExportService', () => {
  it('posts the choices and gives back the file under the name the API sent', () => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    const http = TestBed.inject(HttpTestingController);
    let file: ExportedFile | undefined;

    TestBed.inject(ExportService)
      .export('r-1', { format: 'md', includeComponents: true, includeKnowledge: false, includeAttachments: true, includeSensitive: false }, 'fallback.md')
      .subscribe((f) => (file = f));

    const request = http.expectOne({ method: 'POST', url: '/api/v1/records/r-1/export' });
    expect(request.request.body).toEqual({ format: 'md', includeComponents: true, includeKnowledge: false, includeAttachments: true, includeSensitive: false });
    expect(request.request.responseType).toBe('blob');
    request.flush(new Blob(['zip'], { type: 'application/zip' }), { headers: { 'Content-Disposition': "attachment; filename*=UTF-8''Harbor-HR-2026-10-06.zip" } });

    expect(file?.fileName).toBe('Harbor-HR-2026-10-06.zip');
    expect(file?.blob.size).toBe(3);
    http.verify();
  });
});
~~~~

In `client/src/app/auth/antiforgery-retry.interceptor.spec.ts`, replace:

~~~~ts

    expect(failure?.status).toBe(0);
  });
});
~~~~

with:

~~~~ts

    expect(failure?.status).toBe(0);
  });

  /** A problem as the API sends it to a request that asked for a blob (an export). */
  function problemBlob(problem: object): Blob {
    return new Blob([JSON.stringify(problem)], { type: 'application/problem+json' });
  }

  it('reads a blob request’s refusal as JSON, so a stale token is retried and the file still arrives', async () => {
    let answer: Blob | undefined;
    client.post('/api/v1/records/r-1/export', { format: 'html' }, { responseType: 'blob' }).subscribe((body) => (answer = body));

    http.expectOne({ method: 'POST', url: '/api/v1/records/r-1/export' }).flush(problemBlob(stale), { status: 400, statusText: 'Bad Request' });
    await vi.waitFor(() => http.expectOne({ method: 'GET', url: '/api/v1/auth/antiforgery' }).flush(null));
    const second = http.expectOne({ method: 'POST', url: '/api/v1/records/r-1/export' });
    second.flush(new Blob(['<!doctype html>'], { type: 'text/html' }));

    await vi.waitFor(() => expect(answer?.type).toBe('text/html'));
  });

  it('hands the caller a blob request’s problem as JSON, with its title', async () => {
    let failure: HttpErrorResponse | undefined;
    client.post('/api/v1/records/r-1/export', { format: 'html' }, { responseType: 'blob' }).subscribe({ error: (error: HttpErrorResponse) => (failure = error) });

    http
      .expectOne({ method: 'POST', url: '/api/v1/records/r-1/export' })
      .flush(problemBlob({ title: 'This system or component does not exist.', status: 404 }), { status: 404, statusText: 'Not Found' });

    await vi.waitFor(() => expect(failure?.error).toEqual({ title: 'This system or component does not exist.', status: 404 }));
    expect(failure?.status).toBe(404);
  });
});
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
(cd client && NO_COLOR=1 npx ng test --watch=false --include src/app/records/export.service.spec.ts --include src/app/auth/antiforgery-retry.interceptor.spec.ts 2>&1 | grep -E "^ +Tests |Could not resolve|error TS|×" | sort -u | head -6)
~~~~

Expected:

~~~~text
✘ [ERROR] Could not resolve "./export.service"
~~~~

- [ ] **Step 3: The service and the interceptor**

Create `client/src/app/records/export.service.ts`:

~~~~ts
import { DOCUMENT } from '@angular/common';
import { HttpClient, type HttpResponse } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { type Observable, map } from 'rxjs';
import { apiBase, type Schemas } from '../api/types';

export type ExportRequest = Schemas['ExportRequest'];

/** The formats of 3a, as the API names them (Word and PDF follow in 3b). */
export type ExportFormat = 'html' | 'md' | 'json';

/** A file the API made: its name (from Content-Disposition) and its content. */
export interface ExportedFile {
  readonly fileName: string;
  readonly blob: Blob;
}

/**
 * The name the API gives an export (`ExportFileNames` in src/Vitals.Export): the record's name with letters and digits
 * only (accents dropped, anything else a hyphen, at most 80 characters), the day and the extension:
 * "Harbor-HR-2026-10-06.html". The dialog shows it before the file is made; the download takes the API's own.
 */
export function exportFileName(recordName: string, day: string, extension: string): string {
  return `${exportStem(recordName, day)}.${extension}`;
}

/** The file name without its extension: "Harbor-HR-2026-10-06". */
export function exportStem(recordName: string, day: string): string {
  const stem = recordName
    .normalize('NFD')
    .replace(/\p{Mn}/gu, '')
    .replace(/[^A-Za-z0-9]+/g, '-')
    .replace(/^-+|-+$/g, '')
    .slice(0, 80)
    .replace(/-+$/, '');
  return `${stem || 'export'}-${day}`;
}

/** The file name in a Content-Disposition header: `filename*` (UTF-8) first, then `filename`. */
export function fileNameOf(disposition: string | null): string | null {
  if (!disposition) {
    return null;
  }

  const star = /filename\*\s*=\s*UTF-8''([^;]+)/i.exec(disposition);
  if (star) {
    try {
      return decodeURIComponent(star[1]!.trim());
    } catch {
      // fall through to the plain name
    }
  }

  const plain = /filename\s*=\s*"?([^";]+)"?/i.exec(disposition);
  return plain ? plain[1]!.trim() : null;
}

/**
 * `POST records/{id}/export` (sub-project 3 spec 4). The file comes back as a blob through HttpClient, so the
 * antiforgery header goes with it and a refusal can be shown; unsubscribing stops it. Each call is one request.
 */
@Injectable({ providedIn: 'root' })
export class ExportService {
  private readonly http = inject(HttpClient);

  export(recordId: string, request: ExportRequest, fallbackName: string): Observable<ExportedFile> {
    return this.http
      .post(`${apiBase}/records/${encodeURIComponent(recordId)}/export`, request, { observe: 'response', responseType: 'blob' })
      .pipe(map((response: HttpResponse<Blob>) => ({ fileName: fileNameOf(response.headers.get('Content-Disposition')) ?? fallbackName, blob: response.body ?? new Blob() })));
  }
}

/** Hands a file to the browser to save, as a link with a download name would (a separate service, so tests can watch it). */
@Injectable({ providedIn: 'root' })
export class Downloads {
  private readonly document = inject(DOCUMENT);

  save(file: ExportedFile): void {
    // Saved as plain bytes: even a browser that ignored `download` would not show an HTML export inside VITALS.
    const url = URL.createObjectURL(new Blob([file.blob], { type: 'application/octet-stream' }));
    const link = this.document.createElement('a');
    link.href = url;
    link.download = file.fileName;
    link.hidden = true;
    this.document.body.append(link);
    link.click();
    link.remove();
    // The browser has the file once the click is handled; the address is let go of a little later, to be safe.
    setTimeout(() => URL.revokeObjectURL(url), 60_000);
  }
}
~~~~

In `client/src/app/auth/antiforgery-retry.interceptor.ts`, replace:

~~~~ts
import { HttpClient, HttpContext, HttpErrorResponse, type HttpInterceptorFn, HttpXsrfTokenExtractor } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { type Observable, catchError, finalize, map, share, switchMap, throwError } from 'rxjs';
import { apiBase } from '../api/types';
import { isApiRequest } from './auth-error.interceptor';
import { SESSION_REQUEST } from './auth.service';
~~~~

with:

~~~~ts
import { HttpClient, HttpContext, HttpErrorResponse, type HttpInterceptorFn, HttpXsrfTokenExtractor } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { type Observable, catchError, finalize, from, map, share, switchMap, throwError } from 'rxjs';
import { apiBase } from '../api/types';
import { isApiRequest } from './auth-error.interceptor';
import { SESSION_REQUEST } from './auth.service';
~~~~

In `client/src/app/auth/antiforgery-retry.interceptor.ts`, replace:

~~~~ts
/**
 * A token can go stale while a page is open (the server's keys changed, or another tab signed in as someone else).
 * When an unsafe request to the API (POST, PUT, PATCH or DELETE) is refused with exactly that 400, fetch a fresh token
 * and send the request once more with it. A second refusal reaches the caller like any other error.
 */
export const antiforgeryRetryInterceptor: HttpInterceptorFn = (request, next) => {
  if (['GET', 'HEAD', 'OPTIONS', 'TRACE'].includes(request.method) || !isApiRequest(request.url)) {
~~~~

with:

~~~~ts
/**
 * A token can go stale while a page is open (the server's keys changed, or another tab signed in as someone else).
 * When an unsafe request to the API (POST, PUT, PATCH or DELETE) is refused with exactly that 400, fetch a fresh token
 * and send the request once more with it. A second refusal reaches the caller like any other error. A request that asks
 * for a blob (an export) gets its problem as a blob too: it is read as JSON first, so the token check and the caller see
 * the problem's title as for any other request.
 */
export const antiforgeryRetryInterceptor: HttpInterceptorFn = (request, next) => {
  if (['GET', 'HEAD', 'OPTIONS', 'TRACE'].includes(request.method) || !isApiRequest(request.url)) {
~~~~

In `client/src/app/auth/antiforgery-retry.interceptor.ts`, replace:

~~~~ts
  const refresh = inject(AntiforgeryRefresh);
  const tokens = inject(HttpXsrfTokenExtractor);
  return next(request).pipe(
    catchError((error: unknown) => {
      if (!isStaleToken(error)) {
        return throwError(() => error);
~~~~

with:

~~~~ts
  const refresh = inject(AntiforgeryRefresh);
  const tokens = inject(HttpXsrfTokenExtractor);
  return next(request).pipe(
    catchError(asJsonProblem),
    catchError((error: unknown) => {
      if (!isStaleToken(error)) {
        return throwError(() => error);
~~~~

In `client/src/app/auth/antiforgery-retry.interceptor.ts`, replace:

~~~~ts
      return refresh.refresh().pipe(
        switchMap(() => {
          const token = tokens.getToken();
          return next(token ? request.clone({ setHeaders: { 'X-XSRF-TOKEN': token } }) : request);
        }),
      );
    }),
  );
};

function isStaleToken(error: unknown): boolean {
  return (
~~~~

with:

~~~~ts
      return refresh.refresh().pipe(
        switchMap(() => {
          const token = tokens.getToken();
          return next(token ? request.clone({ setHeaders: { 'X-XSRF-TOKEN': token } }) : request).pipe(catchError(asJsonProblem));
        }),
      );
    }),
  );
};

/** An error whose body is a JSON blob, with its body read as JSON; any other error as it is. */
export function asJsonProblem(error: unknown): Observable<never> {
  if (!(error instanceof HttpErrorResponse) || !(error.error instanceof Blob) || !/json/i.test(error.error.type)) {
    return throwError(() => error);
  }

  return from(error.error.text()).pipe(
    switchMap((text) => {
      let body: unknown = text;
      try {
        body = JSON.parse(text);
      } catch {
        // Not JSON after all: the text is the body.
      }

      return throwError(() => new HttpErrorResponse({ error: body, headers: error.headers, status: error.status, statusText: error.statusText, url: error.url ?? undefined }));
    }),
  );
}

function isStaleToken(error: unknown): boolean {
  return (
~~~~

- [ ] **Step 4: Run the tests and see them pass**

Run:

~~~~bash
(cd client && NO_COLOR=1 npx ng test --watch=false --include src/app/records/export.service.spec.ts --include src/app/auth/antiforgery-retry.interceptor.spec.ts 2>&1 | grep -E "^ +Tests |Could not resolve|error TS|×" | sort -u | head -6)
~~~~

Expected:

~~~~text
      Tests  18 passed (18)
~~~~

- [ ] **Step 5: Commit**

Commit:

~~~~bash
git add client/src/app/records/export.service.ts client/src/app/records/export.service.spec.ts client/src/app/auth/antiforgery-retry.interceptor.ts client/src/app/auth/antiforgery-retry.interceptor.spec.ts
git commit -m "feat(client): the export request, a blob download, and blob problems read as JSON

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
~~~~

---

### Task 9: The export dialog, from the record page's toolbar

Decisions 13 and 15. The approved sample's dialog: format plates, Include switches, the sensitive notice, the label of
what the file will hold, and the preparing, downloaded, failed and stopped states. Its styles are the sample's
"SUB-PROJECT 3: EXPORTS" rules for the dialog (the on-call menu, bulk export and the theme page wait for 3c), with the
icon classes placed where the app's `app-icon` puts them. Export joins the toolbar for every reader.

**Files:**
- Create: `client/src/app/records/export-dialog.ts`, `client/src/styles/exports.css`
- Modify: `client/src/app/records/record-page.ts`, `client/src/app/records/record-page.html`, `client/src/app/shared/icon.ts`, `client/src/styles/tokens.css`, `client/src/styles.css`
- Test: `client/src/app/records/export-dialog.spec.ts`, `client/src/app/records/record-page.spec.ts`

- [ ] **Step 1: Write the failing tests**

Create `client/src/app/records/export-dialog.spec.ts`:

~~~~ts
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Component, inject, viewChild } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import type { Attachment, RecordResponse } from '../api/types';
import { FIELD_TYPE_REGISTRY } from '../fields/field-type';
import { provideFieldTypes } from '../fields/field-types';
import { CLOCK } from '../shared/dates';
import { ToastService } from '../shared/toast.service';
import { supportDialogs, words } from '../testing';
import { ExportDialog } from './export-dialog';
import { Downloads, type ExportedFile } from './export.service';
import { readingLayout } from './record-layout';
import { HARBOR_ENTRIES, HARBOR_ID, feed, harbor, link } from './testing';

const file = (name: string, inline: boolean): Attachment => ({
  id: `a-${name}`,
  recordId: HARBOR_ID,
  fileName: name,
  contentType: inline ? 'image/png' : 'application/pdf',
  sizeBytes: 1000,
  sha256: 'x',
  inline,
  uploadedAt: '2026-09-02T15:00:00Z',
  uploadedBy: 'Dana Whitfield',
});

@Component({
  selector: 'app-host',
  imports: [ExportDialog],
  template: `<app-export-dialog [record]="record" [system]="system" [sections]="sections" [entries]="entries" [links]="links" [files]="files" />`,
})
class Host {
  record: RecordResponse = harbor();
  system: RecordResponse | null = null;
  readonly sections = readingLayout(this.record, inject(FIELD_TYPE_REGISTRY));
  entries = HARBOR_ENTRIES;
  links = [link({ id: 'l1', otherRecordId: 'erp', otherRecordName: 'Riverton ERP' }), link({ id: 'l2', otherRecordId: 'ad', otherRecordName: 'Active Directory' })];
  files = [file('harbor-architecture.png', true), file('harbor-dr-runbook.pdf', false), file('contract.docx', false)];
  readonly dialog = viewChild.required(ExportDialog);
}

describe('the export dialog', () => {
  let http: HttpTestingController;
  let saved: ExportedFile[];

  beforeEach(() => {
    supportDialogs();
    saved = [];
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideFieldTypes(),
        { provide: CLOCK, useValue: () => new Date('2026-10-06T15:00:00Z') },
        { provide: Downloads, useValue: { save: (f: ExportedFile) => saved.push(f) } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  async function open(change?: (host: Host) => void) {
    const fixture = TestBed.createComponent(Host);
    change?.(fixture.componentInstance);
    await fixture.whenStable();
    fixture.componentInstance.dialog().open();
    await fixture.whenStable();
    const dialog = (fixture.nativeElement as HTMLElement).querySelector<HTMLDialogElement>('dialog.xdlg')!;
    return { fixture, dialog };
  }

  const lines = (dialog: HTMLElement) => [...dialog.querySelectorAll('.xline')].map((l) => words(l));
  const switchFor = (dialog: HTMLElement, label: string) => dialog.querySelector<HTMLButtonElement>(`button[aria-labelledby="${label}"]`)!;
  const goButton = (dialog: HTMLElement) => dialog.querySelector<HTMLButtonElement>('button[type="submit"]')!;

  it('opens on HTML with everything but sensitive fields, and says what the file will hold', async () => {
    const { dialog } = await open();

    expect(words(dialog.querySelector('h2'))).toBe('Export Harbor HR');
    expect((document.activeElement as HTMLInputElement).value).toBe('html');
    expect([...dialog.querySelectorAll('.fcard')].map((c) => words(c.querySelector('.fcard__name')))).toEqual(['HTML .html', 'Markdown .md', 'JSON .json']);
    expect([...dialog.querySelectorAll('.incl')].map((i) => [words(i.querySelector('.incl__name')), i.querySelector('.switch')!.getAttribute('aria-checked')])).toEqual([
      ['Components', 'true'],
      ['Knowledge entries', 'true'],
      ['Attachments', 'true'],
      ['Sensitive fields', 'false'],
    ]);
    expect(words(dialog.querySelector('#inc-sens-d'))).toBe('1 certificate and 1 secret: names, locations, owners and dates');
    expect(words(dialog.querySelector('#inc-att-d'))).toBe('The image inside the file; 2 other files listed by name');
    expect(words(dialog.querySelector('.xlabel__name'))).toBe('Harbor-HR-2026-10-06.html');
    expect(lines(dialog)).toEqual([
      'Title block Class A, type, owner, review dates, ServiceNow CI',
      '5 sections, in template order Overview, Environments, Support contacts, Vendor, Operations',
      'Components · 1 Payroll export feed',
      'Knowledge entries · 4 KB-0031 to KB-0019, newest first',
      'Links · 2 Riverton ERP, Active Directory',
      'Attachments · 3 1 image inside the file · 2 files listed by name',
      'Certificates and secrets , left out Left out; the file says so',
      'Export record Date, your name and these options',
    ]);
    expect(words(goButton(dialog))).toBe('Download HTML');
    expect(dialog.querySelector('.notice--sens')).toBeNull();
  });

  it('shows the sensitive notice and puts certificates and secrets in when sensitive fields are chosen', async () => {
    const { fixture, dialog } = await open();

    switchFor(dialog, 'inc-sens').click();
    await fixture.whenStable();

    expect(switchFor(dialog, 'inc-sens').getAttribute('aria-checked')).toBe('true');
    expect(words(dialog.querySelector('.notice--sens h3'))).toBe('Contains sensitive fields: secrets and certificates, metadata only.');
    expect(lines(dialog)[1]).toBe('Sensitive notice At the top of the file');
    expect(lines(dialog)[2]).toBe('6 sections, in template order Overview, Environments, Support contacts, Vendor, Certificates and secrets, Operations');
    expect(lines(dialog)).not.toContain('Certificates and secrets , left out Left out; the file says so');
  });

  it('names a Markdown export with attachments a zip, and JSON its envelope', async () => {
    const { fixture, dialog } = await open();

    dialog.querySelector<HTMLInputElement>('input[value="md"]')!.click();
    await fixture.whenStable();
    expect(words(dialog.querySelector('.xlabel__name'))).toBe('Harbor-HR-2026-10-06.zip');
    expect(words(dialog.querySelector('.xlabel__what'))).toBe('Harbor-HR-2026-10-06.md and an attachments folder');
    expect(words(goButton(dialog))).toBe('Download Markdown');

    switchFor(dialog, 'inc-att').click();
    await fixture.whenStable();
    expect(words(dialog.querySelector('.xlabel__name'))).toBe('Harbor-HR-2026-10-06.md');

    dialog.querySelector<HTMLInputElement>('input[value="json"]')!.click();
    await fixture.whenStable();
    expect(lines(dialog).slice(0, 2)).toEqual(['Envelope vitals.export/v1: when, by whom, and these options', 'The record Every field as stored, with its template version']);
  });

  it('downloads the file, says so, and offers to download again', async () => {
    const { fixture, dialog } = await open();
    switchFor(dialog, 'inc-kb').click();
    await fixture.whenStable();

    goButton(dialog).click();
    await fixture.whenStable();
    expect(words(goButton(dialog))).toBe('Preparing…');
    expect(words(dialog.querySelector('.xfoot__status'))).toBe('Making Harbor-HR-2026-10-06.html');
    expect(dialog.querySelector('fieldset.xopts')!.hasAttribute('disabled')).toBe(true);
    const request = http.expectOne({ method: 'POST', url: `/api/v1/records/${HARBOR_ID}/export` });
    expect(request.request.body).toEqual({ format: 'html', includeComponents: true, includeKnowledge: false, includeAttachments: true, includeSensitive: false });
    request.flush(new Blob(['x'.repeat(2048)], { type: 'text/html' }), { headers: { 'Content-Disposition': "attachment; filename*=UTF-8''Harbor-HR-2026-10-06.html" } });
    await fixture.whenStable();

    expect(saved.map((f) => f.fileName)).toEqual(['Harbor-HR-2026-10-06.html']);
    expect(words(dialog.querySelector('.notice--go h3'))).toBe('Downloaded Harbor-HR-2026-10-06.html · 2 KB');
    expect(document.activeElement?.id).toBe('xn-h');
    expect(words(goButton(dialog))).toBe('Download again');
    expect([...dialog.querySelectorAll('.modal__foot .btn--primary')].map((b) => words(b))).toEqual(['Close']);

    dialog.querySelector<HTMLInputElement>('input[value="json"]')!.click();
    await fixture.whenStable();
    expect(dialog.querySelector('.notice--go')).toBeNull();
  });

  it('says a file that couldn’t be made wasn’t downloaded, and tries again', async () => {
    const { fixture, dialog } = await open();

    goButton(dialog).click();
    http.expectOne({ method: 'POST' }).flush(new Blob([JSON.stringify({ title: 'The export couldn’t be made.' })], { type: 'application/problem+json' }), { status: 500, statusText: 'Server Error' });
    await fixture.whenStable();

    expect(words(dialog.querySelector('.notice--err h3'))).toBe('The HTML file couldn’t be made.');
    expect(words(dialog.querySelector('.notice--err p'))).toContain('nothing was downloaded');
    expect(saved).toEqual([]);
    dialog.querySelector<HTMLButtonElement>('.notice--err .btn')!.click();
    await fixture.whenStable();
    expect(document.activeElement).toBe(goButton(dialog));
    http.expectOne({ method: 'POST' }).flush(new Blob(['ok']));
    await fixture.whenStable();
    expect(saved).toHaveLength(1);
  });

  it('stops a slow export, says nothing was downloaded, and won’t close on Escape meanwhile', async () => {
    const { fixture, dialog } = await open();
    const toasts = TestBed.inject(ToastService);

    goButton(dialog).click();
    await fixture.whenStable();
    const request = http.expectOne({ method: 'POST' });
    const escape = new Event('cancel', { cancelable: true });
    dialog.dispatchEvent(escape);
    expect(escape.defaultPrevented).toBe(true);

    const stop = [...dialog.querySelectorAll<HTMLButtonElement>('.modal__foot .btn')].find((b) => words(b) === 'Stop')!;
    stop.click();
    await fixture.whenStable();

    expect(request.cancelled).toBe(true);
    expect(toasts.toasts().map((t) => t.text)).toEqual(['Stopped. Nothing was downloaded.']);
    expect(words(goButton(dialog))).toBe('Download HTML');
    expect(document.activeElement).toBe(goButton(dialog));
    expect(dialog.open).toBe(true);
  });

  it('stops the export and says so if the browser closes the dialog while a file is being made', async () => {
    const { fixture, dialog } = await open();
    const toasts = TestBed.inject(ToastService);

    goButton(dialog).click();
    await fixture.whenStable();
    const request = http.expectOne({ method: 'POST' });
    expect(dialog.querySelector('.modal__head button')!.getAttribute('aria-label')).toBe('Stop');
    dialog.close();
    await fixture.whenStable();

    expect(request.cancelled).toBe(true);
    expect(toasts.toasts().map((t) => t.text)).toEqual(['Stopped. Nothing was downloaded.']);
    expect(saved).toEqual([]);
  });

  it('offers no components on a component’s page, and counts its class from its system', async () => {
    const { dialog } = await open((host) => {
      host.record = feed();
      host.system = harbor();
      host.entries = [];
      host.files = [];
      host.links = [];
    });

    expect(words(dialog.querySelector('h2'))).toBe('Export Payroll export feed');
    expect(dialog.querySelector('#inc-comp')).toBeNull();
    expect(lines(dialog)[0]).toBe('Title block Class A, type, owner, review dates');
    expect(words(dialog.querySelector('#inc-att-d'))).toBe('No attachments');
    expect(words(dialog.querySelector('#inc-sens-d'))).toBe('1 secret: names, locations, owners and dates');
  });
});
~~~~

In `client/src/app/records/record-page.spec.ts`, replace:

~~~~ts
    expect(editLink(await open())).toBeUndefined();
  });

  it('asks for an optional note and says when the next review will be due', async () => {
    const page = await open();
~~~~

with:

~~~~ts
    expect(editLink(await open())).toBeUndefined();
  });

  it('offers “Export” to Readers too, which opens the export dialog for the record', async () => {
    user.set({ id: 'u-2', userName: 'pr', displayName: 'Priya Raman', roles: ['Reader'] });
    const page = await open();

    const exportButton = [...page.querySelectorAll<HTMLButtonElement>('.toolbar button')].find((b) => b.textContent?.trim() === 'Export')!;
    expect(exportButton.getAttribute('aria-haspopup')).toBe('dialog');
    exportButton.click();
    await harness.fixture.whenStable();

    const dialog = page.querySelector('app-export-dialog dialog')!;
    expect(dialog.hasAttribute('open')).toBe(true);
    expect(words(dialog.querySelector('h2'))).toBe('Export Harbor HR');
  });

  it('puts “Export” just before “Edit” in an Editor’s toolbar', async () => {
    const page = await open();

    expect([...page.querySelectorAll('.toolbar .actions .btn')].map((b) => b.textContent?.trim())).toEqual(['Archive system', 'Mark reviewed', 'Add component', 'Add knowledge entry', 'Export', 'Edit']);
  });

  it('asks for an optional note and says when the next review will be due', async () => {
    const page = await open();
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
(cd client && NO_COLOR=1 npx ng test --watch=false --include src/app/records/export-dialog.spec.ts --include src/app/records/record-page.spec.ts 2>&1 | grep -E "^ +Tests |Could not resolve|error TS|×" | sort -u | head -6)
~~~~

Expected:

~~~~text
✘ [ERROR] Could not resolve "./export-dialog"
~~~~

- [ ] **Step 3: The icon, the sizes and the styles**

In `client/src/app/shared/icon.ts`, replace:

~~~~ts

export type IconName =
  | 'alert' | 'archive' | 'arrow' | 'bold' | 'book' | 'cert' | 'check' | 'chev' | 'chevl' | 'code' | 'copy' | 'dash'
  | 'db' | 'dn' | 'down' | 'download' | 'edit' | 'ext' | 'eye' | 'eyeoff' | 'file' | 'filter' | 'history' | 'image'
  | 'italic' | 'key' | 'layers' | 'link' | 'list' | 'lock' | 'monitor' | 'moon' | 'olist' | 'plus' | 'retry' | 'search'
  | 'server' | 'sun' | 'systems' | 'template' | 'trash' | 'unlink' | 'up' | 'upload' | 'user' | 'x';
~~~~

with:

~~~~ts

export type IconName =
  | 'alert' | 'archive' | 'arrow' | 'bold' | 'book' | 'cert' | 'check' | 'chev' | 'chevl' | 'code' | 'copy' | 'dash'
  | 'db' | 'dn' | 'down' | 'download' | 'edit' | 'export' | 'ext' | 'eye' | 'eyeoff' | 'file' | 'filter' | 'history' | 'image'
  | 'italic' | 'key' | 'layers' | 'link' | 'list' | 'lock' | 'monitor' | 'moon' | 'olist' | 'plus' | 'retry' | 'search'
  | 'server' | 'sun' | 'systems' | 'template' | 'trash' | 'unlink' | 'up' | 'upload' | 'user' | 'x';
~~~~

In `client/src/app/shared/icon.ts`, replace:

~~~~ts
        @case ('down') { <svg:path d="M6 9l6 6 6-6"/> }
        @case ('download') { <svg:path d="M12 4v11M7 10l5 5 5-5"/><svg:path d="M4 15v4a1 1 0 0 0 1 1h14a1 1 0 0 0 1-1v-4"/> }
        @case ('edit') { <svg:path d="M4 20h4L19 9l-4-4L4 16v4z"/><svg:path d="M13.5 6.5l4 4"/> }
        @case ('ext') { <svg:path d="M14 4h6v6M20 4l-9 9M18 14v6H4V6h6"/> }
        @case ('eye') { <svg:path d="M2 12s3.6-7 10-7 10 7 10 7-3.6 7-10 7S2 12 2 12z"/><svg:circle cx="12" cy="12" r="3"/> }
        @case ('eyeoff') { <svg:path d="M3 3l18 18"/><svg:path d="M10.6 5.1A10 10 0 0 1 12 5c6.4 0 10 7 10 7a17 17 0 0 1-3 3.8M6.5 6.6A17 17 0 0 0 2 12s3.6 7 10 7a9.6 9.6 0 0 0 4.4-1.1"/> }
~~~~

with:

~~~~ts
        @case ('down') { <svg:path d="M6 9l6 6 6-6"/> }
        @case ('download') { <svg:path d="M12 4v11M7 10l5 5 5-5"/><svg:path d="M4 15v4a1 1 0 0 0 1 1h14a1 1 0 0 0 1-1v-4"/> }
        @case ('edit') { <svg:path d="M4 20h4L19 9l-4-4L4 16v4z"/><svg:path d="M13.5 6.5l4 4"/> }
        @case ('export') { <svg:path d="M12 15V3M7 8l5-5 5 5"/><svg:path d="M5 14v6h14v-6"/> }
        @case ('ext') { <svg:path d="M14 4h6v6M20 4l-9 9M18 14v6H4V6h6"/> }
        @case ('eye') { <svg:path d="M2 12s3.6-7 10-7 10 7 10 7-3.6 7-10 7S2 12 2 12z"/><svg:circle cx="12" cy="12" r="3"/> }
        @case ('eyeoff') { <svg:path d="M3 3l18 18"/><svg:path d="M10.6 5.1A10 10 0 0 1 12 5c6.4 0 10 7 10 7a17 17 0 0 1-3 3.8M6.5 6.6A17 17 0 0 0 2 12s3.6 7 10 7a9.6 9.6 0 0 0 4.4-1.1"/> }
~~~~

In `client/src/styles/tokens.css`, replace:

~~~~css
  --rtx-img-w: 480px;
}
~~~~

with:

~~~~css
  --rtx-img-w: 480px;
}

/* Sub-project 3a sizes, from the 3 samples (docs/design-samples/sub-project-3/, approved 2026-10-06). Nothing above is
   changed. */
:root {
  --xlabel-w: 300px;
  --fcard-k: 48px;
}
~~~~

In `client/src/styles.css`, replace:

~~~~css
@import './styles/files.css';
@import './styles/databases.css';
@import './styles/knowledge.css';
~~~~

with:

~~~~css
@import './styles/files.css';
@import './styles/databases.css';
@import './styles/knowledge.css';
@import './styles/exports.css';
~~~~

Create `client/src/styles/exports.css`:

~~~~css
/* =====================================================================
   SUB-PROJECT 3a: THE EXPORT DIALOG
   From the approved sample docs/design-samples/sub-project-3/export-dialog.html
   (its "SUB-PROJECT 3: EXPORTS" styles for the dialog; the on-call menu,
   bulk export and the Export theme page follow in 3c).
   ===================================================================== */

/* ---------------------------------------------------------------------
   FORMAT PLATES: one radio plate per format, its file type on a block
   (the 2c file plates), what it is good for, and a lamp when chosen.
   --------------------------------------------------------------------- */
.fmtpick { display: flex; flex-direction: column; gap: var(--s-1); border: 0; padding: 0; margin: 0; min-width: 0; }
.fmtpick > legend, .inclpick > legend { padding: 0; margin-bottom: var(--s-2); float: left; width: 100%; }
.fmtpick > legend + * { clear: both; }
.fcard {
  position: relative; display: grid; grid-template-columns: var(--fcard-k) minmax(0, 1fr) auto; gap: var(--s-0) var(--s-3); align-items: center;
  padding: var(--s-2) var(--s-3) var(--s-2) var(--s-2); border: var(--line) solid var(--c-steel); border-radius: var(--r-1); background: var(--c-raised); cursor: pointer;
}
.fcard input { position: absolute; opacity: 0; inset: 0; width: 100%; height: 100%; margin: 0; cursor: pointer; }
.fcard .ftype { width: var(--fcard-k); height: var(--cls-md); grid-row: 1 / span 2; font-size: var(--fs-2xs); }
.fcard__name { font-weight: 600; font-size: var(--fs-md); line-height: 1.25; display: flex; align-items: baseline; gap: var(--s-2); }
.fcard__ext { font: 400 var(--fs-mono-sm)/1 var(--f-mono); color: var(--c-steel); }
.fcard__good { grid-column: 2; font-size: var(--fs-sm); color: var(--c-steel); line-height: 1.35; }
.fcard__lamp { grid-column: 3; grid-row: 1 / span 2; width: var(--lamp); height: var(--lamp); border: var(--line) solid var(--c-steel); border-radius: var(--r-1); }
.fcard:hover { border-color: var(--c-ink); }
.fcard:has(input:checked) { border-color: var(--c-link); box-shadow: inset 0 0 0 var(--line) var(--c-link); background: var(--c-link-soft); }
.fcard:has(input:checked) .ftype { background: var(--c-block); color: var(--c-on-block); border-color: var(--c-block); }
.fcard:has(input:checked) .fcard__lamp { background: var(--c-amber); border-color: var(--c-amber-line); }
.fcard:has(input:checked) .fcard__good { color: var(--c-ink); }
.fcard:has(input:focus-visible) { outline: var(--line-2) solid var(--c-focus); outline-offset: var(--s-0); }
.fcard:has(input:disabled) { opacity: 0.6; cursor: default; }

/* ---------------------------------------------------------------------
   INCLUDE: one switch per part, with what it holds for this record
   --------------------------------------------------------------------- */
.inclpick { border: 0; padding: 0; margin: 0; min-width: 0; display: flex; flex-direction: column; }
.incl { display: grid; grid-template-columns: auto minmax(0, 1fr); gap: var(--s-0) var(--s-3); align-items: center; padding: var(--s-2) 0; border-top: var(--line) solid var(--c-hairline); }
.incl:last-of-type { border-bottom: var(--line) solid var(--c-hairline); }
.incl .switch { height: auto; grid-row: 1 / span 2; }
.incl__name { font-weight: 600; font-size: var(--fs-md); line-height: 1.3; display: flex; align-items: center; gap: var(--s-2); flex-wrap: wrap; }
.incl__sub { grid-column: 2; font-size: var(--fs-sm); color: var(--c-steel); line-height: 1.35; }
.incl__name .ico { color: var(--c-steel); }

/* ---------------------------------------------------------------------
   THE LABEL: what the file will contain, in the order it will contain it.
   A printed tag on a crate: strip, file name, one line per part, with a
   lamp lit for what goes in and an empty slot for what is left out.
   --------------------------------------------------------------------- */
.xgrid { display: grid; grid-template-columns: minmax(0, 1fr) var(--xlabel-w); gap: var(--s-5); align-items: start; }
.xopts { display: flex; flex-direction: column; gap: var(--s-5); min-width: 0; }
.xlabel { position: sticky; top: 0; border: var(--line-2) solid var(--c-plate-edge); border-radius: var(--r-2); background: var(--c-raised); overflow: hidden; min-width: 0; }
.xlabel__strip {
  display: flex; justify-content: space-between; align-items: center; gap: var(--s-2);
  padding: var(--s-1) var(--s-3); background: var(--c-block); color: var(--c-on-block);
  font: 700 var(--fs-3xs)/1.6 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase;
}
.xlabel__strip h3 { font: inherit; }
.xlabel__strip span { color: var(--c-on-block-dim); }
.xlabel__file { display: grid; grid-template-columns: auto minmax(0, 1fr); gap: var(--s-0) var(--s-2); align-items: center; padding: var(--s-3); border-bottom: var(--line) solid var(--c-hairline); background: var(--c-panel); }
.xlabel__file .ftype { grid-row: 1 / span 2; }
.xlabel__name { font: 500 var(--fs-mono)/1.35 var(--f-mono); overflow-wrap: anywhere; }
.xlabel__what { font-size: var(--fs-xs); color: var(--c-steel); }
.xlines { padding: var(--s-1) 0; }
.xline { display: grid; grid-template-columns: var(--s-5) minmax(0, 1fr); gap: 0 var(--s-1); padding: var(--s-1) var(--s-3); }
.xline__lamp { width: var(--lamp); height: var(--lamp); margin-top: var(--s-1); background: var(--c-ink); border: var(--line) solid var(--c-ink); border-radius: var(--r-1); }
.xline__t { font-size: var(--fs-sm); font-weight: 600; line-height: 1.35; }
.xline__d { grid-column: 2; font-size: var(--fs-xs); color: var(--c-steel); line-height: 1.4; }
.xline__d .mono { font-size: var(--fs-mono-sm); }
.xline.is-off .xline__lamp { background: transparent; border-style: dashed; border-color: var(--c-steel); }
.xline.is-off .xline__t { color: var(--c-steel); font-weight: 500; }
.xline.is-sens .xline__lamp { background: var(--c-amber); border-color: var(--c-amber-line); }
.xline.is-sens { background: var(--c-amber-soft); }
.xline.is-new { animation: flash 1.4s var(--ease); }
.xlabel__foot { display: flex; gap: var(--s-2); align-items: flex-start; padding: var(--s-2) var(--s-3); border-top: var(--line) solid var(--c-hairline); background: var(--c-panel); font-size: var(--fs-xs); color: var(--c-steel); }
.xlabel__foot .ico { margin-top: var(--s-0); }

/* The sensitive notice inside the dialog uses the 2b notice plate */
.notice--sens .notice__k { background: var(--c-amber); color: var(--c-on-amber); }
.notice--sens .notice__txt h3 { font: 600 var(--fs-md)/1.35 var(--f-body); }
.notice--sens .notice__txt p { max-width: none; }
.notice--sm .notice__k { min-width: 0; padding: var(--s-2) var(--s-3); }
.notice--sm .notice__k .ico { width: var(--icon-md); height: var(--icon-md); }
.notice--sm .notice__txt { padding: var(--s-2) var(--s-3); }
.notice--sm .notice__txt h3 { font: 600 var(--fs-md)/1.35 var(--f-body); }
.notice__txt h3:focus { outline: none; }

.xfoot__status { display: inline-flex; align-items: center; gap: var(--s-2); margin-right: auto; font-size: var(--fs-sm); color: var(--c-steel); }
.xfoot__status .mono { color: var(--c-ink); }
.xdlg fieldset.plain:disabled .fcard, .xdlg fieldset.plain:disabled .incl { opacity: 0.6; }

/* The record page's Export button */
.btn--export .ico { transform: translateY(calc(-1 * var(--line))); }

@media (max-width: 860px) {
  .xgrid { grid-template-columns: minmax(0, 1fr); }
  .xlabel { position: static; }
}
@media (max-width: 520px) {
  .fcard__good { font-size: var(--fs-xs); }
  .xfoot__status { width: 100%; }
  .modal--lg { width: calc(100vw - var(--s-4)); }
}
@media (forced-colors: active) {
  .fcard:has(input:checked) { outline: var(--line-3) solid Highlight; outline-offset: calc(-1 * var(--line-3)); }
  .fcard:has(input:checked) .fcard__lamp, .xline.is-sens .xline__lamp { forced-color-adjust: none; background: Highlight; border-color: Highlight; }
  .fcard:has(input:focus-visible) { outline: var(--line-2) solid CanvasText; outline-offset: var(--line-2); }
  .xline__lamp { forced-color-adjust: none; background: CanvasText; border-color: CanvasText; }
  .xline.is-off .xline__lamp { background: Canvas; border-color: GrayText; }
  .xlabel__strip { border-bottom: var(--line) solid; }
}

~~~~

- [ ] **Step 4: The dialog**

Create `client/src/app/records/export-dialog.ts`:

~~~~ts
import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, Injector, afterNextRender, computed, inject, input, signal, viewChild } from '@angular/core';
import type { Subscription } from 'rxjs';
import type { Attachment, KnowledgeEntry, LayoutField, RecordLink, RecordResponse } from '../api/types';
import { fileSize } from '../fields/types/attachment';
import { asArray } from '../fields/values';
import { CLOCK, isoDay } from '../shared/dates';
import { Icon } from '../shared/icon';
import { actionFailure } from '../shared/problems';
import { ToastService } from '../shared/toast.service';
import { Downloads, type ExportFormat, ExportService, exportStem } from './export.service';
import { type ShownSection, listOf } from './record-layout';

/** A format as the dialog offers it (the sample's format plates). */
interface FormatChoice {
  readonly value: ExportFormat;
  readonly label: string;
  readonly good: string;
  readonly what: string;
}

/** One line of the label: what goes in the file, in the order it goes in. */
interface LabelLine {
  readonly title: string;
  readonly detail: string;
  readonly on: boolean;
  readonly sensitive?: boolean;
  /** The detail is data (a schema id): set in the monospaced font. */
  readonly mono?: boolean;
}

type Part = 'components' | 'knowledge' | 'attachments' | 'sensitive';

type Phase = 'choose' | 'preparing' | 'done' | 'failed';

export const FORMATS: readonly FormatChoice[] = [
  { value: 'html', label: 'HTML', good: 'Good for reading in any browser, offline, and printing.', what: 'One file, readable offline and printable' },
  { value: 'md', label: 'Markdown', good: 'Good for a wiki or a Git repository.', what: 'Plain text with headings' },
  { value: 'json', label: 'JSON', good: 'Good for scripts, and for importing later.', what: 'The record as stored, schema vitals.export/v1' },
];

/** A field that holds secrets or certificates: what "Sensitive fields" adds (metadata only). */
export function isSensitiveField(field: Pick<LayoutField, 'type' | 'settings'>): boolean {
  return field.type === 'secret' || field.type === 'certificate' || listOf(field, 'secret') || listOf(field, 'certificate');
}

/** "1 certificate and 2 secrets", "3 secrets", or null. */
function sensitiveCount(certificates: number, secrets: number): string | null {
  const parts = [
    certificates > 0 ? `${certificates} ${certificates === 1 ? 'certificate' : 'certificates'}` : null,
    secrets > 0 ? `${secrets} ${secrets === 1 ? 'secret' : 'secrets'}` : null,
  ].filter((part): part is string => part !== null);
  return parts.length === 0 ? null : parts.join(' and ');
}

function count(n: number, one: string, many: string): string {
  return `${n} ${n === 1 ? one : many}`;
}

/**
 * Export (sub-project 3 spec 3a; the approved sample export-dialog.html), on a system's or a component's page, for
 * everyone who can read it. The person picks a format and what to include; the label beside the choices says what the
 * file will hold, in the order it will hold it, and under what name. Sensitive fields show the sample's notice. The file
 * is made by the API from the record as it is now and downloaded as a blob; a slow export can be stopped. After a
 * download the dialog stays open with "Download again"; a failure offers "Try again". Escape and the backdrop don't
 * close it while a file is being made.
 */
@Component({
  selector: 'app-export-dialog',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @let r = record();
    <dialog class="modal modal--lg xdlg" #dialog aria-labelledby="xd-title" (cancel)="refuseWhileBusy($event)" (close)="closed()">
      <form novalidate (submit)="submit($event)">
        <div class="modal__head">
          <h2 id="xd-title">Export {{ r.name }}</h2>
          <button class="btn btn--icon btn--quiet" type="button" [attr.aria-label]="busy() ? 'Stop' : 'Close'" (click)="cancel()"><app-icon name="x" /></button>
        </div>
        <div class="modal__body">
          <div class="notices">
            @if (phase() === 'done' && done(); as file) {
              <section class="notice notice--sm notice--go" aria-labelledby="xn-h">
                <div class="notice__k"><app-icon name="check" /><span class="notice__small">Done</span></div>
                <div class="notice__txt">
                  <h3 id="xn-h" tabindex="-1">Downloaded {{ file.fileName }} · {{ file.size }}</h3>
                  <p>Your browser saved it, usually in Downloads. The export is in the audit log{{ file.sensitive ? ', marked as including sensitive fields.' : '.' }} Change the format or options to make another.</p>
                </div>
              </section>
            }
            @if (phase() === 'failed') {
              <section class="notice notice--sm notice--err" aria-labelledby="xn-h">
                <div class="notice__k"><app-icon name="alert" /><span class="notice__small">Failed</span></div>
                <div class="notice__txt">
                  <h3 id="xn-h" tabindex="-1">The {{ chosen().label }} file couldn’t be made.</h3>
                  <p>{{ failure() }}</p>
                </div>
                <div class="notice__act"><button class="btn btn--sm" type="button" (click)="start()"><app-icon name="retry" size="xs" />Try again</button></div>
              </section>
            }
          </div>
          <div class="xgrid">
            <fieldset class="plain xopts" [disabled]="busy()">
              <fieldset class="fmtpick">
                <legend class="flabel">Format</legend>
                @for (f of formats; track f.value) {
                  <label class="fcard">
                    <input type="radio" name="xfmt" [value]="f.value" [checked]="format() === f.value" (change)="choose(f.value)" />
                    <span class="ftype" aria-hidden="true">{{ f.value }}</span>
                    <span class="fcard__name">{{ f.label }} <span class="fcard__ext">.{{ f.value }}</span></span>
                    <span class="fcard__good">{{ f.good }}</span>
                    <span class="fcard__lamp" aria-hidden="true"></span>
                  </label>
                }
              </fieldset>

              <fieldset class="inclpick">
                <legend class="flabel">Include</legend>
                @if (isSystem()) {
                  <div class="incl">
                    <button class="switch" type="button" role="switch" [attr.aria-checked]="components()" aria-labelledby="inc-comp" aria-describedby="inc-comp-d" (click)="toggle('components')"><span class="switch__track" aria-hidden="true"></span></button>
                    <span class="incl__name" id="inc-comp">Components</span>
                    <span class="incl__sub" id="inc-comp-d">{{ componentsText() }}</span>
                  </div>
                }
                <div class="incl">
                  <button class="switch" type="button" role="switch" [attr.aria-checked]="knowledge()" aria-labelledby="inc-kb" aria-describedby="inc-kb-d" (click)="toggle('knowledge')"><span class="switch__track" aria-hidden="true"></span></button>
                  <span class="incl__name" id="inc-kb">Knowledge entries</span>
                  <span class="incl__sub" id="inc-kb-d">{{ knowledgeText() }}</span>
                </div>
                <div class="incl">
                  <button class="switch" type="button" role="switch" [attr.aria-checked]="attachments()" aria-labelledby="inc-att" aria-describedby="inc-att-d" (click)="toggle('attachments')"><span class="switch__track" aria-hidden="true"></span></button>
                  <span class="incl__name" id="inc-att">Attachments</span>
                  <span class="incl__sub" id="inc-att-d">{{ attachmentsText() }}</span>
                </div>
                <div class="incl">
                  <button class="switch" type="button" role="switch" [attr.aria-checked]="sensitive()" aria-labelledby="inc-sens" aria-describedby="inc-sens-d" (click)="toggle('sensitive')"><span class="switch__track" aria-hidden="true"></span></button>
                  <span class="incl__name" id="inc-sens">Sensitive fields <app-icon name="lock" size="xs" /></span>
                  <span class="incl__sub" id="inc-sens-d">{{ sensitiveText() }}</span>
                </div>
              </fieldset>

              @if (sensitive()) {
                <section class="notice notice--sens notice--sm" #sensNotice aria-labelledby="sens-h">
                  <div class="notice__k"><app-icon name="lock" /><span class="notice__small">Sensitive</span></div>
                  <div class="notice__txt">
                    <h3 id="sens-h">Contains sensitive fields: secrets and certificates, metadata only.</h3>
                    <p>Names, vault locations, owners and expiry dates go in; a secret’s value never does. The file says so at the top, and the audit log records it.</p>
                  </div>
                </section>
              }
            </fieldset>

            <aside class="xlabel" aria-labelledby="xl-h">
              <div class="xlabel__strip"><h3 id="xl-h">In the file</h3><span>{{ chosen().label }}</span></div>
              <div class="xlabel__file">
                <span class="ftype ftype--img" aria-hidden="true">{{ extension() }}</span>
                <span class="xlabel__name">{{ fileName() }}</span>
                <span class="xlabel__what">{{ zipped() ? stem() + '.md and an attachments folder' : chosen().what }}</span>
              </div>
              <ol class="xlines">
                @for (line of lines(); track line.title) {
                  <li class="xline" [class.is-off]="!line.on" [class.is-sens]="line.sensitive" [class.is-new]="line.sensitive && justSensitive()">
                    <span class="xline__lamp" aria-hidden="true"></span>
                    <span class="xline__t">{{ line.title }}@if (!line.on) {<span class="sr-only">, left out</span>}</span>
                    <span class="xline__d" [class.mono]="line.mono">{{ line.detail }}</span>
                  </li>
                }
              </ol>
              <p class="xlabel__foot"><app-icon name="history" size="xs" /><span>Made from the record as it is now and logged in the audit log. VITALS keeps no copy.</span></p>
            </aside>
          </div>
        </div>
        <div class="modal__foot">
          <span class="xfoot__status" role="status">
            @if (busy()) {
              Making <span class="mono">{{ fileName() }}</span>
            }
          </span>
          <button class="btn" type="button" [class.btn--primary]="phase() === 'done'" (click)="cancel()">{{ cancelText() }}</button>
          <button class="btn" type="submit" #go [class.btn--primary]="phase() !== 'done'" [attr.aria-disabled]="busy()">
            @if (busy()) {
              <span class="spin" aria-hidden="true"><i></i><i></i><i></i></span><span>Preparing…</span>
            } @else {
              <app-icon name="download" /><span>{{ phase() === 'done' ? 'Download again' : 'Download ' + chosen().label }}</span>
            }
          </button>
        </div>
      </form>
    </dialog>
  `,
})
export class ExportDialog {
  private readonly exports = inject(ExportService);
  private readonly downloads = inject(Downloads);
  private readonly toasts = inject(ToastService);
  private readonly now = inject(CLOCK);
  private readonly injector = inject(Injector);
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');
  private readonly sensNotice = viewChild<ElementRef<HTMLElement>>('sensNotice');
  private readonly go = viewChild.required<ElementRef<HTMLButtonElement>>('go');

  /** The record on the page, its system for a component, and what the page shows of it. */
  readonly record = input.required<RecordResponse>();
  readonly system = input<RecordResponse | null | undefined>(null);
  readonly sections = input<readonly ShownSection[]>([]);
  readonly entries = input<readonly KnowledgeEntry[]>([]);
  readonly links = input<readonly RecordLink[]>([]);
  readonly files = input<readonly Attachment[]>([]);

  protected readonly formats = FORMATS;
  protected readonly format = signal<ExportFormat>('html');
  protected readonly components = signal(true);
  protected readonly knowledge = signal(true);
  protected readonly attachments = signal(true);
  protected readonly sensitive = signal(false);
  protected readonly justSensitive = signal(false);
  protected readonly phase = signal<Phase>('choose');
  protected readonly done = signal<{ fileName: string; size: string; sensitive: boolean } | null>(null);
  protected readonly failure = signal('');

  private running: Subscription | null = null;

  constructor() {
    inject(DestroyRef).onDestroy(() => this.running?.unsubscribe());
  }

  protected readonly busy = computed(() => this.phase() === 'preparing');
  protected readonly isSystem = computed(() => this.record().kind === 'system');
  protected readonly chosen = computed(() => FORMATS.find((f) => f.value === this.format())!);

  /** Markdown with attachments is a zip of the .md and an attachments folder. */
  protected readonly zipped = computed(() => this.format() === 'md' && this.attachments() && this.files().length > 0);
  protected readonly extension = computed(() => (this.zipped() ? 'zip' : this.format()));
  protected readonly stem = computed(() => exportStem(this.record().name, isoDay(this.now())));
  protected readonly fileName = computed(() => `${this.stem()}.${this.extension()}`);

  protected readonly cancelText = computed(() => ({ choose: 'Cancel', preparing: 'Stop', done: 'Close', failed: 'Cancel' })[this.phase()]);

  private readonly componentNames = computed(() => {
    const names: string[] = [];
    const walk = (nodes: RecordResponse['components']) => nodes.forEach((n) => (names.push(n.name), walk(n.children)));
    walk(this.record().components);
    return names;
  });

  private readonly images = computed(() => this.files().filter((f) => f.inline).length);

  /** The certificates and secrets an export would add: the record's own, and those of its components that the page knows of. */
  private readonly sensitiveCounts = computed(() => {
    const record = this.record();
    let certificates = 0;
    let secrets = 0;
    for (const field of record.layout.flatMap((s) => s.fields)) {
      const items = field.type === 'list' ? asArray(record.values[field.key]).length : record.values[field.key] ? 1 : 0;
      if (field.type === 'certificate' || listOf(field, 'certificate')) {
        certificates += items;
      } else if (field.type === 'secret' || listOf(field, 'secret')) {
        secrets += items;
      }
    }

    for (const item of record.expiring.filter((e) => e.recordId !== record.id)) {
      if (item.kind === 'certificate') {
        certificates++;
      } else if (item.kind === 'secret') {
        secrets++;
      }
    }

    return { certificates, secrets };
  });

  protected readonly componentsText = computed(() => {
    const n = this.componentNames().length;
    return n === 0 ? 'No components yet' : `${count(n, 'component', 'components')}, each with its own fields`;
  });

  protected readonly knowledgeText = computed(() => {
    const n = this.entries().length;
    return n === 0 ? 'No knowledge entries yet' : `${count(n, 'entry', 'entries')}, newest first${this.isSystem() ? ', including those on its components' : ''}`;
  });

  protected readonly attachmentsText = computed(() => {
    const total = this.files().length;
    const images = this.images();
    const others = total - images;
    if (total === 0) {
      return 'No attachments';
    }

    switch (this.format()) {
      case 'md':
        return `${total === 1 ? 'The file' : `All ${total} files`} in an attachments folder, in a .zip with the .md`;
      case 'json':
        return `Name, type, size and SHA-256 of ${total === 1 ? 'the file' : `all ${total} files`}; no file contents`;
      default:
        return [
          images > 0 ? `${images === 1 ? 'The image' : `${images} images`} inside the file` : null,
          others > 0 ? `${images > 0 ? count(others, 'other file', 'other files') : count(others, 'file', 'files')} listed by name` : null,
        ]
          .filter(Boolean)
          .join('; ');
    }
  });

  protected readonly sensitiveText = computed(() => {
    const { certificates, secrets } = this.sensitiveCounts();
    const what = sensitiveCount(certificates, secrets);
    return what ? `${what}: names, locations, owners and dates` : 'No certificates or secrets';
  });

  /** The label's lines (the sample's renderLabel): what the file holds, in its order, and what is left out. */
  protected readonly lines = computed<LabelLine[]>(() => {
    const record = this.record();
    const json = this.format() === 'json';
    const lines: LabelLine[] = [];
    const sensitive = this.sensitive();
    const hasSensitive = this.sensitiveCounts().certificates + this.sensitiveCounts().secrets > 0;
    if (json) {
      lines.push({ title: 'Envelope', detail: 'vitals.export/v1: when, by whom, and these options', on: true });
      if (sensitive) {
        lines.push({ title: 'Sensitive fields', detail: '"containsSensitive": true; metadata only, never a value', on: true, sensitive: true, mono: true });
      }

      lines.push({ title: 'The record', detail: 'Every field as stored, with its template version', on: true });
    } else {
      const classCode = record.kind === 'system' ? record.classCode : this.system()?.classCode;
      const pinned = record.layout.flatMap((s) => s.fields).filter((f) => f.pinned && record.values[f.key] != null).map((f) => f.label);
      lines.push({ title: 'Title block', detail: [classCode ? `Class ${classCode}` : 'Class', 'type, owner, review dates', ...pinned].join(', '), on: true });
      if (sensitive) {
        lines.push({ title: 'Sensitive notice', detail: this.format() === 'md' ? 'A quoted notice at the top' : 'At the top of the file', on: true, sensitive: true });
      }

      const sections = this.sections().filter((s) => sensitive || !s.groups.every((g) => (g.kind === 'grid' ? g.fields : [g.field]).every((f) => isSensitiveField(f.field))));
      if (sections.length > 0) {
        lines.push({ title: `${count(sections.length, 'section', 'sections')}, in template order`, detail: sections.map((s) => s.title).join(', '), on: true });
      }
    }

    if (this.isSystem()) {
      const names = this.componentNames();
      lines.push(this.components() ? { title: `Components · ${names.length}`, detail: names.join(', ') || 'None yet', on: true } : { title: 'Components', detail: 'Left out', on: false });
    }

    const entries = this.entries();
    lines.push(
      this.knowledge()
        ? { title: `Knowledge entries · ${entries.length}`, detail: entries.length === 0 ? 'None yet' : entries.length === 1 ? entries[0]!.displayNumber : `${entries[0]!.displayNumber} to ${entries.at(-1)!.displayNumber}, newest first`, on: true }
        : { title: 'Knowledge entries', detail: 'Left out', on: false },
    );
    const links = this.links();
    if (links.length > 0) {
      lines.push({ title: `Links · ${links.length}`, detail: links.map((l) => l.otherRecordName).join(', '), on: true });
    }

    const files = this.files();
    const images = this.images();
    const attachmentLine = {
      html: [images > 0 ? `${count(images, 'image', 'images')} inside the file` : null, files.length - images > 0 ? `${count(files.length - images, 'file', 'files')} listed by name` : null].filter(Boolean).join(' · '),
      md: `${count(files.length, 'file', 'files')} in attachments/${images > 0 ? `; ${images === 1 ? 'the image' : 'images'} linked in place` : ''}`,
      json: `${count(files.length, 'file', 'files')} as name, size and SHA-256`,
    }[this.format()];
    lines.push(this.attachments() ? { title: `Attachments · ${files.length}`, detail: files.length === 0 ? 'None yet' : attachmentLine, on: true } : { title: 'Attachments', detail: 'Left out', on: false });
    if (!sensitive && hasSensitive) {
      lines.push({ title: 'Certificates and secrets', detail: json ? 'Left out' : 'Left out; the file says so', on: false });
    }

    if (!json) {
      lines.push({ title: 'Export record', detail: 'Date, your name and these options', on: true });
    }

    return lines;
  });

  /** Opens with the sample's defaults: HTML, everything but sensitive fields, the chosen format focused. */
  open(): void {
    this.running?.unsubscribe();
    this.running = null;
    this.format.set('html');
    this.components.set(true);
    this.knowledge.set(true);
    this.attachments.set(true);
    this.sensitive.set(false);
    this.justSensitive.set(false);
    this.phase.set('choose');
    this.done.set(null);
    this.dialog().nativeElement.showModal();
    // Once the view shows the defaults, so the radio that has the focus is HTML's.
    afterNextRender(() => this.dialog().nativeElement.querySelector<HTMLInputElement>('input[name="xfmt"]:checked')?.focus(), { injector: this.injector });
  }

  protected choose(format: ExportFormat): void {
    this.format.set(format);
    this.settle();
  }

  protected toggle(part: Part): void {
    const target = { components: this.components, knowledge: this.knowledge, attachments: this.attachments, sensitive: this.sensitive }[part];
    target.update((on) => !on);
    this.justSensitive.set(part === 'sensitive' && this.sensitive());
    this.settle();
    if (part === 'sensitive' && this.sensitive()) {
      afterNextRender(() => this.sensNotice()?.nativeElement.scrollIntoView?.({ block: 'nearest' }), { injector: this.injector });
    }
  }

  /** A change of format or options starts afresh: the last download's or failure's notice goes. */
  private settle(): void {
    if (!this.busy()) {
      this.phase.set('choose');
    }
  }

  protected submit(event: Event): void {
    event.preventDefault();
    if (!this.busy()) {
      this.start();
    }
  }

  protected start(): void {
    const record = this.record();
    const sensitive = this.sensitive();
    this.phase.set('preparing');
    // "Try again" leaves with its notice: the focus goes to the button that now reads "Preparing…".
    this.focusGo();
    this.running = this.exports
      .export(
        record.id,
        {
          format: this.format(),
          includeComponents: this.isSystem() && this.components(),
          includeKnowledge: this.knowledge(),
          includeAttachments: this.attachments(),
          includeSensitive: sensitive,
        },
        this.fileName(),
      )
      .subscribe({
        next: (file) => {
          this.running = null;
          this.downloads.save(file);
          this.done.set({ fileName: file.fileName, size: fileSize(file.blob.size), sensitive });
          this.phase.set('done');
          this.focusNotice();
        },
        error: (error: unknown) => {
          this.running = null;
          this.failure.set(
            error instanceof HttpErrorResponse && error.status >= 500
              ? 'Something went wrong while building it, and nothing was downloaded. The error is logged for an Administrator. Try again; if it fails again, try another format.'
              : actionFailure(error, 'export this record'),
          );
          this.phase.set('failed');
          this.focusNotice();
        },
      });
  }

  /**
   * Cancel (and the Close button) closes; while a file is being made it is Stop, which stops the request, says nothing
   * was downloaded and gives the focus to Download.
   */
  protected cancel(): void {
    if (this.busy()) {
      this.stop();
      this.focusGo();
      return;
    }

    this.dialog().nativeElement.close();
  }

  private stop(): void {
    this.running?.unsubscribe();
    this.running = null;
    this.phase.set('choose');
    this.toasts.show('Stopped. Nothing was downloaded.');
  }

  /** Escape doesn't close the dialog while a file is being made: Stop does that (a browser may still close it, see closed()). */
  protected refuseWhileBusy(event: Event): void {
    if (this.busy()) {
      event.preventDefault();
    }
  }

  /** Closed while a file was being made (a browser lets a second Escape through): the export stops, and says so. */
  protected closed(): void {
    if (this.busy()) {
      this.stop();
    }

    this.phase.set('choose');
  }

  private focusGo(): void {
    afterNextRender(() => this.go().nativeElement.focus(), { injector: this.injector });
  }

  private focusNotice(): void {
    afterNextRender(() => this.dialog().nativeElement.querySelector<HTMLElement>('#xn-h')?.focus(), { injector: this.injector });
  }
}
~~~~

- [ ] **Step 5: Export in the toolbar**

In `client/src/app/records/record-page.ts`, replace:

~~~~ts
import { ToastService } from '../shared/toast.service';
import { ArchiveDialog } from './archive-dialog';
import { DatabaseRack, type RackDatabase } from './database-rack';
import { connectTo, dependents, inBatches, instanceText, isDatabase, isDatabaseServer, needingSystems, stepsIn } from './databases';
import { CreateDialog } from './create-dialog';
import { KnowledgeDialog } from './knowledge-dialog';
~~~~

with:

~~~~ts
import { ToastService } from '../shared/toast.service';
import { ArchiveDialog } from './archive-dialog';
import { DatabaseRack, type RackDatabase } from './database-rack';
import { ExportDialog } from './export-dialog';
import { connectTo, dependents, inBatches, instanceText, isDatabase, isDatabaseServer, needingSystems, stepsIn } from './databases';
import { CreateDialog } from './create-dialog';
import { KnowledgeDialog } from './knowledge-dialog';
~~~~

In `client/src/app/records/record-page.ts`, replace:

~~~~ts
 */
@Component({
  selector: 'app-record-page',
  imports: [AddLinkDialog, ArchiveDialog, AttachmentsPanel, ComponentsTable, CreateDialog, DatabaseRack, DeleteFileDialog, Icon, KnowledgeDialog, KnowledgeEntries, LinksList, OnCall, RecordPlate, RecordSection, RemoveLinkDialog, ReviewDialog, RouterLink],
  // The field types (and every display) load with the record screens, not with the sign-in page.
  providers: [provideFieldTypes(), { provide: RecordContext, useExisting: forwardRef(() => RecordPage) }],
  changeDetection: ChangeDetectionStrategy.OnPush,
~~~~

with:

~~~~ts
 */
@Component({
  selector: 'app-record-page',
  imports: [AddLinkDialog, ArchiveDialog, AttachmentsPanel, ComponentsTable, CreateDialog, DatabaseRack, DeleteFileDialog, ExportDialog, Icon, KnowledgeDialog, KnowledgeEntries, LinksList, OnCall, RecordPlate, RecordSection, RemoveLinkDialog, ReviewDialog, RouterLink],
  // The field types (and every display) load with the record screens, not with the sign-in page.
  providers: [provideFieldTypes(), { provide: RecordContext, useExisting: forwardRef(() => RecordPage) }],
  changeDetection: ChangeDetectionStrategy.OnPush,
~~~~

In `client/src/app/records/record-page.html`, replace:

~~~~html
            <button class="btn" type="button" (click)="createDialog.open()"><app-icon name="plus" />Add component</button>
          }
          <button class="btn" type="button" (click)="knowledgeDialog.open()"><app-icon name="plus" />Add knowledge entry</button>
          <a class="btn btn--primary" [routerLink]="['/' + (r.kind === 'system' ? 'systems' : 'components'), r.id, 'edit']"><app-icon name="edit" />Edit</a>
        }
      </div>
~~~~

with:

~~~~html
            <button class="btn" type="button" (click)="createDialog.open()"><app-icon name="plus" />Add component</button>
          }
          <button class="btn" type="button" (click)="knowledgeDialog.open()"><app-icon name="plus" />Add knowledge entry</button>
        }
        <button class="btn btn--export" type="button" aria-haspopup="dialog" (click)="exportDialog.open()"><app-icon name="export" />Export</button>
        @if (canEdit() && !r.isArchived) {
          <a class="btn btn--primary" [routerLink]="['/' + (r.kind === 'system' ? 'systems' : 'components'), r.id, 'edit']"><app-icon name="edit" />Edit</a>
        }
      </div>
~~~~

In `client/src/app/records/record-page.html`, replace:

~~~~html
    <app-remove-link-dialog #removeLinkDialog [record]="r" [system]="parentSystem()" (removed)="linkRemoved($event)" />
    <app-delete-file-dialog #deleteFileDialog [record]="r" (deleted)="fileDeleted($event)" />
    <app-knowledge-dialog #knowledgeDialog [record]="r" (saved)="entrySaved($event, !knowledgeDialog.wasEditing)" />
    <app-create-dialog #createDialog kind="component" [system]="r.kind === 'system' ? r : (parentSystem() ?? null)" [parentId]="r.kind === 'component' ? r.id : null" />

    @if (lookups.failed()) {
~~~~

with:

~~~~html
    <app-remove-link-dialog #removeLinkDialog [record]="r" [system]="parentSystem()" (removed)="linkRemoved($event)" />
    <app-delete-file-dialog #deleteFileDialog [record]="r" (deleted)="fileDeleted($event)" />
    <app-knowledge-dialog #knowledgeDialog [record]="r" (saved)="entrySaved($event, !knowledgeDialog.wasEditing)" />
    <app-export-dialog #exportDialog [record]="r" [system]="parentSystem()" [sections]="sections()" [entries]="entryList()" [links]="linkList()" [files]="attachments()" />
    <app-create-dialog #createDialog kind="component" [system]="r.kind === 'system' ? r : (parentSystem() ?? null)" [parentId]="r.kind === 'component' ? r.id : null" />

    @if (lookups.failed()) {
~~~~

- [ ] **Step 6: Run the tests, lint and the build**

Run:

~~~~bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error" && npm run build 2>&1 | grep -E "index.html|eval|WARNING")
~~~~

Expected:

~~~~text
      Tests  598 passed (598)
All files pass linting.
index.html has no inline scripts or event handlers.
No script uses eval or new Function.
~~~~

- [ ] **Step 7: Commit**

Commit:

~~~~bash
git add client/src/app/records/export-dialog.ts client/src/app/records/export-dialog.spec.ts client/src/styles/exports.css
git add client/src/app/records/record-page.ts client/src/app/records/record-page.html client/src/app/records/record-page.spec.ts client/src/app/shared/icon.ts client/src/styles/tokens.css client/src/styles.css
git commit -m "feat(client): the export dialog, on every record page

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
~~~~

---

### Task 10: End-to-end: Harbor HR exported, and the dialog's accessibility

Spec 3 §6. Harbor HR exported as HTML with sensitive fields: the download's name, the file's policy, the notice, the
stored-value slot, the embedded diagram, no script and no secret value; then the file opened from disk, offline, with
its fonts and nothing requested from elsewhere. Markdown with attachments comes as a `.zip` and JSON as the v1
envelope. Axe checks the dialog, with the sensitive notice showing, in light and dark; the screenshots add the dialog
at both widths and in both themes.

**Files:**
- Create: `client/e2e/exports.spec.ts`
- Modify: `client/e2e/screens.spec.ts`

- [ ] **Step 1: Write the tests**

Create `client/e2e/exports.spec.ts`:

~~~~ts
import { readFileSync } from 'node:fs';
import { type Page, expect, test } from '@playwright/test';
import { SAMPLE_SECRET, chooseTheme, expectAccessible, openHarbor, signIn } from './support';

/** Opens Harbor HR's export dialog from its toolbar. */
async function openExport(page: Page) {
  await openHarbor(page);
  await page.locator('.toolbar').getByRole('button', { name: 'Export' }).click();
  const dialog = page.getByRole('dialog', { name: 'Export Harbor HR' });
  await expect(dialog).toBeVisible();
  return dialog;
}

test('export: Harbor HR as one HTML file, made from the record, with no secret value in it', async ({ page }, testInfo) => {
  await signIn(page);
  const dialog = await openExport(page);
  await expect(dialog.locator('.xlabel__name')).toHaveText(/^Harbor-HR-\d{4}-\d{2}-\d{2}\.html$/);
  await dialog.getByRole('switch', { name: 'Sensitive fields' }).click();
  await expect(dialog.getByRole('heading', { name: 'Contains sensitive fields: secrets and certificates, metadata only.' })).toBeVisible();

  const [download] = await Promise.all([page.waitForEvent('download'), dialog.getByRole('button', { name: 'Download HTML' }).click()]);

  expect(download.suggestedFilename()).toMatch(/^Harbor-HR-\d{4}-\d{2}-\d{2}\.html$/);
  const html = readFileSync((await download.path())!, 'utf8');
  expect(html).toContain('<h1 id="doc-title">Harbor HR</h1>');
  expect(html).toContain(`<meta http-equiv="Content-Security-Policy" content="default-src 'none'; style-src 'unsafe-inline'; img-src data:; font-src data:; form-action 'none'; base-uri 'none'">`);
  expect(html).toContain('Contains sensitive fields: secrets and certificates (metadata only)');
  expect(html).toContain('Value stored in VITALS');
  expect(html).toContain('src="data:image/png;base64,');
  expect(html).not.toContain('<script');
  expect(html).not.toContain(SAMPLE_SECRET);
  await expect(dialog.getByRole('heading', { name: new RegExp(`^Downloaded ${download.suggestedFilename().replace(/\./g, '\\.')} · \\d+ KB$`) })).toBeFocused();
  await expect(dialog.getByRole('button', { name: 'Download again' })).toBeVisible();

  // The file reads on its own, offline: opened from disk, the export's own policy lets nothing load from elsewhere.
  const saved = testInfo.outputPath(download.suggestedFilename());
  await download.saveAs(saved);
  const file = await page.context().newPage();
  const requests: string[] = [];
  file.on('request', (request) => {
    if (!request.url().startsWith('file:') && !request.url().startsWith('data:')) {
      requests.push(request.url());
    }
  });
  await file.goto(`file://${saved}`);
  await expect(file.getByRole('heading', { level: 1, name: 'Harbor HR' })).toBeVisible();
  await expect(file.locator('.d-sec .d-h2').first()).toHaveText('01Overview');
  expect(await file.evaluate(() => document.fonts.check('700 46px "Barlow Condensed"'))).toBe(true);
  expect(requests).toEqual([]);
  await file.close();
});

test('export: Markdown with attachments comes as a .zip, and JSON as the v1 envelope', async ({ page }) => {
  await signIn(page);
  const dialog = await openExport(page);

  await dialog.getByRole('radio', { name: /Markdown/ }).check();
  const [zip] = await Promise.all([page.waitForEvent('download'), dialog.getByRole('button', { name: 'Download Markdown' }).click()]);
  expect(zip.suggestedFilename()).toMatch(/^Harbor-HR-\d{4}-\d{2}-\d{2}\.zip$/);
  expect(readFileSync((await zip.path())!).subarray(0, 2).toString('latin1')).toBe('PK');

  await dialog.getByRole('radio', { name: /JSON/ }).check();
  const [json] = await Promise.all([page.waitForEvent('download'), dialog.getByRole('button', { name: 'Download JSON' }).click()]);
  const envelope = JSON.parse(readFileSync((await json.path())!, 'utf8')) as { schema: string; record: { name: string }; containsSensitive: boolean };
  expect([envelope.schema, envelope.record.name, envelope.containsSensitive]).toEqual(['vitals.export/v1', 'Harbor HR', false]);
});

for (const theme of ['Light', 'Dark'] as const) {
  test(`the export dialog meets WCAG 2.2 A and AA in ${theme}`, async ({ page }) => {
    await signIn(page);
    await chooseTheme(page, theme);
    const dialog = await openExport(page);
    await dialog.getByRole('switch', { name: 'Sensitive fields' }).click();
    await expect(dialog.locator('.notice--sens')).toBeVisible();

    await expectAccessible(page);
  });
}
~~~~

In `client/e2e/screens.spec.ts`, replace:

~~~~ts
import { addDevelopedVersion2, chooseTheme, openCluster, openEdit, openHarbor, openPayrollFeed, signIn } from './support';

/**
 * Pictures of every 2a, 2b and 2c screen, wide and on a phone, light and dark, in e2e-screenshots/, to put beside the
 * approved samples in docs/design-samples/sub-project-2a/, sub-project-2b/ and sub-project-2c/. Nothing is compared
 * automatically.
 */
const folder = 'e2e-screenshots';
~~~~

with:

~~~~ts
import { addDevelopedVersion2, chooseTheme, openCluster, openEdit, openHarbor, openPayrollFeed, signIn } from './support';

/**
 * Pictures of every 2a, 2b, 2c and 3a screen, wide and on a phone, light and dark, in e2e-screenshots/, to put beside the
 * approved samples in docs/design-samples/sub-project-2a/, sub-project-2b/, sub-project-2c/ and sub-project-3/. Nothing
 * is compared automatically.
 */
const folder = 'e2e-screenshots';
~~~~

In `client/e2e/screens.spec.ts`, replace:

~~~~ts
      await expect(page.getByRole('option').first()).toBeVisible();
    },
  },
];

const sizes = [
~~~~

with:

~~~~ts
      await expect(page.getByRole('option').first()).toBeVisible();
    },
  },
  {
    name: 'export-dialog',
    open: async (page) => {
      await openHarbor(page);
      await page.locator('.toolbar').getByRole('button', { name: 'Export' }).click();
      await page.getByRole('dialog', { name: 'Export Harbor HR' }).getByRole('switch', { name: 'Sensitive fields' }).click();
      await expect(page.locator('.notice--sens')).toBeVisible();
    },
  },
];

const sizes = [
~~~~

- [ ] **Step 2: Run them**

Run:

~~~~bash
(cd client && npx playwright test e2e/exports.spec.ts 2>&1 | grep -E "^ +[0-9]+ (passed|failed)" | sed -E "s/ \([0-9.]+m?s?\)//")
~~~~

Expected:

~~~~text
  4 passed
~~~~

The tests depend on Tasks 8 and 9 and the API of plan 3a-1, so they pass at once; to see them fail, run them on the commit before Task 9 (no Export button) and they time out finding it.

- [ ] **Step 3: Put the screenshots beside the samples**

Run:

~~~~bash
(cd client && npx playwright test e2e/screens.spec.ts 2>&1 | grep -E "^ +[0-9]+ (passed|failed)" | sed -E "s/ \([0-9.]+m?s?\)//"; ls e2e-screenshots | grep export)
~~~~

Expected:

~~~~text
  4 passed
export-dialog-1440-dark.png
export-dialog-1440-light.png
export-dialog-390-dark.png
export-dialog-390-light.png
~~~~

Open `client/e2e-screenshots/export-dialog-1440-light.png`, `-dark.png` and `-390-light.png` beside `docs/design-samples/sub-project-3/export-dialog.html` (its "Sensitive on" state, the theme switch, and a 390 px window), and the HTML file the first test saved (`client/e2e-results/…/Harbor-HR-….html`) beside `exported-system.html`, on screen and in the browser's print preview. No sign-off is needed (Michael, 2026-10-05); they are there to look at.

- [ ] **Step 4: Commit**

Commit:

~~~~bash
git add client/e2e/exports.spec.ts client/e2e/screens.spec.ts
git commit -m "test(e2e): exports as HTML, Markdown and JSON, and the export dialog in light and dark

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
~~~~

---

### Task 11: README and design log

The README says what exports do, how to make one from a script, and how the golden files are written again; the design
log gets the sub-project 3a section with Decisions 1 to 15 and what is accepted for now.

**Files:**
- Modify: `README.md`, `docs/design-log.md`

- [ ] **Step 1: The README**

In `README.md`, replace:

~~~~markdown
curl -s -b jar "$B/records/lookup?q=hrsql" | jq '.[] | {name, match, host: .host.name, source: .host.source}'
```

## The Angular client

`client/` is the Angular app (Angular 22: standalone components, signals, zoneless, strict TypeScript, Vitest for unit tests). It has the sign-in page, the signed-in frame (the rail, and the top bar with the theme switch, the user and "Sign out") and the reading screens: the Systems list (the start page), each system's and component's page with its on-call panel, revealing a secret value (Editors and Administrators), Mark reviewed, and the Knowledge list. Editors and Administrators also get the editing screens: New system and Add component, the edit page (`/systems/{id}/edit`, `/components/{id}/edit`), adding a field to one record, the review of someone else's changes after a conflict, the template update and Archive and Restore. On a record's page they also add and edit knowledge entries, upload, show and delete files, and add and remove links with the record picker, which finds systems, components and databases by name and records by host name. A database server's page shows its databases and the systems that need them. Dashboard and Search are placeholders until sub-projects 5 and 4. Its look follows the approved design, Direction A (`docs/design-samples/direction-a-nameplate.html`): `client/src/styles/tokens.css` holds the design's tokens, in light and dark (dark follows the system, or `<html data-theme="dark">`), and the fonts (Barlow Condensed, Martian Mono and Public Sans, under the SIL Open Font License) are installed from npm and served by VITALS itself.

From `client/`:
~~~~

with:

~~~~markdown
curl -s -b jar "$B/records/lookup?q=hrsql" | jq '.[] | {name, match, host: .host.name, source: .host.source}'
```

## Exports

Everyone who can read a system or component can export it, as one stand-alone HTML file, as Markdown (a `.zip` with an `attachments/` folder when attachments are included) or as JSON (schema `vitals.export/v1`, published at `GET exports/schema/v1`). An export is made from the record as it is now, downloaded and never kept; the audit log records who exported what, in which format and with which options. Components (for a system), knowledge entries and attachments are included unless left out; sensitive fields (secrets and certificates, metadata only) only when asked for, and then the file says so at the top. A secret's value is never exported: a secret says only whether a value is stored in VITALS.

```bash
curl -s -b jar -H "X-XSRF-TOKEN: $(token)" -H "Content-Type: application/json" -d '{"format":"json","includeSensitive":false}' -o harbor.json $B/records/$ID/export
curl -s -b jar -H "X-XSRF-TOKEN: $(token)" -H "Content-Type: application/json" -d '{"format":"html"}' -OJ $B/records/$ID/export
curl -s -b jar $B/exports/schema/v1 > vitals.export.v1.schema.json
```

The HTML file carries its own styles, the app's fonts and the record's images (PNG, JPEG, GIF and WebP, up to 5 MB each and 25 MB in all; SVG never), and a Content-Security-Policy that lets it run no script and load nothing from elsewhere. It reads the same offline, and prints with a running head, page numbers and, when it holds sensitive fields, a notice on every page. Its look is the approved sample `docs/design-samples/sub-project-3/exported-system.html`, in the default export theme (Direction A, Letter paper); times are in UTC.

## The Angular client

`client/` is the Angular app (Angular 22: standalone components, signals, zoneless, strict TypeScript, Vitest for unit tests). It has the sign-in page, the signed-in frame (the rail, and the top bar with the theme switch, the user and "Sign out") and the reading screens: the Systems list (the start page), each system's and component's page with its on-call panel, revealing a secret value (Editors and Administrators), Mark reviewed, and the Knowledge list. Editors and Administrators also get the editing screens: New system and Add component, the edit page (`/systems/{id}/edit`, `/components/{id}/edit`), adding a field to one record, the review of someone else's changes after a conflict, the template update and Archive and Restore. Everyone can export a record from its page (Export, beside Edit). On a record's page Editors and Administrators also add and edit knowledge entries, upload, show and delete files, and add and remove links with the record picker, which finds systems, components and databases by name and records by host name. A database server's page shows its databases and the systems that need them. Dashboard and Search are placeholders until sub-projects 5 and 4. Its look follows the approved design, Direction A (`docs/design-samples/direction-a-nameplate.html`): `client/src/styles/tokens.css` holds the design's tokens, in light and dark (dark follows the system, or `<html data-theme="dark">`), and the fonts (Barlow Condensed, Martian Mono and Public Sans, under the SIL Open Font License) are installed from npm and served by VITALS itself.

From `client/`:
~~~~

In `README.md`, replace:

~~~~markdown
| `npm run generate:api` | Regenerates `src/app/api/schema.d.ts` from the OpenAPI document. |
| `npm run check:api` | Fails when `src/app/api/schema.d.ts` is out of date with the API. |
| `npm run e2e:install` | Installs the browser the end-to-end tests use (Chromium, for Playwright). Once per machine, and after Playwright is upgraded. |
| `npm run e2e` | The end-to-end tests (Playwright): starts VITALS with `dotnet run` on data of its own, signs in as the development administrator and walks through the screens (reading; creating, editing and saving a system, with a refused value and a conflict; links, a database server, knowledge entries, uploads and an image in rich text), with axe accessibility checks in light and dark. Pictures of every screen land in `client/e2e-screenshots/`. |

The end-to-end tests need ports 5180 and 4200 free (stop your own `dotnet run` first). They never touch your database, attachments, user-secrets or `~/.aspnet`: `e2e/start-vitals.mjs` gives the run a new temporary folder with its own SQLite database, attachments folder, secret key and home folder, and removes it afterwards. The browser goes where Playwright keeps browsers (`PLAYWRIGHT_BROWSERS_PATH`, or its default cache folder).
~~~~

with:

~~~~markdown
| `npm run generate:api` | Regenerates `src/app/api/schema.d.ts` from the OpenAPI document. |
| `npm run check:api` | Fails when `src/app/api/schema.d.ts` is out of date with the API. |
| `npm run e2e:install` | Installs the browser the end-to-end tests use (Chromium, for Playwright). Once per machine, and after Playwright is upgraded. |
| `npm run e2e` | The end-to-end tests (Playwright): starts VITALS with `dotnet run` on data of its own, signs in as the development administrator and walks through the screens (reading; creating, editing and saving a system, with a refused value and a conflict; links, a database server, knowledge entries, uploads and an image in rich text; exports as HTML, Markdown and JSON), with axe accessibility checks in light and dark. Pictures of every screen land in `client/e2e-screenshots/`. |

The end-to-end tests need ports 5180 and 4200 free (stop your own `dotnet run` first). They never touch your database, attachments, user-secrets or `~/.aspnet`: `e2e/start-vitals.mjs` gives the run a new temporary folder with its own SQLite database, attachments folder, secret key and home folder, and removes it afterwards. The browser goes where Playwright keeps browsers (`PLAYWRIGHT_BROWSERS_PATH`, or its default cache folder).
~~~~

In `README.md`, replace:

~~~~markdown
npm run e2e:install && npm run e2e
```

The .NET tests need no Node.js and never start the Angular dev server. The client's commands need `npm ci` once; the end-to-end tests need .NET and Node.js, and a browser installed once with `npm run e2e:install`.

## Database migrations
~~~~

with:

~~~~markdown
npm run e2e:install && npm run e2e
```

The .NET tests need no Node.js and never start the Angular dev server. The Markdown and HTML exports of Harbor HR and SQLCLUS01 are compared with golden files in `tests/Vitals.Export.Tests/Golden/`; when a change to an export is meant, write them again with `VITALS_UPDATE_GOLDEN=1 dotnet test tests/Vitals.Export.Tests --filter Golden` and review the diff. The client's commands need `npm ci` once; the end-to-end tests need .NET and Node.js, and a browser installed once with `npm run e2e:install`.

## Database migrations
~~~~

In `README.md`, replace:

~~~~markdown

| Path | What it holds |
|---|---|
| `src/Vitals.Core` | Field types, templates, record documents, validation. No database or web code. |
| `src/Vitals.Data` | EF Core DbContext (with ASP.NET Core Identity), entities and domain services (systems and components, knowledge entries, reviews, links, templates, lookups, settings, user preferences, secret values, attachments and the audit log). |
| `src/Vitals.Data.Sqlite`, `src/Vitals.Data.SqlServer` | Migrations for each database provider. |
| `src/Vitals.Api` | ASP.NET Core host: sign-in, roles, antiforgery, the HTTP endpoints, and the published Angular client. |
| `client/` | The Angular client. |
~~~~

with:

~~~~markdown

| Path | What it holds |
|---|---|
| `src/Vitals.Core` | Field types, templates, record documents, validation, and the export document every format renders. No database or web code. |
| `src/Vitals.Data` | EF Core DbContext (with ASP.NET Core Identity), entities and domain services (systems and components, knowledge entries, reviews, links, templates, lookups, settings, user preferences, secret values, attachments and the audit log). |
| `src/Vitals.Export` | The export renderers (HTML, Markdown, JSON), the JSON export's schema, and the fonts HTML exports embed (SIL Open Font License, licences beside them). |
| `src/Vitals.Data.Sqlite`, `src/Vitals.Data.SqlServer` | Migrations for each database provider. |
| `src/Vitals.Api` | ASP.NET Core host: sign-in, roles, antiforgery, the HTTP endpoints, and the published Angular client. |
| `client/` | The Angular client. |
~~~~

- [ ] **Step 2: The design log**

In `docs/design-log.md`, replace:

~~~~markdown
- The lookup's escaping of LIKE wildcards is tested on SQLite; on SQL Server it rests on EF's translation.
- The end-to-end tests share one database and run in file order: the knowledge flow adds a seventh entry to Harbor HR after the reading flow has counted six.

~~~~

with:

~~~~markdown
- The lookup's escaping of LIKE wildcards is tested on SQLite; on SQL Server it rests on EF's translation.
- The end-to-end tests share one database and run in file order: the knowledge flow adds a seventh entry to Harbor HR after the reading flow has counted six.

## 2026-10-06: Sub-project 3a (exports: the document model, JSON, Markdown, HTML and the export dialog)

**One export document, built from the stored record, and one renderer per format.** `Vitals.Core` holds the model (`ExportDocument`: a title block, then sections of blocks: paragraphs, rich-text headings, lists, code, quotes, label-and-value rows, tables, certificate and secret cards, images, file lists, components and knowledge entries). `Vitals.Data`'s `ExportBuilder` builds it, and the stored data JSON writes, from the record service, knowledge entries, links and attachments. The new `Vitals.Export` project holds the renderers (`HtmlRenderer`, `MarkdownRenderer`, `JsonExporter`), which see only the model and the theme. There is no page-break block: none is forced, and a heading keeps with what follows it. *Why:* sub-project 3 spec 4; Word and PDF (3b) render the same document.

**Each field type exports its own values** (`IFieldType.Export(value, definition, context)`, in the order of the type's other methods): a label and its value by default; servers and contacts as the sample's tables (servers grouped by environment, in the template's chosen columns that any server fills); certificates and secrets as cards, only with sensitive fields; other lists one item a line; a table field its table under its label. Pinned fields go in the title block, and a section that is just one rich text reads as prose, as on the record page. *Why:* spec 3 section 4; adding a field type means one more `Export`.

**Rich text is sanitized again and turned into blocks.** Only the stored subset survives; its h3 and h4 become the text's own two heading levels (Markdown `#####`/`######`, HTML h5/h6); links keep http, https and mailto; an `attachment:` link becomes its text and the file's name; an `attachment:` image shows only when it is one of the record's own images, otherwise its alt text. *Why:* spec 3 section 5.

**Sensitive fields are secrets and certificates, alone or in a list.** Left out, they are absent from every format (JSON included); the document shows the sample's "left out" plate where their first section would be, and the contents say so. Included, every format but JSON shows the notice at the top, the printed HTML repeats it in every page's header, JSON sets `containsSensitive`, and a secret says "Value stored in VITALS" or "No value stored" (`hasStoredValue` in JSON, the API's own name for it). The builder never reads a secret's value; a test seeds one and looks for it in every format. *Why:* spec 3 sections 2 and 5.

**Attachments.** HTML carries PNG, JPEG, GIF and WebP images as `data:` URIs, up to 5 MB each and 25 MB in all; the rest, and images past a cap, are listed by name ("Too large for this file; in VITALS"). Markdown with attachments is a `.zip` of the `.md` and `attachments/` (every file, up to 25 MB in all; names made safe and unique), with images linked in place. JSON lists metadata with each file's SHA-256, never content. A file whose size isn't the size its row says is left out. Images in rich text follow the Attachments choice. *Why:* spec 3 sections 3a and 5.

**JSON is the record as stored, in a versioned envelope** (`schema`, `exportedAt`, `exportedBy`, `options`, `containsSensitive`, `record`, and `components`, `knowledgeEntries` and `attachments` when chosen, `links` always). Its JSON Schema (draft-07, `src/Vitals.Export/Json/vitals.export.v1.schema.json`) is served at `GET exports/schema/v1`, and every export in the tests is checked against it with NJsonSchema (MIT; JsonSchema.Net was not taken: its licence is the Open Source Maintenance Fee EULA). *Why:* spec 3 section 3a; a later import can rely on it.

**HTML is one file in the approved sample's look.** Its stylesheet is the sample's export theme stylesheet (`export.css`), with the theme's accent and fonts and `@page` rules written per export (CSS strings escaped); the app's fonts are embedded as latin WOFF2 (nine faces, about 145 KB, from @fontsource, SIL Open Font License); a Content-Security-Policy meta allows no script, no requests, no forms and no base address. `ExportTheme.Default` is Direction A with no organization, on Letter paper, so 3c only adds the theme page. Times are UTC ("Oct 3, 2026 at 14:32 UTC"): the server doesn't know the reader's time zone. *Why:* spec 3 sections 3a and 7a.

**Markdown escapes every piece of text.** Characters that could start markup (the backslash, the backtick, `* _ [ ] < > | ~ & ! $ #`) are backslash-escaped, line starts that would make a list, heading or code block are escaped, code spans and fences are longer than any backtick run inside, and link targets are the checked address. *Why:* spec 3 section 5.

**File names, the endpoint and the audit event.** A file is named after the record (ASCII letters and digits, accents dropped, at most 80 characters), the UTC day and the extension: `Harbor-HR-2026-10-06.html`. `POST records/{id}/export` is open to Readers, a POST so it passes the antiforgery check and shares the rate limit of changes; a missing or unknown format is a 400 at `format`, an unknown member a 400 at its name, an unknown record a 404, and a file that can't be made is logged and answered with a 500 whose title says to try again. The file is an attachment, never cached (`no-store`). Each export writes an `Export` audit event (the record, the format, the file name and the options) once the file is made. *Why:* spec 3 sections 3a, 4 and 5.

**The export dialog** (everyone who can read the record, from Export beside Edit) follows the approved sample: format plates (HTML, Markdown, JSON; Word and PDF in 3b), Include switches with what each holds on this record, the sensitive notice, and the label of what the file will hold, in its order, under its name. The file comes through HttpClient as a blob, so the antiforgery header goes with it; a problem sent as a blob is read as JSON, so a stale token is retried and the dialog can say what failed. A slow export can be stopped (Stop, or the Close button, while it is made); after a download the dialog stays open with "Download again". The download is saved as plain bytes (`application/octet-stream`). *Why:* spec 3 sections 3a, 4 and 7a.

**Accepted for now (3a):**
- An export is built in memory: an HTML file with 25 MB of images needs several times that while it is made.
- The dialog counts a component's certificates and secrets from the page's expiry list, so a component secret without an expiry date isn't counted in "1 certificate and 2 secrets".
- The dialog predicts the file's name from the record's own files: a system whose only files are on its components downloads a `.zip` the label called `.md` (the Done notice names the file the API sent).
- Chrome lets a second Escape close a busy dialog; the export then stops and says so, as Stop does.
- A component's links are listed under the component, not as rows of its own sections (the sample's "Depends on" row in the Interface table).
- The sample's monospaced contract number isn't reproduced: a text field doesn't say it holds an ID.
- The HTML golden files leave out the stylesheet, which has tests of its own.
- Field values of a type this build doesn't know are shown as their JSON.

~~~~

- [ ] **Step 3: Commit**

Commit:

~~~~bash
git add README.md docs/design-log.md
git commit -m "docs: README covers exports; 3a decisions in the design log

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
~~~~

---

## Sub-project 3a exit criteria

Run, with ports 5180 and 4200 free:

```bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\(" | sort -u
dotnet test Vitals.slnx --no-build 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+" | sort
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error" && npm run check:api 2>&1 | tail -1 && npm run build 2>&1 | grep -E "index.html|eval|WARNING")
(cd client && npm run e2e 2>&1 | grep -E "^ +[0-9]+ (passed|failed)" | sed -E "s/ \([0-9.]+m?s?\)//")
```

Expected:

```text
    0 Error(s)
    0 Warning(s)
Passed!  - Failed:     0, Passed:    81, Skipped:     0, Total:    81
Passed!  - Failed:     0, Passed:   501, Skipped:     0, Total:   501
Passed!  - Failed:     0, Passed:   623, Skipped:     0, Total:   623
Passed!  - Failed:     0, Passed:   690, Skipped:     0, Total:   690
      Tests  598 passed (598)
All files pass linting.
src/app/api/schema.d.ts matches the API.
index.html has no inline scripts or event handlers.
No script uses eval or new Function.
  67 passed
```

- `dotnet build` reports 0 warnings; Core 501, Data 623, Api 690 and Export 81 tests pass (no server change in this plan); the client's 598 unit tests pass, lint is clean, the types match the API (`check:api`), `index.html` has no inline script and no script uses `eval` or `new Function`; Playwright passes 67 tests.
- Harbor HR is exported as HTML in Playwright and its download checked; the dialog meets WCAG 2.2 A and AA in light and dark.
- `dotnet build` and `dotnet test` still work without Node.js.
- No independent review round and no screenshot sign-off (Michael, 2026-10-05): these checks are the exit criteria. The pictures in `client/e2e-screenshots/` are there to put beside the samples. The plans' code was reviewed while they were written, with a security lens on rich text in HTML and Markdown, secrets, file names and images.
- [ ] `docs/design-log.md` has the 3a section (Task 11) and "Status at merge" below is filled in; then a "ready to merge" message with the PR link.

## Status at merge (recorded after execution)

- **Delivery:** `feature/3a-export-dialog` from main `8cc6cd7` (after 3a-1 merged as PR #26), the code base the plan expected. This plan is its own pull request, and it completes sub-project 3a.
- **Final counts:** Core 501, Data 623, Api 690, Export 81, with 0 warnings. The client has 598 tests, lint is clean, and `check:api` and the build checks pass. Playwright passes 67 tests.
- **Divergences:** none in what was committed. Every block was applied verbatim, and Tasks 8 and 9 failed first as written. Commit trailers name the model that wrote each commit.
- **Reviews:** none, as Michael chose on 2026-10-05.
- **Still open:** see "Next".

## Next: 3b (Word and PDF)

Sub-project 3a is complete with this plan. 3b renders the same export document as Word (Open XML SDK) and PDF (PDFsharp/MigraDoc), and adds both to the dialog (the sample's PDF and Word plates; the sensitive notice on every PDF page); 3c adds the on-call summary, bulk export and the Export theme page.

- **For 3b:**
  - Decide which TTF/OTF files the app ships for PDF (the `@fontsource` packages ship WOFF/WOFF2 only) and check their licences (OFL) (spec 3 §8).
  - The document's blocks already carry what Word and PDF need: headings by level, label-and-value rows, tables with group rows (a header row repeats), cards, images with their bytes (within the caps), file lists, and `ExportTheme` (accent, fonts, footer line, Letter or A4).
  - Word names the fonts and falls back to Arial Narrow, Arial and Consolas (spec 3 §7a); PDF's header carries the record and the organization, its footer page x of y, the export date and the footer line.
  - Add `docx` and `pdf` to `ExportFormats`, the endpoint's format check, the JSON Schema stays as it is (JSON only), and the dialog's `FORMATS` (the sample's plates and "In the file" lines for PDF and Word).
  - Playwright: Harbor HR exported as PDF and checked (spec 3 §6).
- **For 3c:** the Export theme page stores a theme (`AppSettings`, key `ExportTheme`; the logo in the attachments store) and the endpoint reads it instead of `ExportTheme.Default`; the on-call summary (every format but JSON) and bulk export (a background job, one at a time) render from the same pieces.
- **Accepted in 3a** (in the design log): an export is built in memory; the dialog counts a component's secrets from the expiry list (one without an expiry date isn't counted) and predicts `.md` for a system whose only files are its components'; a component's links are listed under the component; the sample's monospaced contract number isn't reproduced; the HTML golden files leave out the stylesheet; values of a field type this build doesn't know are shown as their JSON; times are UTC.
- **Carried from sub-project 2 and the Foundation:** see the "Next" of `docs/superpowers/plans/2026-10-06-sub-project-2c-3-knowledge-uploads.md` (nothing there changed in 3a).
