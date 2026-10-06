# VITALS sub-project 2c-3: knowledge entries, uploads and images in rich text. Implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ] `) syntax for tracking.

**Goal:** The last of three plans for sub-project 2c (spec 2 section 3 "2c", section 9). It adds:
- **Knowledge entries:** "Add knowledge entry" and an entry's Edit, in the sample's drawer, each saved on its own.
- **The Attachments panel:** drop or add files, two uploads at a time with their meters, refusals said plainly, images shown in place, and deleting a file the record no longer uses.
- **Attachment fields** upload to the record at once and hold what they uploaded.
- **Insert image** puts one of the record's images, or a new upload, into rich text, with alt text required.
- **End-to-end tests:** a knowledge entry added and edited, an image uploaded and shown in place, refused uploads, an image inserted into rich text, axe in light and dark, and screenshots.
- **The README and the design log's 2c section.**

Plans 2c-1 (`docs/superpowers/plans/2026-10-06-sub-project-2c-1-server.md`) and 2c-2 (`docs/superpowers/plans/2026-10-06-sub-project-2c-2-links-picker-databases.md`) come first.

**Architecture:**
- **Knowledge entries:** `records/knowledge-dialog.ts` is the drawer and `records/knowledge.service.ts` its writes (`POST records/{id}/knowledge-entries`, `PUT knowledge-entries/{id}`). The record page opens it from its toolbar, its Problems section and each entry's Edit.
- **Uploads** (`client/src/app/records/attachments/`):
  - `files.ts`: what a file is, the browser's checks against `GET attachments/limits`, the API's refusals in plain words, and where a record uses each file.
  - `uploads.ts`: `UploadQueue`, one for the whole app, two at a time, with progress; and `UploadLimitsService`.
  - `intake.ts`: the intake list, with its meters.
  - `attachments-panel.ts` and `delete-file-dialog.ts`: the Attachments panel and its delete confirmation.
- **The edit page:**
  - `fields/editors/attachment.ts` uploads into the field;
  - `fields/editors/insert-image.ts` is the Insert image dialog, opened from the rich-text toolbar;
  - `EditContext` gains the record's name.
- **Styles:** `client/src/styles/knowledge.css` and `client/src/styles/files.css`.
- **No server change and no migration.** The API already takes uploads (`POST records/{id}/attachments`), deletes files the record no longer uses and saves knowledge entries; plan 2c-1 added the limits.

**Tech Stack:** Angular 22 (standalone, signals, zoneless, signal forms), Tiptap 3 (already installed), Vitest through `ng test`, Playwright with axe. No new packages.

**Spec:** spec 2 (`docs/superpowers/specs/2026-10-05-vitals-record-editor-viewer-design.md`) §3 "2c", §6, §7, §9; spec 1 (`docs/superpowers/specs/2026-10-03-vitals-foundation-design.md`) §4.5 (attachments, knowledge entries). **Approved samples:** `docs/design-samples/sub-project-2c/uploads.html` (the Attachments panel, the intake list, refusals, delete, an attachment field, Insert image) and the drawer of `docs/design-samples/direction-a-nameplate.html` (Add knowledge entry).

**Out of scope here:** deleting a knowledge entry from the page (the API can); a storage quota; search (sub-project 4).

---

## Binding notes handled here

| Requirement or note (source) | Where |
|---|---|
| "Add knowledge entry" and Edit from the record page, in the sample's dialog: title, symptoms, cause and solution (rich text), tags; each saves on its own and never conflicts with an open record edit (spec 2 §3 "2c") | Task 1, Decision 28 |
| The Knowledge list's empty state goes back to "Choose 'Add knowledge entry'" (plan 2a-2, Decision 12; plan 2b-2, "Next") | Task 1 |
| Upload from the record page and from the edit page's attachment fields, with progress and the API's refusals (type, size, content) shown plainly (spec 2 §3 "2c") | Tasks 2 and 3, Decision 29 |
| The browser refuses a wrong type or an over-limit size before uploading, from the limits endpoint (spec 2 §9) | Task 2 (`checkFile`) |
| Two uploads run at a time (spec 2 §9) | Task 2 (`PARALLEL_UPLOADS`) |
| Delete when the record no longer uses the file (spec 2 §3 "2c") | Task 2, Decision 30 |
| Uploads into an attachment field are stored at once; discarding the edit leaves the file in the record's Attachments (spec 2 §9) | Task 3, Decision 31 |
| Rich-text images use `attachment:{id}`; alt text is required (spec 2 §3 "2c", §9) | Task 4, Decision 32 |
| Playwright: upload an image and see it inline, add a knowledge entry (spec 2 §7), and the brief's flows: add and edit a knowledge entry, upload an image shown inline, a refused upload; axe on each new screen in light and dark | Task 5 |
| The screens look as the approved samples do | Tasks 1 to 4 (the samples' classes and tokens), Task 5 (screenshots to put beside them) |
| The design log records the plans' decisions; the README says what the client now does | Task 6 |
| An independent review of the plans and code, with a security lens on uploads (the 2c brief) | Done while the plans were written; its findings are folded in (Decisions 29 and 32: one app-wide queue that stops at sign-out and asks before the tab closes, a busy server's 429 and a lapsed session's 401 stop a file instead of refusing it, a success without a body stops it, a file dropped outside a drop zone is ignored, refusals are read out, Save waits for a field's uploads, and Insert image takes only one PNG, JPEG, GIF or WebP image) |
| Exit criteria are the plan's own checks (Michael, 2026-10-05) | "Sub-project 2c exit criteria" below |

## Decisions this plan makes (not settled by the spec or the design log)

Numbered on from plan 2c-2's. Task 6 records Decisions 15 to 32 in `docs/design-log.md`.

28. **The knowledge drawer.** Title and solution are required, and a try at saving without them says so on each (the solution's message is placed on save, because rich text shows its messages at once). Symptoms, cause and solution use the edit page's rich-text editor without Insert image (an entry has no files of its own). Tags are one line, split at commas, trimmed, with blanks and repeats dropped. On a system, the entry can go on one of the components its page shows (a nested one reads "Payroll export feed › Child"). Someone else's save of the same entry (a 409 with a stamp) keeps what was typed and offers their version. Closing with typed text asks first, and so does leaving the page or signing out: the record routes get the unsaved-changes guard. After a save the page goes to the entry, open, and says "Added KB-0046 to Payroll export feed." or "Saved KB-0046."
29. **Uploads.** One `UploadQueue` for the whole app (`providedIn: 'root'`), so an upload goes on when its page is left and the file still arrives on its record. Two run at a time; the rest wait. A file is checked against the limits first (no extension, a type that runs scripts, a type not allowed, too large); the API's refusals are said in plain words with what to do, and a file whose content isn't its type says so. A network failure, a server error, a busy server (429), a timeout (408), a lapsed session (401) or a success without the saved file stops the file, which can be tried again from the beginning. Refusals and stops are read out (a polite live region); an added file is said by the page's message. When every file the panel started is in, its list clears itself. Closing the tab while files are on their way asks first (`beforeunload`); signing out stops them and empties the list; a file dropped where nothing takes files is ignored rather than opened by the browser. The limits are read once a session, again only if that read failed; until they arrive, the size isn't printed and only the API checks.
30. **The Attachments panel.** Images (PNG, JPEG, GIF, WebP the API serves in place) show as they are, the first wide; other files are listed to download. Each says where the record uses it: any text in a field that names the file's id, as the API decides when it refuses a delete. Deleting asks first ("Delete this file?", Cancel focused); a file in use says where instead, with a way to the edit page. Readers see the files only.
31. **Attachment fields.** An attachment field on the edit page has a drop bay that uploads to the record at once and puts each file in the field when it is in; taking a file out of the field keeps it in the record's attachments. The edit page reads the record's files again after each upload of its record, and Save waits ("Wait for 1 upload to finish, then save.") while a field's uploads are on their way.
32. **Insert image** (edit page only, in the rich-text toolbar): the record's images as radio thumbnails, or one new upload (refused here unless it is a single PNG, JPEG, GIF or WebP image), chosen once it is in; alt text is required. It goes in at the cursor as `<img src="attachment:{id}" alt="…">`. It offers only the record's own files; that an `attachment:` image pasted or sent to the API is one of them isn't checked (carried from the Foundation).

## Conventions for every task

- Start where plan 2c-2 ended, on the same branch `feature/2c`. Each plan ships as its own pull request from that branch: once plan 2c-2's has merged (a merge commit, as every VITALS pull request), this plan's commits follow on the branch and its pull request shows only them.
- Run every command from the repository root, with .NET 10 and Node.js 24 on the `PATH` (README, "Getting started"). Commit trailers name the model that wrote the commit.
- The client's tests run with `npm test` in `client/`; a task's failing tests run alone with `npx ng test --watch=false --include …`. A test file that doesn't compile yet fails the whole build, so the first error is what a task's "see them fail" step shows.
- Playwright needs ports 5180 and 4200 free: stop any `dotnet run` of your own first.
- **Counts at the start:** Core 444, Data 604, Api 674 tests (unchanged here); the client 540; Playwright 52. The expected outputs below show each task's counts.

## File map (created or changed in this plan)

```
client/src/app/records/knowledge-dialog.ts, knowledge.service.ts (new)      the knowledge drawer and its writes
client/src/app/records/knowledge-entries.ts, record-page.*, record-panels.ts Edit buttons, the toolbar, the panel
client/src/app/app.routes.ts                                                the record routes' unsaved-changes guard
client/src/app/knowledge/knowledge-list.html                                the empty state's step
client/src/app/records/attachments/ (new)                                   files, uploads, intake, panel, delete dialog
client/src/app/fields/types/attachment.ts                                   an attachment field's display
client/src/app/fields/edit-context.ts, editors/attachment.ts                uploads into an attachment field
client/src/app/fields/editors/insert-image.ts (new), rich-text.ts           Insert image
client/src/app/records/edit/edit-page.*                                     Save waits for a field's uploads
client/src/styles/knowledge.css, files.css (new); record.css, components.css, styles.css
client/e2e/recording.spec.ts (new), screens.spec.ts
README.md, docs/design-log.md
…spec.ts, testing.ts                                                        the tests of each task
```

---

### Task 1: Add knowledge entry and Edit, in the sample's drawer

Decision 28. The record page's toolbar and its Problems section get "Add knowledge entry", and each entry an Edit
button (Editors, on an active record). Both open the drawer of the approved sample `direction-a-nameplate.html`, which
saves the entry on its own; the page then goes to the entry, open. The record routes get the unsaved-changes guard, so
leaving with typed text in the drawer asks first, and the Knowledge list's empty state names "Add knowledge entry"
again.

**Files:**
- Create: `client/src/app/records/knowledge-dialog.ts`, `client/src/app/records/knowledge.service.ts`, `client/src/styles/knowledge.css`
- Modify: `client/src/app/app.routes.ts`, `client/src/app/knowledge/knowledge-list.html`, `client/src/app/records/knowledge-entries.ts`, `client/src/app/records/record-page.html`, `client/src/app/records/record-page.ts`, `client/src/styles.css`, `client/src/styles/components.css`
- Test: `client/src/app/knowledge/knowledge-list.spec.ts`, `client/src/app/records/knowledge-dialog.spec.ts`, `client/src/app/records/record-page.spec.ts`

- [ ] **Step 1: Write the failing tests**

In `client/src/app/knowledge/knowledge-list.spec.ts`, replace:

```ts
    expect(page.querySelector<HTMLElement>('form')!.hidden).toBe(true);
    expect(page.querySelector('.regmsg a')?.getAttribute('href')).toBe('/systems');
  });

```

with:

```ts
    expect(page.querySelector<HTMLElement>('form')!.hidden).toBe(true);
    expect(page.querySelector('.regmsg a')?.getAttribute('href')).toBe('/systems');
    expect([...page.querySelectorAll('.steps li')].map((li) => li.textContent?.trim())).toEqual(['Open a system from Systems.', 'Choose “Add knowledge entry”.']);
  });

```

Create `client/src/app/records/knowledge-dialog.spec.ts`:

```ts
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Component, signal, viewChild } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import type { Editor } from '@tiptap/core';
import type { KnowledgeEntry } from '../api/types';
import { provideFieldTypes } from '../fields/field-types';
import { UnsavedChanges } from '../shared/unsaved-changes';
import { supportDialogs, words } from '../testing';
import { KnowledgeDialog, tagsOf } from './knowledge-dialog';
import { FEED_ID, HARBOR_ID, entry, harbor } from './testing';

/** Writes into the drawer's rich-text part (Tiptap keeps its editor on the editable area). */
function write(drawer: HTMLElement, index: number, html: string): void {
  (drawer.querySelectorAll('.ProseMirror')[index] as unknown as { editor: Editor }).editor.commands.setContent(html, { emitUpdate: true });
}

@Component({
  selector: 'app-host',
  imports: [KnowledgeDialog],
  template: `<app-knowledge-dialog [record]="record" (saved)="saved.set($event)" />`,
})
class Host {
  readonly record = harbor();
  readonly saved = signal<KnowledgeEntry | null>(null);
  readonly dialog = viewChild.required(KnowledgeDialog);
}

describe('the knowledge drawer', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    supportDialogs();
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), provideFieldTypes()] });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  async function open(edit?: KnowledgeEntry) {
    const fixture = TestBed.createComponent(Host);
    await fixture.whenStable();
    if (edit) {
      fixture.componentInstance.dialog().edit(edit);
    } else {
      fixture.componentInstance.dialog().open();
    }

    await fixture.whenStable();
    const drawer = (fixture.nativeElement as HTMLElement).querySelector<HTMLDialogElement>('dialog.drawer')!;
    await vi.waitFor(() => expect(drawer.querySelectorAll('.rtx__area')).toHaveLength(3));
    return { fixture, drawer };
  }

  function type(input: HTMLInputElement, text: string): void {
    input.value = text;
    input.dispatchEvent(new Event('input'));
  }

  it('asks for a title, the place, symptoms, cause, solution and tags, with only title and solution required', async () => {
    const { drawer } = await open();

    expect(words(drawer.querySelector('h2'))).toBe('Add knowledge entry');
    expect(words(drawer.querySelector('#kb-lede'))).toBe('Harbor HR · Only Title and Solution are required. You can fill in the rest later.');
    expect([...drawer.querySelectorAll('#kb-c option')].map((o) => o.textContent?.trim())).toEqual(['Whole system', 'Payroll export feed']);
    expect([...drawer.querySelectorAll('.flabel')].map((l) => words(l))).toEqual(['Title * (required)', 'Component', 'Symptoms', 'Cause', 'Solution * (required)', 'Tags Optional']);
    expect(document.activeElement?.id).toBe('kb-t');
  });

  it('says what is missing, and sends nothing', async () => {
    const { fixture, drawer } = await open();

    drawer.querySelector<HTMLButtonElement>('[type="submit"]')!.click();
    await fixture.whenStable();

    expect([...drawer.querySelectorAll('.ferror')].map((p) => words(p))).toEqual(['Enter a title.', 'Enter a solution.']);
    http.expectNone({ method: 'POST' });
  });

  it('files a new entry on the component chosen, with its tags', async () => {
    const { fixture, drawer } = await open();
    type(drawer.querySelector<HTMLInputElement>('#kb-t')!, '  Bank rejects the payroll file ');
    const place = drawer.querySelector<HTMLSelectElement>('#kb-c')!;
    place.value = FEED_ID;
    place.dispatchEvent(new Event('input'));
    type(drawer.querySelector<HTMLInputElement>('#kb-tags')!, 'sftp, bank, SFTP, ');
    write(drawer, 2, '<p>Re-send the file.</p>');
    await fixture.whenStable();

    drawer.querySelector<HTMLButtonElement>('[type="submit"]')!.click();
    const post = http.expectOne({ method: 'POST', url: `/api/v1/records/${FEED_ID}/knowledge-entries` });
    expect(post.request.body).toEqual({ title: 'Bank rejects the payroll file', symptoms: null, cause: null, solution: '<p>Re-send the file.</p>', tags: ['sftp', 'bank'] });
    const added = entry(46, 'Bank rejects the payroll file', FEED_ID, 'Payroll export feed');
    post.flush(added);
    await fixture.whenStable();

    expect(fixture.componentInstance.saved()).toEqual(added);
    expect(drawer.hasAttribute('open')).toBe(false);
  });

  it('edits an entry with the stamp it read, and says when someone else saved it first', async () => {
    const kb = entry(27, 'Users stuck in a “Session expired” loop', HARBOR_ID, 'Harbor HR', { tags: ['saml'] });
    const { fixture, drawer } = await open(kb);

    expect(words(drawer.querySelector('h2'))).toBe('Edit KB-0027');
    expect(drawer.querySelector('#kb-c')).toBeNull();
    expect(drawer.querySelector<HTMLInputElement>('#kb-tags')!.value).toBe('saml');
    type(drawer.querySelector<HTMLInputElement>('#kb-t')!, 'Users stuck in a sign-in loop');
    drawer.querySelector<HTMLButtonElement>('[type="submit"]')!.click();
    const put = http.expectOne({ method: 'PUT', url: '/api/v1/knowledge-entries/kb-id-27' });
    expect(put.request.body).toMatchObject({ title: 'Users stuck in a sign-in loop', concurrencyStamp: 'kb-stamp', tags: ['saml'] });
    put.flush({ title: 'Someone else changed this knowledge entry.', currentConcurrencyStamp: 'new' }, { status: 409, statusText: 'Conflict' });
    await fixture.whenStable();

    expect(words(drawer.querySelector('.dlg-err'))).toContain('Someone else saved this entry while you were writing.');
    expect(drawer.querySelector<HTMLInputElement>('#kb-t')!.value).toBe('Users stuck in a sign-in loop');
    drawer.querySelector<HTMLButtonElement>('.dlg-err .linkbtn')!.click();
    http.expectOne('/api/v1/knowledge-entries/kb-id-27').flush({ ...kb, title: 'Their title', concurrencyStamp: 'new' });
    await fixture.whenStable();
    await vi.waitFor(() => expect(drawer.querySelector<HTMLInputElement>('#kb-t')!.value).toBe('Their title'));
  });

  it('places the API’s problems on their fields', async () => {
    const { fixture, drawer } = await open();
    type(drawer.querySelector<HTMLInputElement>('#kb-t')!, 'A title');
    write(drawer, 2, '<p>Fixed.</p>');
    await fixture.whenStable();

    drawer.querySelector<HTMLButtonElement>('[type="submit"]')!.click();
    http.expectOne({ method: 'POST' }).flush({ title: 'Invalid', status: 400, errors: { title: ['Use at most 300 characters.'], 'tags[0]': ['Use at most 100 characters.'] } }, { status: 400, statusText: 'Bad Request' });
    await fixture.whenStable();

    expect(words(drawer.querySelector('#kb-t-err'))).toBe('Use at most 300 characters.');
    expect(words(drawer.querySelector('#kb-tags-err'))).toBe('Use at most 100 characters.');
  });

  it('asks before closing with typed text, and counts as unsaved work while open', async () => {
    const { fixture, drawer } = await open();
    type(drawer.querySelector<HTMLInputElement>('#kb-t')!, 'Half a thought');
    await fixture.whenStable();

    drawer.querySelector<HTMLButtonElement>('[aria-label="Close"]')!.click();
    await fixture.whenStable();
    expect(words(drawer.querySelector('.note'))).toBe('Discard this entry? VITALS doesn’t keep drafts, so what you typed is lost. Discard · Keep writing');
    expect(drawer.hasAttribute('open')).toBe(true);

    const leaving = TestBed.inject(UnsavedChanges).canLeave();
    [...drawer.querySelectorAll<HTMLButtonElement>('.note .linkbtn')].find((b) => b.textContent?.trim() === 'Discard')!.click();
    expect(await leaving).toBe(true);
  });

  it('reads tags typed as one line', () => {
    expect(tagsOf(' sftp,  firewall ,,SFTP, ')).toEqual(['sftp', 'firewall']);
  });
});
```

In `client/src/app/records/record-page.spec.ts`, replace:

```ts
import { Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import type { Attachment, KnowledgeEntry, MeResponse, RecordLink, RecordResponse } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { Handover } from '../shared/handover';
import { ToastService } from '../shared/toast.service';
import { supportDialogs, words } from '../testing';
import { FEED_ID, HARBOR_ENTRIES, HARBOR_ID, HARBOR_LINKS, PAYROLL_DB_ID, PAYROLL_DB_LINKS, SQL_ID, feed, harbor, link, lookupsFailed, payrollDb, recordPageProviders, reloadLookups, sqlclus01 } from './testing';

const diagram: Attachment = {
```

with:

```ts
import { Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import type { Editor } from '@tiptap/core';
import type { Attachment, KnowledgeEntry, MeResponse, RecordLink, RecordResponse } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { Handover } from '../shared/handover';
import { ToastService } from '../shared/toast.service';
import { supportDialogs, words } from '../testing';
import { FEED_ID, HARBOR_ENTRIES, HARBOR_ID, HARBOR_LINKS, PAYROLL_DB_ID, entry, PAYROLL_DB_LINKS, SQL_ID, feed, harbor, link, lookupsFailed, payrollDb, recordPageProviders, reloadLookups, sqlclus01 } from './testing';

const diagram: Attachment = {
```

In `client/src/app/records/record-page.spec.ts`, replace:

```ts
  });

  it('offers Editors the Links panel to add the first link', async () => {
    const page = await open();
```

with:

```ts
  });

  it('offers Editors “Add knowledge entry”, and shows an entry once it is saved', async () => {
    const page = await open();
    expect(words(page.querySelector('#sec-panel-knowledge'))).toBe(
      '09 Common problems and solutions Add knowledge entry No problems recorded yet. When someone fixes something on Harbor HR, choose “Add knowledge entry” and write down the symptoms, the cause and the fix.',
    );

    [...page.querySelectorAll<HTMLButtonElement>('.toolbar button')].find((b) => b.textContent?.trim() === 'Add knowledge entry')!.click();
    await harness.fixture.whenStable();
    const drawer = page.querySelector<HTMLElement>('dialog.drawer')!;
    expect(drawer.hasAttribute('open')).toBe(true);
    await vi.waitFor(() => expect(drawer.querySelectorAll('.ProseMirror')).toHaveLength(3));
    const title = drawer.querySelector<HTMLInputElement>('#kb-t')!;
    title.value = 'Bank rejects the payroll file';
    title.dispatchEvent(new Event('input'));
    (drawer.querySelectorAll('.ProseMirror')[2] as unknown as { editor: Editor }).editor.commands.setContent('<p>Re-send it.</p>', { emitUpdate: true });
    drawer.querySelector<HTMLButtonElement>('[type="submit"]')!.click();
    (await vi.waitFor(() => http.expectOne({ method: 'POST', url: `/api/v1/records/${HARBOR_ID}/knowledge-entries` }))).flush(entry(46, 'Bank rejects the payroll file'));

    await vi.waitFor(() => http.expectOne(`/api/v1/records/${HARBOR_ID}/knowledge-entries?includeComponents=true`).flush([entry(46, 'Bank rejects the payroll file')]));
    await harness.fixture.whenStable();
    expect(show).toHaveBeenCalledWith('Added KB-0046 to Harbor HR.');
    expect(page.querySelector('#kb-0046')).not.toBeNull();
    expect(TestBed.inject(Router).url).toBe(`/systems/${HARBOR_ID}#kb-0046`);
  });

  it('offers Editors the Links panel to add the first link', async () => {
    const page = await open();
```

In `client/src/app/records/record-page.spec.ts`, replace:

```ts
    const page = await openServer();

    expect([...page.querySelectorAll('.rsec__title')].map((h) => h.textContent?.trim())).toEqual(['Overview', 'Database server', 'Environments', 'Databases', 'Support contacts', 'Links']);
    expect([...page.querySelectorAll('.rsec__no')].map((n) => n.textContent)).toEqual(['01', '02', '03', '04', '05', '06']);
    expect(words(page.querySelector('#sec-panel-databases .rsec__end'))).toBe('1 database · required by 1 system Add database');
    expect(words(page.querySelector('.dbs > li'))).toBe('DB Payroll database HarborPayroll MSSQLSERVER Data owner: Priya Raman Pay runs for Harbor HR. Required by A Harbor HR INT Payroll export feed · Harbor HR');
```

with:

```ts
    const page = await openServer();

    expect([...page.querySelectorAll('.rsec__title')].map((h) => h.textContent?.trim())).toEqual(['Overview', 'Database server', 'Environments', 'Databases', 'Support contacts', 'Links', 'Common problems and solutions']);
    expect([...page.querySelectorAll('.rsec__no')].map((n) => n.textContent)).toEqual(['01', '02', '03', '04', '05', '06', '07']);
    expect(words(page.querySelector('#sec-panel-databases .rsec__end'))).toBe('1 database · required by 1 system Add database');
    expect(words(page.querySelector('.dbs > li'))).toBe('DB Payroll database HarborPayroll MSSQLSERVER Data owner: Priya Raman Pay runs for Harbor HR. Required by A Harbor HR INT Payroll export feed · Harbor HR');
```

- [ ] **Step 2: Run them to see them fail**

```bash
(cd client && NO_COLOR=1 npx ng test --watch=false --include src/app/knowledge/knowledge-list.spec.ts --include src/app/records/knowledge-dialog.spec.ts --include src/app/records/record-page.spec.ts 2>&1 | grep -m1 -E "^✘ \[ERROR\]|^ +Tests ")
```

Expected:

```text
✘ [ERROR] Could not resolve "./knowledge-dialog"
```

`knowledge-dialog.ts` doesn't exist yet.

- [ ] **Step 3: Implement**

In `client/src/app/app.routes.ts`, replace:

```ts
      { path: 'dashboard', component: Placeholder, data: { heading: 'Dashboard' }, title: 'Dashboard' },
      { path: 'systems', loadComponent: () => import('./systems/systems-list').then((m) => m.SystemsList), title: 'Systems' },
      { path: 'systems/:id', loadComponent: recordPage, data: { kind: 'system' }, title: 'System' },
      { path: 'systems/:id/edit', loadComponent: editPage, data: { kind: 'system' }, title: 'Edit system', canDeactivate: [unsavedChangesGuard] },
      { path: 'systems/:id/template-update', loadComponent: templateUpdate, data: { kind: 'system' }, title: 'Template update' },
      { path: 'components/:id', loadComponent: recordPage, data: { kind: 'component' }, title: 'Component' },
      { path: 'components/:id/edit', loadComponent: editPage, data: { kind: 'component' }, title: 'Edit component', canDeactivate: [unsavedChangesGuard] },
      { path: 'components/:id/template-update', loadComponent: templateUpdate, data: { kind: 'component' }, title: 'Template update' },
```

with:

```ts
      { path: 'dashboard', component: Placeholder, data: { heading: 'Dashboard' }, title: 'Dashboard' },
      { path: 'systems', loadComponent: () => import('./systems/systems-list').then((m) => m.SystemsList), title: 'Systems' },
      { path: 'systems/:id', loadComponent: recordPage, data: { kind: 'system' }, title: 'System', canDeactivate: [unsavedChangesGuard] },
      { path: 'systems/:id/edit', loadComponent: editPage, data: { kind: 'system' }, title: 'Edit system', canDeactivate: [unsavedChangesGuard] },
      { path: 'systems/:id/template-update', loadComponent: templateUpdate, data: { kind: 'system' }, title: 'Template update' },
      { path: 'components/:id', loadComponent: recordPage, data: { kind: 'component' }, title: 'Component', canDeactivate: [unsavedChangesGuard] },
      { path: 'components/:id/edit', loadComponent: editPage, data: { kind: 'component' }, title: 'Edit component', canDeactivate: [unsavedChangesGuard] },
      { path: 'components/:id/template-update', loadComponent: templateUpdate, data: { kind: 'component' }, title: 'Template update' },
```

In `client/src/app/knowledge/knowledge-list.html`, replace:

```html
          <ol class="steps">
            <li>Open a system from Systems.</li>
            <li>Record the problem on its page. (Adding entries in VITALS comes in a later version.)</li>
          </ol>
          <div class="actions"><a class="btn btn--primary" routerLink="/systems"><app-icon name="systems" />Go to Systems</a></div>
```

with:

```html
          <ol class="steps">
            <li>Open a system from Systems.</li>
            <li>Choose “Add knowledge entry”.</li>
          </ol>
          <div class="actions"><a class="btn btn--primary" routerLink="/systems"><app-icon name="systems" />Go to Systems</a></div>
```

Create `client/src/app/records/knowledge-dialog.ts`:

```ts
import { DOCUMENT } from '@angular/common';
import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, Injector, afterNextRender, computed, inject, input, output, signal, viewChild } from '@angular/core';
import { type FieldTree, FormField, form, maxLength, required, validateTree } from '@angular/forms/signals';
import type { KnowledgeEntry, RecordResponse } from '../api/types';
import { FieldErrorsView, messagesOf } from '../fields/editors/editor-base';
import { FieldEditor } from '../fields/field-editor';
import type { EditField } from '../fields/field-type';
import { formatMoment } from '../shared/dates';
import { Icon } from '../shared/icon';
import { actionFailure, conflictOf, validationErrors } from '../shared/problems';
import { UnsavedChanges, type UnsavedWork } from '../shared/unsaved-changes';
import { type PlacedError, placeErrors, standing } from './edit/error-paths';
import { type EntryText, KnowledgeService } from './knowledge.service';

/** The entry as the drawer edits it: rich text as HTML ('' when empty) and the tags as one line. */
interface EntryDraft {
  recordId: string;
  title: string;
  symptoms: string;
  cause: string;
  solution: string;
  tags: string;
}

const BLANK: EntryDraft = { recordId: '', title: '', symptoms: '', cause: '', solution: '', tags: '' };

/** The longest title the API accepts (ColumnLengths.Title). */
export const MAX_TITLE = 300;

/** Tags typed as one line: split at commas, trimmed, blanks and repeats dropped. */
export function tagsOf(line: string): string[] {
  const seen = new Set<string>();
  return line
    .split(',')
    .map((tag) => tag.trim())
    .filter((tag) => tag.length > 0 && !seen.has(tag.toLowerCase()) && seen.add(tag.toLowerCase()));
}

/** The three rich-text parts, as the field editors take them. */
const PARTS: Readonly<Record<'symptoms' | 'cause' | 'solution', EditField>> = {
  symptoms: { key: 'symptoms', label: 'Symptoms', type: 'richText', help: 'What people see, or what the logs say.' },
  cause: { key: 'cause', label: 'Cause', type: 'richText' },
  solution: { key: 'solution', label: 'Solution', type: 'richText', required: true, help: 'Steps someone can follow during an outage. Mark commands as code.' },
};

/**
 * "Add knowledge entry" and an entry's Edit (spec 2 section 3, "2c"; the drawer of the approved sample
 * direction-a-nameplate.html): title, symptoms, cause and solution (rich text, the same editor as the edit page), and
 * tags. Only the title and the solution are required. Added on a system, the entry can go on one of its components.
 * Each entry saves on its own, so it never conflicts with an open edit of its record; someone else's save of the same
 * entry is said, with their version a click away. Closing with typed text asks first, as leaving the page does.
 */
@Component({
  selector: 'app-knowledge-dialog',
  imports: [FieldEditor, FieldErrorsView, FormField, Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '(window:beforeunload)': 'beforeUnload($event)' },
  styles: `:host { display: contents; }`,
  template: `
    <dialog class="drawer" #dialog aria-labelledby="kb-title" aria-describedby="kb-lede" (cancel)="cancel($event)" (close)="closed()">
      <form novalidate (submit)="save($event)">
        <div class="modal__head">
          <h2 id="kb-title">{{ editing() ? 'Edit ' + editing()!.displayNumber : 'Add knowledge entry' }}</h2>
          <button class="btn btn--sm btn--icon btn--quiet" type="button" aria-label="Close" (click)="close()"><app-icon name="x" /></button>
        </div>
        <div class="modal__body">
          <p class="help" id="kb-lede">{{ where() }} · Only Title and Solution are required. You can fill in the rest later.</p>
          @if (problem(); as problem) {
            <div class="dlg-err" role="alert">
              <app-icon name="alert" />
              <span>
                {{ problem }}
                @if (theirs()) {
                  {{ ' ' }}<button class="linkbtn" type="button" (click)="loadTheirs()">Load their version</button>
                }
              </span>
            </div>
          }
          @if (asking()) {
            <div class="note note--info" role="alert">
              <app-icon name="alert" size="xs" />
              <p>
                Discard this entry? VITALS doesn’t keep drafts, so what you typed is lost.
                <button class="linkbtn" type="button" (click)="answer(true)">Discard</button> ·
                <button class="linkbtn" type="button" (click)="answer(false)">Keep writing</button>
              </p>
            </div>
          }
          <div class="field">
            <label class="flabel" for="kb-t">Title <span class="req" aria-hidden="true">*</span><span class="sr-only">(required)</span></label>
            <input class="input" id="kb-t" autocomplete="off" placeholder="What goes wrong, in a few words" [formField]="form.title" [attr.aria-invalid]="shown(form.title).length > 0 || null" [attr.aria-describedby]="shown(form.title).length > 0 ? 'kb-t-err' : null" />
            <app-field-errors for="kb-t-err" [errors]="shown(form.title)" />
          </div>
          @if (places().length > 1) {
            <div class="field">
              <label class="flabel" for="kb-c">Component</label>
              <span class="select select--block">
                <select id="kb-c" [formField]="form.recordId">
                  @for (place of places(); track place.id) {
                    <option [value]="place.id">{{ place.name }}</option>
                  }
                </select>
                <app-icon name="down" size="xs" />
              </span>
            </div>
          }
          @if (shownOnce()) {
            <app-field-editor [field]="parts.symptoms" [control]="part('symptoms')" />
            <app-field-editor [field]="parts.cause" [control]="part('cause')" />
            <app-field-editor [field]="parts.solution" [control]="part('solution')" [marks]="solutionMarks" />
          }
          <div class="field">
            <label class="flabel" for="kb-tags">Tags<small>Optional</small></label>
            <input class="input" id="kb-tags" autocomplete="off" placeholder="sftp, firewall" [formField]="form.tags" aria-describedby="kb-tags-help" />
            <p class="help" id="kb-tags-help">Separated by commas. People find entries by them.</p>
            <app-field-errors for="kb-tags-err" [errors]="tagErrors()" />
          </div>
        </div>
        <div class="modal__foot">
          @if (editing(); as entry) {
            <span class="help">Added {{ added(entry) }} by {{ entry.createdBy }}</span>
          }
          <button class="btn" type="button" (click)="close()">Cancel</button>
          <button class="btn btn--primary" type="submit" [attr.aria-disabled]="saving() || null">
            @if (saving()) {
              <span class="spin" aria-hidden="true"><i></i><i></i><i></i></span><span>Saving…</span>
            } @else {
              <app-icon [name]="editing() ? 'check' : 'plus'" /><span>{{ editing() ? 'Save entry' : 'Add knowledge entry' }}</span>
            }
          </button>
        </div>
      </form>
    </dialog>
  `,
})
export class KnowledgeDialog implements UnsavedWork {
  private readonly service = inject(KnowledgeService);
  private readonly unsaved = inject(UnsavedChanges);
  private readonly injector = inject(Injector);
  private readonly document = inject(DOCUMENT);
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');

  /** The page's record: a new entry goes on it, or on one of its components. */
  readonly record = input.required<RecordResponse>();

  /** The entry was saved: the page shows it. */
  readonly saved = output<KnowledgeEntry>();

  protected readonly parts = PARTS;
  protected readonly solutionMarks = { required: true, local: false, edited: false, todo: false };

  private readonly model = signal<EntryDraft>({ ...BLANK });
  private start: EntryDraft = { ...BLANK };
  private readonly placed = signal<readonly PlacedError[]>([]);

  protected readonly form = form(this.model, (draft) => {
    required(draft.title, { message: 'Enter a title.' });
    maxLength(draft.title, MAX_TITLE, { message: `Use at most ${MAX_TITLE} characters.` });
    validateTree(draft, ({ fieldTree }) => standing(fieldTree, this.placed()));
  });

  protected readonly editing = signal<KnowledgeEntry | null>(null);
  protected readonly saving = signal(false);
  protected readonly attempted = signal(false);
  protected readonly problem = signal<string | null>(null);
  protected readonly tagErrors = signal<readonly string[]>([]);
  /** Set after a 409 with a stamp: someone else saved this entry; their version can be loaded. */
  protected readonly theirs = signal(false);
  /** Closing (or leaving) with typed text asks first. */
  protected readonly asking = signal(false);
  /** The rich-text editors are made the first time the drawer opens, and kept. */
  protected readonly shownOnce = signal(false);
  private resolveAsk: ((leave: boolean) => void) | null = null;
  private unregister: (() => void) | null = null;

  /** Where a new entry can go: the record, and on a system each of its components. */
  protected readonly places = computed(() => {
    const record = this.record();
    if (this.editing() || record.kind !== 'system') {
      return [{ id: record.id, name: record.name }];
    }

    return [
      { id: record.id, name: 'Whole system' },
      ...record.components.flatMap((c) => [{ id: c.id, name: c.name }, ...c.children.map((child) => ({ id: child.id, name: `${c.name} › ${child.name}` }))]),
    ];
  });

  protected readonly where = computed(() => {
    const entry = this.editing();
    return entry ? entry.recordName : this.record().name;
  });

  constructor() {
    inject(DestroyRef).onDestroy(() => this.unregister?.());
  }

  /** Opens the drawer for a new entry, on the record (or one of its components, chosen in the drawer). */
  open(): void {
    this.fill(null, { ...BLANK, recordId: this.record().id });
  }

  /** Opens the drawer on an entry, to edit it. */
  edit(entry: KnowledgeEntry): void {
    this.fill(entry, draftOf(entry));
  }

  /** Whether the drawer was last opened on an existing entry (the page says "Saved" rather than "Added"). */
  get wasEditing(): boolean {
    return this.editing() !== null;
  }

  hasUnsavedChanges(): boolean {
    return this.dialog().nativeElement.open && JSON.stringify(this.model()) !== JSON.stringify(this.start);
  }

  confirmLeave(): Promise<boolean> {
    return this.ask();
  }

  protected part(key: 'symptoms' | 'cause' | 'solution'): FieldTree<unknown> {
    return this.form[key] as unknown as FieldTree<unknown>;
  }

  /** The messages on a part: after a first try at saving (the API's at once). */
  protected shown(node: FieldTree<string>): string[] {
    return this.attempted() ? messagesOf(node as unknown as FieldTree<unknown>) : [];
  }

  protected added(entry: KnowledgeEntry): string {
    return formatMoment(entry.createdAt);
  }

  /** Close, Cancel and Escape: with typed text, ask first. */
  protected async close(): Promise<void> {
    if (!this.hasUnsavedChanges() || (await this.ask())) {
      this.dialog().nativeElement.close();
    }
  }

  protected cancel(event: Event): void {
    event.preventDefault();
    void this.close();
  }

  protected closed(): void {
    this.saving.set(false);
    this.asking.set(false);
    this.unregister?.();
    this.unregister = null;
  }

  protected answer(leave: boolean): void {
    const resolve = this.resolveAsk;
    this.resolveAsk = null;
    this.asking.set(false);
    resolve?.(leave);
    if (!leave) {
      this.document.getElementById('kb-t')?.focus();
    }
  }

  protected beforeUnload(event: BeforeUnloadEvent): void {
    if (this.hasUnsavedChanges()) {
      event.preventDefault();
    }
  }

  protected async save(event: Event): Promise<void> {
    event.preventDefault();
    if (this.saving()) {
      return;
    }

    this.attempted.set(true);
    // The solution's editor shows its messages at once, so its "required" is said only after a try at saving.
    this.placed.set(this.model().solution.trim() === '' ? placeErrors(this.form, { solution: ['Enter a solution.'] }) : []);
    this.problem.set(null);
    this.tagErrors.set([]);
    if (this.form().invalid()) {
      this.form().errorSummary()[0]?.fieldTree().focusBoundControl();
      return;
    }

    const draft = this.model();
    const text: EntryText = {
      title: draft.title.trim(),
      symptoms: draft.symptoms || null,
      cause: draft.cause || null,
      solution: draft.solution,
      tags: tagsOf(draft.tags),
    };
    this.saving.set(true);
    try {
      const editing = this.editing();
      const saved = editing ? await this.service.update(editing.id, text, editing.concurrencyStamp) : await this.service.add(draft.recordId, text);
      this.start = this.model();
      this.dialog().nativeElement.close();
      this.saved.emit(saved);
    } catch (error) {
      this.refused(error);
    } finally {
      this.saving.set(false);
    }
  }

  /** After someone else's save: their version replaces what was typed (the person chose so). */
  protected async loadTheirs(): Promise<void> {
    const editing = this.editing();
    if (!editing) {
      return;
    }

    try {
      const current = await this.service.get(editing.id);
      this.fill(current, draftOf(current));
    } catch (error) {
      this.problem.set(actionFailure(error, 'read knowledge entries'));
    }
  }

  private refused(error: unknown): void {
    const problems = validationErrors(error);
    const conflict = conflictOf(error);
    if (problems) {
      const placed = placeErrors(this.form, Object.fromEntries(Object.entries(problems).filter(([key]) => !key.startsWith('tags'))));
      this.placed.set(placed.filter((p) => p.trail.length > 0));
      const tags = Object.entries(problems).filter(([key]) => key.startsWith('tags')).flatMap(([, messages]) => messages);
      this.tagErrors.set(tags);
      const rest = placed.filter((p) => p.trail.length === 0).map((p) => p.message);
      this.problem.set(rest.length > 0 ? rest.join(' ') : null);
      this.form().errorSummary()[0]?.fieldTree().focusBoundControl();
    } else if (conflict?.stamp) {
      this.theirs.set(true);
      this.problem.set('Someone else saved this entry while you were writing. What you typed is still here: copy what you need, then load their version and add it again.');
    } else if (conflict) {
      this.problem.set(conflict.title);
    } else {
      this.problem.set(actionFailure(error, this.editing() ? 'edit knowledge entries' : 'add knowledge entries'));
    }
  }

  private fill(entry: KnowledgeEntry | null, draft: EntryDraft): void {
    this.editing.set(entry);
    this.model.set(draft);
    this.start = { ...draft };
    this.placed.set([]);
    this.attempted.set(false);
    this.problem.set(null);
    this.tagErrors.set([]);
    this.theirs.set(false);
    this.asking.set(false);
    this.shownOnce.set(true);
    const dialog = this.dialog().nativeElement;
    if (!dialog.open) {
      dialog.showModal();
    }

    this.unregister?.();
    this.unregister = this.unsaved.register(this);
    afterNextRender(() => this.document.getElementById('kb-t')?.focus(), { injector: this.injector });
  }

  private ask(): Promise<boolean> {
    this.resolveAsk?.(false);
    this.asking.set(true);
    afterNextRender(() => this.dialog().nativeElement.querySelector<HTMLButtonElement>('.note .linkbtn:last-child')?.focus(), { injector: this.injector });
    return new Promise((resolve) => (this.resolveAsk = resolve));
  }
}

function draftOf(entry: KnowledgeEntry): EntryDraft {
  return { recordId: entry.recordId, title: entry.title, symptoms: entry.symptoms ?? '', cause: entry.cause ?? '', solution: entry.solution, tags: entry.tags.join(', ') };
}
```

In `client/src/app/records/knowledge-entries.ts`, replace:

```ts
import { DOCUMENT } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import type { KnowledgeEntry } from '../api/types';
```

with:

```ts
import { DOCUMENT } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, input, output, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import type { KnowledgeEntry } from '../api/types';
```

In `client/src/app/records/knowledge-entries.ts`, replace:

```ts
/**
 * A record's common problems and solutions, newest first, including its components' (each names the component it is
 * on). Each entry's title opens and closes it; all start open. Symptoms, cause and solution are rich text.
 */
@Component({
```

with:

```ts
/**
 * A record's common problems and solutions, newest first, including its components' (each names the component it is
 * on). Each entry's title opens and closes it; all start open. Symptoms, cause and solution are rich text. Editors
 * get an Edit button on each.
 */
@Component({
```

In `client/src/app/records/knowledge-entries.ts`, replace:

```ts
              </span>
            }
          </p>
          <dl class="kb__body" [id]="entry.anchor + '-body'" [hidden]="closed().has(entry.id)">
```

with:

```ts
              </span>
            }
            @if (canEdit()) {
              <button class="btn btn--sm btn--quiet kb__edit" type="button" (click)="edit.emit(entry.source)"><app-icon name="edit" size="xs" />Edit<span class="sr-only"> {{ entry.displayNumber }}</span></button>
            }
          </p>
          <dl class="kb__body" [id]="entry.anchor + '-body'" [hidden]="closed().has(entry.id)">
```

In `client/src/app/records/knowledge-entries.ts`, replace:

```ts
  readonly recordId = input.required<string>();

  protected readonly closed = signal<ReadonlySet<string>>(new Set());

  protected readonly shown = computed(() =>
    this.entries().map((entry) => ({
      ...entry,
      anchor: entryAnchor(entry),
      number: entry.displayNumber.replace(/^KB-/, ''),
```

with:

```ts
  readonly recordId = input.required<string>();

  /** Editors may edit an entry (in the knowledge drawer). */
  readonly canEdit = input(false);

  /** "Edit" was pressed on an entry. */
  readonly edit = output<KnowledgeEntry>();

  protected readonly closed = signal<ReadonlySet<string>>(new Set());

  protected readonly shown = computed(() =>
    this.entries().map((entry) => ({
      ...entry,
      source: entry,
      anchor: entryAnchor(entry),
      number: entry.displayNumber.replace(/^KB-/, ''),
```

Create `client/src/app/records/knowledge.service.ts`:

```ts
import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { apiBase, type KnowledgeEntry } from '../api/types';

/** What an entry says: its title, symptoms, cause and solution (rich text) and its tags. */
export interface EntryText {
  readonly title: string;
  readonly symptoms: string | null;
  readonly cause: string | null;
  readonly solution: string;
  readonly tags: readonly string[];
}

/**
 * Knowledge entries (spec 1, 4.5): each is saved on its own, so adding or editing one never touches its record or
 * conflicts with someone's open edit of it. Two people editing the same entry can conflict (409 with its stamp).
 */
@Injectable({ providedIn: 'root' })
export class KnowledgeService {
  private readonly http = inject(HttpClient);

  /** POST records/{id}/knowledge-entries: files the entry on a system or component, with the next KB number. */
  add(recordId: string, entry: EntryText): Promise<KnowledgeEntry> {
    return firstValueFrom(this.http.post<KnowledgeEntry>(`${apiBase}/records/${encodeURIComponent(recordId)}/knowledge-entries`, entry));
  }

  /** PUT knowledge-entries/{id}: the whole entry, with the stamp it was read with. */
  update(id: string, entry: EntryText, concurrencyStamp: string): Promise<KnowledgeEntry> {
    return firstValueFrom(this.http.put<KnowledgeEntry>(`${apiBase}/knowledge-entries/${encodeURIComponent(id)}`, { ...entry, concurrencyStamp }));
  }

  /** GET knowledge-entries/{id}: the entry as it is now. */
  get(id: string): Promise<KnowledgeEntry> {
    return firstValueFrom(this.http.get<KnowledgeEntry>(`${apiBase}/knowledge-entries/${encodeURIComponent(id)}`));
  }
}
```

In `client/src/app/records/record-page.html`, replace:

```html
            <button class="btn" type="button" (click)="createDialog.open()"><app-icon name="plus" />Add component</button>
          }
          <a class="btn btn--primary" [routerLink]="['/' + (r.kind === 'system' ? 'systems' : 'components'), r.id, 'edit']"><app-icon name="edit" />Edit</a>
        }
```

with:

```html
            <button class="btn" type="button" (click)="createDialog.open()"><app-icon name="plus" />Add component</button>
          }
          <button class="btn" type="button" (click)="knowledgeDialog.open()"><app-icon name="plus" />Add knowledge entry</button>
          <a class="btn btn--primary" [routerLink]="['/' + (r.kind === 'system' ? 'systems' : 'components'), r.id, 'edit']"><app-icon name="edit" />Edit</a>
        }
```

In `client/src/app/records/record-page.html`, replace:

```html
    <app-add-link-dialog #addLinkDialog [record]="r" [system]="parentSystem()" [links]="linkList()" (added)="linkAdded($event)" />
    <app-remove-link-dialog #removeLinkDialog [record]="r" [system]="parentSystem()" (removed)="linkRemoved($event)" />
    <app-create-dialog #createDialog kind="component" [system]="r.kind === 'system' ? r : (parentSystem() ?? null)" [parentId]="r.kind === 'component' ? r.id : null" />

```

with:

```html
    <app-add-link-dialog #addLinkDialog [record]="r" [system]="parentSystem()" [links]="linkList()" (added)="linkAdded($event)" />
    <app-remove-link-dialog #removeLinkDialog [record]="r" [system]="parentSystem()" (removed)="linkRemoved($event)" />
    <app-knowledge-dialog #knowledgeDialog [record]="r" (saved)="entrySaved($event, !knowledgeDialog.wasEditing)" />
    <app-create-dialog #createDialog kind="component" [system]="r.kind === 'system' ? r : (parentSystem() ?? null)" [parentId]="r.kind === 'component' ? r.id : null" />

```

In `client/src/app/records/record-page.html`, replace:

```html
        }

        @if (entryList().length > 0 || entries.error()) {
          <section class="rsec" id="sec-panel-knowledge" aria-labelledby="h-panel-knowledge">
            <div class="rsec__head">
              <span class="rsec__no">{{ number(1 + (otherComponents().length > 0 ? 1 : 0) + (hasLinks() ? 1 : 0) + (attachments().length > 0 ? 1 : 0)) }}</span>
              <h2 class="rsec__title" id="h-panel-knowledge" tabindex="-1">Common problems and solutions</h2>
              <span class="rsec__end">Newest first</span>
            </div>
            <div class="rsec__body rsec__body--flush">
              @if (entries.error()) {
                <p class="rsec__group">The knowledge entries didn’t load. <button class="linkbtn" type="button" (click)="entries.reload()">Try again</button></p>
              } @else {
                <app-knowledge-entries [entries]="entryList()" [recordId]="r.id" />
              }
            </div>
```

with:

```html
        }

        @if (hasKnowledge()) {
          <section class="rsec" id="sec-panel-knowledge" aria-labelledby="h-panel-knowledge">
            <div class="rsec__head">
              <span class="rsec__no">{{ number(1 + (otherComponents().length > 0 ? 1 : 0) + (hasLinks() ? 1 : 0) + (attachments().length > 0 ? 1 : 0)) }}</span>
              <h2 class="rsec__title" id="h-panel-knowledge" tabindex="-1">Common problems and solutions</h2>
              <span class="rsec__end">
                @if (entryList().length > 0) {
                  <span>Newest first</span>
                }
                @if (canEdit() && !r.isArchived) {
                  <button class="btn btn--sm" type="button" (click)="knowledgeDialog.open()"><app-icon name="plus" size="xs" />Add knowledge entry</button>
                }
              </span>
            </div>
            <div class="rsec__body rsec__body--flush">
              @if (entries.error()) {
                <p class="rsec__group">The knowledge entries didn’t load. <button class="linkbtn" type="button" (click)="entries.reload()">Try again</button></p>
              } @else if (entryList().length === 0) {
                <p class="rsec__group muted">No problems recorded yet. When someone fixes something on {{ r.name }}, choose “Add knowledge entry” and write down the symptoms, the cause and the fix.</p>
              } @else {
                <app-knowledge-entries [entries]="entryList()" [recordId]="r.id" [canEdit]="canEdit() && !r.isArchived" (edit)="knowledgeDialog.edit($event)" />
              }
            </div>
```

In `client/src/app/records/record-page.ts`, replace:

```ts
import { connectTo, dependents, inBatches, instanceText, isDatabase, isDatabaseServer, needingSystems, stepsIn } from './databases';
import { CreateDialog } from './create-dialog';
import { KnowledgeEntries, entryAnchor } from './knowledge-entries';
import { OnCall } from './on-call';
```

with:

```ts
import { connectTo, dependents, inBatches, instanceText, isDatabase, isDatabaseServer, needingSystems, stepsIn } from './databases';
import { CreateDialog } from './create-dialog';
import { KnowledgeDialog } from './knowledge-dialog';
import { KnowledgeEntries, entryAnchor } from './knowledge-entries';
import { OnCall } from './on-call';
```

In `client/src/app/records/record-page.ts`, replace:

```ts
@Component({
  selector: 'app-record-page',
  imports: [AddLinkDialog, ArchiveDialog, AttachmentsList, ComponentsTable, CreateDialog, DatabaseRack, Icon, KnowledgeEntries, LinksList, OnCall, RecordPlate, RecordSection, RemoveLinkDialog, ReviewDialog, RouterLink],
  // The field types (and every display) load with the record screens, not with the sign-in page.
  providers: [provideFieldTypes(), { provide: RecordContext, useExisting: forwardRef(() => RecordPage) }],
```

with:

```ts
@Component({
  selector: 'app-record-page',
  imports: [AddLinkDialog, ArchiveDialog, AttachmentsList, ComponentsTable, CreateDialog, DatabaseRack, Icon, KnowledgeDialog, KnowledgeEntries, LinksList, OnCall, RecordPlate, RecordSection, RemoveLinkDialog, ReviewDialog, RouterLink],
  // The field types (and every display) load with the record screens, not with the sign-in page.
  providers: [provideFieldTypes(), { provide: RecordContext, useExisting: forwardRef(() => RecordPage) }],
```

In `client/src/app/records/record-page.ts`, replace:

```ts
  private readonly templates = inject(TemplatesService);
  private readonly recordsService = inject(RecordsService);

  /** From the route: the record's id, and whether it is a system or a component. */
```

with:

```ts
  private readonly templates = inject(TemplatesService);
  private readonly recordsService = inject(RecordsService);
  private readonly router = inject(Router);

  /** From the route: the record's id, and whether it is a system or a component. */
```

In `client/src/app/records/record-page.ts`, replace:

```ts
    }

    if (this.entryList().length > 0) {
      items.push({ id: 'sec-panel-knowledge', label: 'Problems', count: this.entryList().length });
    }
```

with:

```ts
    }

    if (this.hasKnowledge()) {
      items.push({ id: 'sec-panel-knowledge', label: 'Problems', count: this.entryList().length });
    }
```

In `client/src/app/records/record-page.ts`, replace:

```ts

    // Choosing the same #section again is a navigation the router skips: go there anyway.
    const router = inject(Router);
    router.events
      .pipe(
```

with:

```ts

    // Choosing the same #section again is a navigation the router skips: go there anyway.
    const router = this.router;
    router.events
      .pipe(
```

In `client/src/app/records/record-page.ts`, replace:

```ts
    );
    afterNextRender(() => this.host.nativeElement.querySelector<HTMLElement>(changed.isArchived ? '#arch-title' : '#rec-title')?.focus(), { injector: this.injector });
  }

```

with:

```ts
    );
    afterNextRender(() => this.host.nativeElement.querySelector<HTMLElement>(changed.isArchived ? '#arch-title' : '#rec-title')?.focus(), { injector: this.injector });
  }

  /** The knowledge section shows when there are entries, and to Editors on an active record, who can add the first. */
  protected readonly hasKnowledge = computed(() => this.entryList().length > 0 || !!this.entries.error() || (this.canEdit() && !this.loaded()?.isArchived));

  /**
   * An entry was added or edited: the list is read again, and the page goes to the entry (its address names it, as
   * an entry opened from the Knowledge list does), open and flashed.
   */
  protected entrySaved(entry: KnowledgeEntry, added: boolean): void {
    this.toasts.show(added ? `Added ${entry.displayNumber} to ${entry.recordName}.` : `Saved ${entry.displayNumber}.`);
    this.entries.reload();
    this.handled = null;
    void this.router.navigate([], { fragment: entryAnchor(entry), replaceUrl: true });
  }

```

In `client/src/styles.css`, replace:

```css
@import './styles/links.css';
@import './styles/databases.css';
```

with:

```css
@import './styles/links.css';
@import './styles/databases.css';
@import './styles/knowledge.css';
```

In `client/src/styles/components.css`, replace:

```css

/* A dialog's own element takes no place in the screen's column: only an open dialog shows, over the page */
.screen > :is(app-review-dialog, app-archive-dialog, app-create-dialog, app-add-link-dialog, app-remove-link-dialog) { display: contents; }
```

with:

```css

/* A dialog's own element takes no place in the screen's column: only an open dialog shows, over the page */
.screen > :is(app-review-dialog, app-archive-dialog, app-create-dialog, app-add-link-dialog, app-remove-link-dialog, app-knowledge-dialog) { display: contents; }
```

Create `client/src/styles/knowledge.css`:

```css
/* =====================================================================
   SUB-PROJECT 2c: KNOWLEDGE ENTRIES (the drawer of docs/design-samples/direction-a-nameplate.html)
   "Add knowledge entry" and an entry's Edit slide in from the right, over the record.
   ===================================================================== */
.drawer {
  margin: 0 0 0 auto; height: 100vh; max-height: 100vh; width: min(var(--drawer-w), 100vw); padding: 0;
  background: var(--c-raised); border: 0; border-left: var(--line-2) solid var(--c-plate-edge); box-shadow: var(--sh-pop);
}
.drawer form { display: flex; flex-direction: column; height: 100%; }
.drawer .modal__body { flex: 1; }
.drawer[open] { animation: slide var(--dur-slow) var(--ease); }
@keyframes slide { from { transform: translateX(var(--s-8)); opacity: 0; } to { transform: none; opacity: 1; } }
.drawer .rtx__area { min-height: calc(var(--control-h) * 2); }

/* An entry's Edit button, beside its date */
.kb__edit { margin-left: auto; }

@media (prefers-reduced-motion: reduce) {
  .drawer[open] { animation: none; }
}
```

- [ ] **Step 4: Run the tests**

```bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error")
(cd client && npm run build 2>&1 | grep -E "index.html|eval|WARNING")
```

Expected:

```text
      Tests  548 passed (548)
All files pass linting.
index.html has no inline scripts or event handlers.
No script uses eval or new Function.
```

- [ ] **Step 5: Commit**

```bash
git add client/src/app/app.routes.ts \
  client/src/app/knowledge/knowledge-list.html \
  client/src/app/knowledge/knowledge-list.spec.ts \
  client/src/app/records/knowledge-dialog.spec.ts \
  client/src/app/records/knowledge-dialog.ts \
  client/src/app/records/knowledge-entries.ts \
  client/src/app/records/knowledge.service.ts \
  client/src/app/records/record-page.html \
  client/src/app/records/record-page.spec.ts \
  client/src/app/records/record-page.ts \
  client/src/styles.css \
  client/src/styles/components.css \
  client/src/styles/knowledge.css
git commit -m "feat(client): Add knowledge entry and an entry's Edit, in the sample's drawer, saved on their own

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 2: The Attachments panel and the upload queue

Decisions 29 and 30. The record page's Attachments panel becomes the approved sample `uploads.html`: a drop bay with
"Add files" for Editors, the intake list with a meter per file, the record's images shown in place and its other
files to download, each saying where the record uses it, and a delete that asks first or says where the file is still
used. `UploadQueue` sends the files, two at a time, for the whole app; `files.ts` holds the checks and the plain
words. The fixtures gain `UPLOAD_LIMITS` and `FIXED_UPLOAD_LIMITS`.

**Files:**
- Create: `client/src/app/records/attachments/attachments-panel.ts`, `client/src/app/records/attachments/attachments.service.ts`, `client/src/app/records/attachments/delete-file-dialog.ts`, `client/src/app/records/attachments/files.ts`, `client/src/app/records/attachments/intake.ts`, `client/src/app/records/attachments/uploads.ts`, `client/src/styles/files.css`
- Modify: `client/src/app/fields/types/attachment.ts`, `client/src/app/records/record-page.html`, `client/src/app/records/record-page.ts`, `client/src/app/records/record-panels.ts`, `client/src/styles.css`, `client/src/styles/components.css`, `client/src/styles/record.css`
- Test: `client/src/app/records/attachments/attachments-panel.spec.ts`, `client/src/app/records/attachments/files.spec.ts`, `client/src/app/records/attachments/uploads.spec.ts`, `client/src/app/records/record-page.spec.ts`, `client/src/app/records/testing.ts`

- [ ] **Step 1: Write the failing tests**

Create `client/src/app/records/attachments/attachments-panel.spec.ts`:

```ts
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Component, signal, viewChild } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import type { Attachment, RecordResponse } from '../../api/types';
import { supportDialogs, words } from '../../testing';
import { HARBOR_ID, UPLOAD_LIMITS, harbor } from '../testing';
import { AttachmentsPanel } from './attachments-panel';
import { DeleteFileDialog } from './delete-file-dialog';
import { UploadLimitsService, UploadQueue } from './uploads';

const diagram: Attachment = {
  id: '0199b1a0-0000-7000-8000-00000000d1a6', recordId: HARBOR_ID, fileName: 'harbor-architecture.png', contentType: 'image/png',
  sizeBytes: 188_416, sha256: 'ab', inline: true, uploadedAt: '2026-09-02T15:00:00Z', uploadedBy: 'Dana Whitfield',
};
const runbook: Attachment = { ...diagram, id: '0199b1a0-0000-7000-8000-0000000000f1', fileName: 'harbor-dr-runbook.pdf', contentType: 'application/pdf', sizeBytes: 1_258_291, inline: false, uploadedAt: '2026-09-30T15:00:00Z', uploadedBy: 'Marcus Lee' };

/** Harbor HR with its diagram in the long description. */
function record(): RecordResponse {
  const r = harbor();
  return { ...r, values: { ...r.values, longDescription: `<p>How it fits.</p><img src="attachment:${diagram.id}" alt="Diagram">` } };
}

@Component({
  selector: 'app-host',
  imports: [AttachmentsPanel, DeleteFileDialog],
  template: `
    <app-attachments-panel [record]="record" [attachments]="files()" [canEdit]="canEdit()" (added)="added.set($event)" (remove)="dialog().open($event)" />
    <app-delete-file-dialog [record]="record" (deleted)="deleted.set($event)" />
  `,
})
class Host {
  readonly record = record();
  readonly files = signal<readonly Attachment[]>([diagram, runbook]);
  readonly canEdit = signal(true);
  readonly added = signal<Attachment | null>(null);
  readonly deleted = signal<Attachment | null>(null);
  readonly dialog = viewChild.required(DeleteFileDialog);
  readonly panel = viewChild.required(AttachmentsPanel);
}

describe('the Attachments panel', () => {
  let http: HttpTestingController;
  const limits = signal<typeof UPLOAD_LIMITS | null>(UPLOAD_LIMITS);
  const ensure = vi.fn();

  beforeEach(() => {
    supportDialogs();
    limits.set(UPLOAD_LIMITS);
    ensure.mockClear();
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([]), { provide: UploadLimitsService, useValue: { value: limits, ensure } }],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  async function render() {
    const fixture = TestBed.createComponent(Host);
    await fixture.whenStable();
    return { fixture, page: fixture.nativeElement as HTMLElement };
  }

  it('offers Editors a drop bay, then shows images in place and other files to download, each saying where it is used', async () => {
    const { page } = await render();

    expect(words(page.querySelector('.bay'))).toBe('Drop files here to attach them Images (PNG, JPEG, GIF, WebP) show on this page; other files are downloads. Up to 25 MB each. Add files');
    expect(words(page.querySelector('.figure figcaption'))).toBe('PNG harbor-architecture.png PNG image · 184 KB Used in Long description Open full size harbor-architecture.png (opens in a new tab)');
    expect(page.querySelector('.figure img')?.getAttribute('src')).toBe(`/api/v1/attachments/${diagram.id}`);
    expect(words(page.querySelector('.files li'))).toBe('PDF harbor-dr-runbook.pdf PDF · 1.2 MB Added Sep 30 by Marcus Lee Download harbor-dr-runbook.pdf');
    expect(page.querySelector('.files a')?.getAttribute('href')).toBe(`/api/v1/attachments/${runbook.id}`);
    expect(page.querySelector('.files a')?.hasAttribute('download')).toBe(true);
  });

  it('leaves the size limit out until it is known, and asks for it again', async () => {
    limits.set(null);
    const { page } = await render();

    expect(words(page.querySelector('.bay__txt'))).toBe('Drop files here to attach them Images (PNG, JPEG, GIF, WebP) show on this page; other files are downloads.');
    expect(ensure).toHaveBeenCalled();
  });

  it('shows Readers the files only', async () => {
    const { fixture, page } = await render();
    fixture.componentInstance.canEdit.set(false);
    await fixture.whenStable();

    expect(page.querySelector('.bay')).toBeNull();
    expect(page.querySelector('[aria-label^="Delete"]')).toBeNull();
  });

  it('lists files on their way in, then shows each file that arrived and clears the list', async () => {
    const { fixture, page } = await render();
    const queue = fixture.debugElement.injector.get(UploadQueue);
    queue.add(HARBOR_ID, [new File([new Uint8Array(10)], 'fw-edge-02-rule.png'), new File(['<svg/>'], 'harbor-network.svg')]);
    await fixture.whenStable();

    expect(words(page.querySelector('.intake__strip'))).toBe('Adding files to Harbor HR 1 uploading · 1 refused');
    expect([...page.querySelectorAll('.up')].map((li) => words(li))).toEqual([
      'PNG fw-edge-02-rule.png PNG image · 1 KB Uploading Cancel fw-edge-02-rule.png 0% · 0 KB of 1 KB',
      'SVG harbor-network.svg SVG image · 1 KB Refused SVG files aren’t allowed. They can run scripts in a browser. Save it as PNG or PDF and add that instead.',
    ]);
    expect(page.querySelector('.up.is-bad [aria-label="Dismiss harbor-network.svg"]')).not.toBeNull();
    expect(page.querySelector('.intake [aria-live="polite"]')?.textContent).toBe('harbor-network.svg refused. SVG files aren’t allowed.');

    queue.dismiss(queue.uploads()[1]!.id);
    const added = { ...diagram, id: 'new-1', fileName: 'fw-edge-02-rule.png' };
    http.expectOne({ method: 'POST', url: `/api/v1/records/${HARBOR_ID}/attachments` }).flush(added);
    await fixture.whenStable();

    expect(fixture.componentInstance.added()).toEqual(added);
    expect(page.querySelector('.intake')).toBeNull();
  });

  it('asks before deleting a file nothing uses, and deletes it', async () => {
    const { fixture, page } = await render();
    page.querySelector<HTMLButtonElement>('[aria-label="Delete harbor-dr-runbook.pdf"]')!.click();
    await fixture.whenStable();
    const dialog = page.querySelector<HTMLDialogElement>('app-delete-file-dialog dialog')!;

    expect(words(dialog.querySelector('h2'))).toBe('Delete this file?');
    expect(words(dialog.querySelector('#del-lede'))).toBe('Nothing on Harbor HR uses it. Deleting it removes it for everyone, and it can’t be brought back.');
    expect(document.activeElement?.textContent?.trim()).toBe('Cancel');

    dialog.querySelector<HTMLButtonElement>('[type="submit"]')!.click();
    http.expectOne({ method: 'DELETE', url: `/api/v1/attachments/${runbook.id}` }).flush(null, { status: 204, statusText: 'No Content' });
    await fixture.whenStable();

    expect(fixture.componentInstance.deleted()).toEqual(runbook);
  });

  it('says where a file is still used instead of deleting it', async () => {
    const { fixture, page } = await render();
    page.querySelector<HTMLButtonElement>('[aria-label="Delete harbor-architecture.png"]')!.click();
    await fixture.whenStable();
    const dialog = page.querySelector<HTMLDialogElement>('app-delete-file-dialog dialog')!;

    expect(words(dialog.querySelector('h2'))).toBe('This file is in use');
    expect(words(dialog.querySelector('#del-lede'))).toBe('Harbor HR still uses harbor-architecture.png, so it can’t be deleted. Take it out of Long description, save the record, then delete the file.');
    expect(words(dialog.querySelector('.plist'))).toBe('Overview Long description Image in the text');
    expect(dialog.querySelector('.modal__foot a')?.getAttribute('href')).toBe(`/systems/${HARBOR_ID}/edit`);
    expect(dialog.querySelector('[type="submit"]')).toBeNull();
  });

  it('opens the file chooser from the page', async () => {
    const { fixture, page } = await render();
    const click = vi.spyOn(page.querySelector<HTMLInputElement>('input[type="file"]')!, 'click');

    fixture.componentInstance.panel().choose();

    expect(click).toHaveBeenCalled();
  });
});

```

Create `client/src/app/records/attachments/files.spec.ts`:

```ts
import { HttpErrorResponse } from '@angular/common/http';
import { harbor } from '../testing';
import { checkFile, extensionOf, fileUses, kindName, plateCode, uploadFailure } from './files';

const LIMITS = { maxBytes: 25 * 1024 * 1024, maxSizeText: '25 MB', extensions: ['png', 'jpg', 'pdf', 'docx', 'zip'] };
const file = (name: string, size = 1000) => ({ name, size });
const refused = (status: number, body: unknown) => new HttpErrorResponse({ status, error: body });

describe('files', () => {
  it('name their kind and plate as people read them', () => {
    expect(['harbor.PNG', 'Contract.docx', 'notes', 'x.log'].map(extensionOf)).toEqual(['png', 'docx', '', 'log']);
    expect(['harbor.PNG', 'Contract.docx', 'notes', 'x.dat'].map(kindName)).toEqual(['PNG image', 'Word document', 'File', 'DAT file']);
    expect(['a.jpeg', 'b.xlsx', 'c'].map(plateCode)).toEqual(['JPEG', 'XLSX', 'FILE']);
  });

  it('refuse before sending a file of a type that runs scripts, one not allowed, one without a type, and one too large', () => {
    expect(checkFile(file('harbor-network.svg'), LIMITS)).toEqual({ title: 'SVG files aren’t allowed.', fix: 'They can run scripts in a browser. Save it as PNG or PDF and add that instead.' });
    expect(checkFile(file('notes.rtf'), LIMITS)).toEqual({ title: '.rtf files aren’t allowed here.', fix: 'VITALS takes PNG, JPG, PDF, DOCX and ZIP. Ask a VITALS administrator if you need another type.' });
    expect(checkFile(file('README'), LIMITS)?.title).toBe('The file needs an extension.');
    expect(checkFile(file('payroll-run-recording.zip', 31.4 * 1024 * 1024), LIMITS)).toEqual({ title: 'It’s 31.4 MB, larger than 25 MB.', fix: 'Files can be up to 25 MB. Compress it or split it, then add it again.' });
    expect(checkFile(file('payroll-calendar-2027.pdf', 9.8 * 1024 * 1024), LIMITS)).toBeNull();
  });

  it('say why the API refused a file, and when one stopped and can be sent again', () => {
    expect(uploadFailure(refused(400, { title: 'Invalid', errors: { file: ['The file’s content is not a .pdf file.'.replace('’', "'")] } }), 'invoice.pdf')).toEqual({
      refusal: { title: 'Its content isn’t a PDF, though its name ends in .pdf.', fix: 'It may be damaged, or another kind of file renamed. Open it to check, save it again as PDF, then add it.' },
      stopped: false,
    });
    expect(uploadFailure(refused(400, { errors: { file: ['The file is empty.'] } }), 'empty.txt')).toEqual({ refusal: { title: 'The file is empty.', fix: null }, stopped: false });
    expect(uploadFailure(refused(413, { title: 'The file is larger than the limit of 25 MB.' }), 'big.zip').refusal.title).toBe('The file is larger than the limit of 25 MB.');
    expect(uploadFailure(refused(0, null), 'a.pdf')).toEqual({
      refusal: { title: 'VITALS couldn’t reach the server. The file wasn’t saved.', fix: 'Check your connection, then try again. It starts from the beginning.' },
      stopped: true,
    });
    expect(uploadFailure(refused(503, null), 'a.pdf').stopped).toBe(true);
    expect(uploadFailure(refused(403, null), 'a.pdf').refusal.title).toBe('Your role can’t add files.');
  });

  it('stop, to be sent again, a file the server was too busy for, gave up waiting on, or that a lapsed session lost', () => {
    expect(uploadFailure(refused(429, null), 'a.pdf')).toEqual({ refusal: { title: 'Too many uploads at once. The file wasn’t saved.', fix: 'Try again in a minute.' }, stopped: true });
    expect(uploadFailure(refused(408, null), 'a.pdf')).toEqual({ refusal: { title: 'The server stopped waiting for the file. It wasn’t saved.', fix: 'Try again. It starts from the beginning.' }, stopped: true });
    expect(uploadFailure(refused(401, null), 'a.pdf')).toEqual({ refusal: { title: 'Your session ended. The file wasn’t saved.', fix: 'Sign in again, then add it again.' }, stopped: true });
  });

  it('find where the record uses each file: an image in rich text, or a file in an attachment field', () => {
    const image = '0199b1a0-0000-7000-8000-00000000d1a6';
    const runbook = '0199b1a0-0000-7000-8000-0000000000f1';
    const record = harbor();
    const withFiles = {
      layout: [...record.layout, { key: 'ops', title: 'Operations', order: 90, source: 'record' as const, fields: [{ key: 'runbooks', section: 'ops', label: 'Runbooks', type: 'attachment', settings: null, help: null, required: false, order: 10, pinned: false, source: 'record' as const }] }],
      values: { ...record.values, longDescription: `<p>See</p><img src="attachment:${image.toUpperCase()}" alt="Diagram">`, runbooks: { id: 'r', attachmentIds: [runbook] } },
    };

    const uses = fileUses(withFiles);

    expect(uses.get(image)).toEqual([{ fieldKey: 'longDescription', label: 'Long description', section: 'Overview', how: 'image' }]);
    expect(uses.get(runbook)).toEqual([{ fieldKey: 'runbooks', label: 'Runbooks', section: 'Operations', how: 'file' }]);
  });
});
```

Create `client/src/app/records/attachments/uploads.spec.ts`:

```ts
import { HttpEventType, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import type { Attachment, MeResponse } from '../../api/types';
import { AuthService } from '../../auth/auth.service';
import { FIXED_UPLOAD_LIMITS } from '../testing';
import { UploadQueue } from './uploads';

const RECORD = 'rec-1';
const file = (name: string, size = 1000) => new File([new Uint8Array(size)], name);
const attachment = (name: string): Attachment => ({ id: `a-${name}`, recordId: RECORD, fileName: name, contentType: 'application/pdf', sizeBytes: 1000, sha256: 'x', inline: false, uploadedAt: '2026-10-03T12:00:00Z', uploadedBy: 'Marcus Lee' });

describe('the upload queue', () => {
  let http: HttpTestingController;
  let queue: UploadQueue;
  const user = signal<MeResponse | null>({ id: 'u-1', userName: 'mlee', displayName: 'Marcus Lee', roles: ['Reader', 'Editor'] });

  beforeEach(() => {
    user.set({ id: 'u-1', userName: 'mlee', displayName: 'Marcus Lee', roles: ['Reader', 'Editor'] });
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), FIXED_UPLOAD_LIMITS, { provide: AuthService, useValue: { user } }],
    });
    http = TestBed.inject(HttpTestingController);
    queue = TestBed.inject(UploadQueue);
  });

  afterEach(() => http.verify());

  const posts = () => http.match({ method: 'POST', url: `/api/v1/records/${RECORD}/attachments` });

  it('sends two files at a time, each as one part named file, and the rest when one finishes', () => {
    queue.add(RECORD, [file('a.pdf'), file('b.pdf'), file('c.pdf')]);
    const first = posts();

    expect(first).toHaveLength(2);
    expect((first[0]!.request.body as FormData).get('file')).toBeInstanceOf(File);
    expect(queue.uploads().map((u) => u.state)).toEqual(['up', 'up', 'waiting']);

    first[0]!.flush(attachment('a.pdf'));
    expect(queue.uploads().map((u) => u.state)).toEqual(['done', 'up', 'up']);
    first[1]!.flush(attachment('b.pdf'));
    posts().forEach((request) => request.flush(attachment('c.pdf')));
    expect(queue.counts()).toEqual({ done: 3, up: 0, waiting: 0, refused: 0, stopped: 0 });
  });

  it('follows each file’s progress', () => {
    queue.add(RECORD, [file('a.pdf', 9800)]);
    const [request] = posts();
    request!.event({ type: HttpEventType.UploadProgress, loaded: 4900, total: 9800 });

    expect(queue.uploads()[0]).toMatchObject({ state: 'up', loaded: 4900, total: 9800 });
    request!.flush(attachment('a.pdf'));
  });

  it('refuses a file the limits rule out without sending it', () => {
    queue.add(RECORD, [file('harbor-network.svg'), file('a.pdf')]);

    expect(queue.uploads().map((u) => [u.state, u.problem?.title ?? null])).toEqual([['refused', 'SVG files aren’t allowed.'], ['up', null]]);
    const sent = posts();
    expect(sent).toHaveLength(1);
    sent[0]!.flush(attachment('a.pdf'));
  });

  it('stops a file the network lost, and sends it again from the beginning', () => {
    queue.add(RECORD, [file('a.pdf')]);
    posts()[0]!.error(new ProgressEvent('error'));

    expect(queue.uploads()[0]).toMatchObject({ state: 'stopped', problem: { title: 'VITALS couldn’t reach the server. The file wasn’t saved.' } });
    queue.retry(queue.uploads()[0]!.id);
    expect(queue.uploads()[0]!.state).toBe('up');
    posts()[0]!.flush(attachment('a.pdf'));
  });

  it('cancels a file on its way, and tells listeners of each file that arrived', () => {
    const arrived = vi.fn();
    queue.onAdded(arrived);
    queue.add(RECORD, [file('a.pdf'), file('b.pdf')], 'runbooks');
    const [a, b] = posts();

    queue.cancel(queue.uploads()[0]!.id);
    expect(a!.cancelled).toBe(true);
    b!.flush(attachment('b.pdf'));

    expect(arrived).toHaveBeenCalledWith(expect.objectContaining({ target: 'runbooks', attachment: attachment('b.pdf') }));
    expect(queue.uploads().map((u) => u.file.name)).toEqual(['b.pdf']);
    queue.clear();
    expect(queue.uploads()).toEqual([]);
  });

  it('stops a file whose success came without what the server saved, to be sent again', () => {
    queue.add(RECORD, [file('a.pdf')]);
    posts()[0]!.flush(null);

    expect(queue.uploads()[0]).toMatchObject({ state: 'stopped', problem: { title: 'The server didn’t say what it saved.' } });
  });

  it('clears only the files a list names', () => {
    queue.add(RECORD, [file('a.svg'), file('b.svg')]);
    const [a] = queue.uploads();

    queue.clear([a!.id]);

    expect(queue.uploads().map((u) => u.file.name)).toEqual(['b.svg']);
  });

  it('stops every file and empties the list at sign-out', () => {
    queue.add(RECORD, [file('a.pdf'), file('b.pdf'), file('c.pdf')]);
    const sent = posts();

    user.set(null);
    TestBed.tick();

    expect(sent.every((request) => request.cancelled)).toBe(true);
    expect(queue.uploads()).toEqual([]);
  });

  it('asks before VITALS is left while files are on their way, and ignores a file dropped where nothing takes files', () => {
    const leave = () => {
      const event = new Event('beforeunload', { cancelable: true });
      window.dispatchEvent(event);
      return event.defaultPrevented;
    };
    expect(leave()).toBe(false);

    queue.add(RECORD, [file('a.pdf')]);
    expect(leave()).toBe(true);
    posts()[0]!.flush(attachment('a.pdf'));
    expect(leave()).toBe(false);

    const drop = new Event('drop', { cancelable: true });
    Object.defineProperty(drop, 'dataTransfer', { value: { types: ['Files'] } });
    window.dispatchEvent(drop);
    expect(drop.defaultPrevented).toBe(true);
  });
});
```

In `client/src/app/records/record-page.spec.ts`, replace:

```ts
    const page = await open();
    expect(words(page.querySelector('#sec-panel-knowledge'))).toBe(
      '09 Common problems and solutions Add knowledge entry No problems recorded yet. When someone fixes something on Harbor HR, choose “Add knowledge entry” and write down the symptoms, the cause and the fix.',
    );

```

with:

```ts
    const page = await open();
    expect(words(page.querySelector('#sec-panel-knowledge'))).toBe(
      '10 Common problems and solutions Add knowledge entry No problems recorded yet. When someone fixes something on Harbor HR, choose “Add knowledge entry” and write down the symptoms, the cause and the fix.',
    );

```

In `client/src/app/records/record-page.spec.ts`, replace:

```ts
    const page = await openServer();

    expect([...page.querySelectorAll('.rsec__title')].map((h) => h.textContent?.trim())).toEqual(['Overview', 'Database server', 'Environments', 'Databases', 'Support contacts', 'Links', 'Common problems and solutions']);
    expect([...page.querySelectorAll('.rsec__no')].map((n) => n.textContent)).toEqual(['01', '02', '03', '04', '05', '06', '07']);
    expect(words(page.querySelector('#sec-panel-databases .rsec__end'))).toBe('1 database · required by 1 system Add database');
    expect(words(page.querySelector('.dbs > li'))).toBe('DB Payroll database HarborPayroll MSSQLSERVER Data owner: Priya Raman Pay runs for Harbor HR. Required by A Harbor HR INT Payroll export feed · Harbor HR');
```

with:

```ts
    const page = await openServer();

    expect([...page.querySelectorAll('.rsec__title')].map((h) => h.textContent?.trim())).toEqual(['Overview', 'Database server', 'Environments', 'Databases', 'Support contacts', 'Links', 'Attachments', 'Common problems and solutions']);
    expect([...page.querySelectorAll('.rsec__no')].map((n) => n.textContent)).toEqual(['01', '02', '03', '04', '05', '06', '07', '08']);
    expect(words(page.querySelector('#sec-panel-databases .rsec__end'))).toBe('1 database · required by 1 system Add database');
    expect(words(page.querySelector('.dbs > li'))).toBe('DB Payroll database HarborPayroll MSSQLSERVER Data owner: Priya Raman Pay runs for Harbor HR. Required by A Harbor HR INT Payroll export feed · Harbor HR');
```

In `client/src/app/records/testing.ts`, replace:

```ts
import { RecordNames } from '../shared/record-names.service';
import { TemplatesService } from '../shared/templates.service';
import { RecordPage } from './record-page';

```

with:

```ts
import { RecordNames } from '../shared/record-names.service';
import { TemplatesService } from '../shared/templates.service';
import { UploadLimitsService } from './attachments/uploads';
import { RecordPage } from './record-page';

```

In `client/src/app/records/testing.ts`, replace:

```ts
];

/** Whether the fake lookups report a failed read, and what "Try again" on the page calls (tests reset both). */
export const lookupsFailed = signal(false);
export const reloadLookups = vi.fn();

/** What the record page needs in a test: HTTP to answer, the two routes, a fixed today and fixed lookups and templates. */
```

with:

```ts
];

/** The API's default upload limits (Storage options). */
export const UPLOAD_LIMITS = {
  maxBytes: 25 * 1024 * 1024,
  maxSizeText: '25 MB',
  extensions: ['png', 'jpg', 'jpeg', 'gif', 'webp', 'pdf', 'docx', 'xlsx', 'pptx', 'txt', 'csv', 'vsdx', 'zip'],
};

/** Whether the fake lookups report a failed read, and what "Try again" on the page calls (tests reset both). */
export const lookupsFailed = signal(false);
export const reloadLookups = vi.fn();

/** The upload limits, as if `GET attachments/limits` had answered. */
export const FIXED_UPLOAD_LIMITS = { provide: UploadLimitsService, useValue: { value: () => UPLOAD_LIMITS, ensure: () => undefined } };

/** What the record page needs in a test: HTTP to answer, the two routes, a fixed today and fixed lookups and templates. */
```

In `client/src/app/records/testing.ts`, replace:

```ts
  { provide: TemplatesService, useValue: { find: (id: string) => ({ 't-interface': { name: 'Interface', description: 'A feed or file transfer between two systems.' } })[id] } },
  { provide: RecordNames, useValue: { find: vi.fn() } },
];
```

with:

```ts
  { provide: TemplatesService, useValue: { find: (id: string) => ({ 't-interface': { name: 'Interface', description: 'A feed or file transfer between two systems.' } })[id] } },
  { provide: RecordNames, useValue: { find: vi.fn() } },
  FIXED_UPLOAD_LIMITS,
];
```

- [ ] **Step 2: Run them to see them fail**

```bash
(cd client && NO_COLOR=1 npx ng test --watch=false --include src/app/records/attachments/attachments-panel.spec.ts --include src/app/records/attachments/files.spec.ts --include src/app/records/attachments/uploads.spec.ts --include src/app/records/record-page.spec.ts 2>&1 | grep -m1 -E "^✘ \[ERROR\]|^ +Tests ")
```

Expected:

```text
✘ [ERROR] Could not resolve "./attachments-panel"
```

`records/attachments/` doesn't exist yet.

- [ ] **Step 3: Implement**

In `client/src/app/fields/types/attachment.ts`, replace:

```ts
  template: `
    @if (context) {
      <div class="files">
        @for (file of files(); track file.id) {
          @if (file.attachment; as attachment) {
```

with:

```ts
  template: `
    @if (context) {
      <div class="att-field">
        @for (file of files(); track file.id) {
          @if (file.attachment; as attachment) {
```

Create `client/src/app/records/attachments/attachments-panel.ts`:

```ts
import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, computed, inject, input, output, signal, viewChild } from '@angular/core';
import { apiBase, type Attachment, type RecordResponse } from '../../api/types';
import { fileSize } from '../../fields/types/attachment';
import { formatShortDay } from '../../shared/dates';
import { Icon } from '../../shared/icon';
import { type FileUse, INLINE, extensionOf, fileUses, kindName, plateCode } from './files';
import { Intake } from './intake';
import { type Upload, UploadLimitsService, UploadQueue } from './uploads';

/** A file as the panel shows it. */
export interface ShownFile {
  readonly attachment: Attachment;
  readonly url: string;
  readonly code: string;
  readonly kind: string;
  readonly size: string;
  readonly added: string;
  readonly uses: readonly FileUse[];
}

/**
 * A record's Attachments panel (spec 2 section 3, "2c"; the approved sample uploads.html): a drop bay with "Add files"
 * (Editors, on an active record), the files on their way in, then the record's images shown as they are and its other
 * files to download, each saying where the record uses it. Deleting asks first, and a file still in use says where
 * instead.
 */
@Component({
  selector: 'app-attachments-panel',
  imports: [Icon, Intake],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="att">
      @if (canEdit()) {
        <div class="bay" [class.is-over]="over() > 0" (dragenter)="dragOver($event)" (dragover)="dragOver($event)" (dragleave)="dragLeave($event)" (drop)="drop($event)">
          <span class="bay__slot" aria-hidden="true"><app-icon name="upload" /></span>
          <span class="bay__txt">
            <strong>{{ over() > 0 ? 'Release to attach ' + (over() === 1 ? '1 file' : over() + ' files') + ' to ' + record().name : 'Drop files here to attach them' }}</strong>
            <span>Images (PNG, JPEG, GIF, WebP) show on this page; other files are downloads.@if (limit(); as limit) { Up to {{ limit }} each.}</span>
          </span>
          <span class="bay__act">
            <button class="btn btn--sm" type="button" (click)="picker.click()"><app-icon name="plus" size="xs" />Add files</button>
          </span>
          <input #picker type="file" multiple hidden tabindex="-1" aria-hidden="true" (change)="picked($event)" />
        </div>
      }
      @if (mine().length > 0) {
        <app-intake [uploads]="mine()" [heading]="'Adding files to ' + record().name" />
      }
      @if (images().length > 0) {
        <div class="att__k"><span class="label">Images</span><span class="help">Shown here as they are</span></div>
        <div class="gallery">
          @for (file of images(); track file.attachment.id; let first = $first) {
            <figure class="figure" [class.figure--wide]="first" [class.is-new]="fresh().has(file.attachment.id)" [id]="'file-' + file.attachment.id">
              <img [src]="file.url" alt="" loading="lazy" />
              <figcaption>
                <span class="ftype ftype--img ftype--sm" aria-hidden="true">{{ file.code }}</span>
                <span class="mono">{{ file.attachment.fileName }}</span>
                <span>{{ file.kind }} · {{ file.size }}</span>
                @for (use of file.uses; track use.fieldKey) {
                  <span class="uses"><app-icon name="link" size="xs" />Used in {{ use.label }}</span>
                }
                <span class="figure__end">
                  <a [href]="file.url" target="_blank" rel="noopener noreferrer">Open full size<span class="sr-only"> {{ file.attachment.fileName }} (opens in a new tab)</span></a>
                  @if (canEdit()) {
                    <button class="btn btn--sm btn--icon btn--quiet" type="button" [attr.aria-label]="'Delete ' + file.attachment.fileName" (click)="remove.emit(file)"><app-icon name="trash" /></button>
                  }
                </span>
              </figcaption>
            </figure>
          }
        </div>
      }
      @if (others().length > 0) {
        <div class="att__k"><span class="label">Files</span><span class="help">Download to open</span></div>
        <ul class="files" aria-label="Files">
          @for (file of others(); track file.attachment.id) {
            <li [class.is-new]="fresh().has(file.attachment.id)" [id]="'file-' + file.attachment.id">
              <span class="ftype" aria-hidden="true">{{ file.code }}</span>
              <span>
                <span class="file__name">{{ file.attachment.fileName }}</span>
                <span class="file__meta">
                  <span>{{ file.kind }} · {{ file.size }}</span>
                  <span>{{ file.added }}</span>
                  @for (use of file.uses; track use.fieldKey) {
                    <span class="uses"><app-icon name="link" size="xs" />Used in {{ use.label }}</span>
                  }
                </span>
              </span>
              <span class="file__act">
                <a class="btn btn--sm" [href]="file.url" download><app-icon name="download" size="xs" />Download<span class="sr-only"> {{ file.attachment.fileName }}</span></a>
                @if (canEdit()) {
                  <button class="btn btn--sm btn--icon btn--quiet" type="button" [attr.aria-label]="'Delete ' + file.attachment.fileName" (click)="remove.emit(file)"><app-icon name="trash" /></button>
                }
              </span>
            </li>
          }
        </ul>
      }
      @if (!canEdit() && images().length === 0 && others().length === 0) {
        <p class="muted">No files attached.</p>
      }
    </div>
  `,
})
export class AttachmentsPanel {
  private readonly queue = inject(UploadQueue);
  private readonly limits = inject(UploadLimitsService);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly input = viewChild<ElementRef<HTMLInputElement>>('picker');

  readonly record = input.required<RecordResponse>();
  readonly attachments = input.required<readonly Attachment[]>();

  /** Editors on an active record can add and delete files. */
  readonly canEdit = input(false);

  /** A file was added: the page reads the record's files again. */
  readonly added = output<Attachment>();

  /** "Delete" was pressed on a file: the page asks first. */
  readonly remove = output<ShownFile>();

  /** Files just added, shown with the sample's flash. */
  protected readonly fresh = signal<ReadonlySet<string>>(new Set());

  /** How many files are being dragged over the bay. */
  protected readonly over = signal(0);

  /** The size limit, said once it is known. */
  protected readonly limit = computed(() => this.limits.value()?.maxSizeText ?? null);

  /** This record's uploads that the panel itself started (an attachment field shows its own). */
  protected readonly mine = computed(() => this.queue.uploads().filter((u) => u.recordId === this.record().id && u.target === null));

  private readonly shown = computed<ShownFile[]>(() => {
    const uses = fileUses(this.record());
    return this.attachments().map((attachment) => ({
      attachment,
      url: `${apiBase}/attachments/${attachment.id}`,
      code: plateCode(attachment.fileName),
      kind: kindName(attachment.fileName),
      size: fileSize(attachment.sizeBytes),
      added: `Added ${formatShortDay(attachment.uploadedAt.slice(0, 10))} by ${attachment.uploadedBy}`,
      uses: uses.get(attachment.id.toLowerCase()) ?? [],
    }));
  });

  protected readonly images = computed(() => this.shown().filter((f) => f.attachment.inline && INLINE.has(extensionOf(f.attachment.fileName))));
  protected readonly others = computed(() => this.shown().filter((f) => !this.images().includes(f)));

  constructor() {
    this.limits.ensure();
    const stop = this.queue.onAdded((upload: Upload) => {
      if (upload.recordId === this.record().id && upload.attachment) {
        this.fresh.update((ids) => new Set([...ids, upload.attachment!.id]));
        this.added.emit(upload.attachment);
        // Once every file is in, the list has done its job.
        if (this.mine().every((u) => u.state === 'done')) {
          this.queue.clear(this.mine().map((u) => u.id));
        }
      }
    });
    inject(DestroyRef).onDestroy(stop);
  }

  protected picked(event: Event): void {
    const input = event.target as HTMLInputElement;
    if (input.files && input.files.length > 0) {
      this.queue.add(this.record().id, input.files);
    }

    input.value = '';
  }

  protected dragOver(event: DragEvent): void {
    if (event.dataTransfer?.types.includes('Files')) {
      event.preventDefault();
      event.dataTransfer.dropEffect = 'copy';
      this.over.set(event.dataTransfer.items.length || 1);
    }
  }

  protected dragLeave(event: DragEvent): void {
    if (!this.host.nativeElement.querySelector('.bay')?.contains(event.relatedTarget as Node | null)) {
      this.over.set(0);
    }
  }

  protected drop(event: DragEvent): void {
    event.preventDefault();
    this.over.set(0);
    const files = event.dataTransfer?.files;
    if (files && files.length > 0) {
      this.queue.add(this.record().id, files);
    }
  }

  /** Opens the file chooser (the page's "Add files"). */
  choose(): void {
    this.input()?.nativeElement.click();
  }
}
```

Create `client/src/app/records/attachments/attachments.service.ts`:

```ts
import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { apiBase } from '../../api/types';

/** A record's files. Uploads go through UploadQueue, which shows their progress. */
@Injectable({ providedIn: 'root' })
export class AttachmentsService {
  private readonly http = inject(HttpClient);

  /** DELETE attachments/{id}: refused while the record uses the file, or is archived. */
  delete(id: string): Promise<void> {
    return firstValueFrom(this.http.delete<void>(`${apiBase}/attachments/${encodeURIComponent(id)}`));
  }
}
```

Create `client/src/app/records/attachments/delete-file-dialog.ts`:

```ts
import { ChangeDetectionStrategy, Component, ElementRef, computed, inject, input, output, signal, viewChild } from '@angular/core';
import { RouterLink } from '@angular/router';
import type { Attachment, RecordResponse } from '../../api/types';
import { Icon } from '../../shared/icon';
import { actionFailure, conflictOf, isNotFound } from '../../shared/problems';
import { AttachmentsService } from './attachments.service';
import type { ShownFile } from './attachments-panel';

/**
 * Deleting a file (the approved sample uploads.html): "Delete this file?" when nothing on the record uses it, with
 * Cancel focused; otherwise "This file is in use", saying where, with a way to the edit page to take it out first (the
 * API refuses to delete a file the record still uses).
 */
@Component({
  selector: 'app-delete-file-dialog',
  imports: [Icon, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  styles: `:host { display: contents; }`,
  template: `
    <dialog class="modal modal--sm" #dialog aria-labelledby="del-title" aria-describedby="del-lede" (close)="closed()">
      <form (submit)="remove($event)">
        <div class="modal__head">
          <h2 id="del-title">{{ inUse() ? 'This file is in use' : 'Delete this file?' }}</h2>
          <button class="btn btn--sm btn--icon btn--quiet" type="button" aria-label="Close" (click)="close()"><app-icon name="x" /></button>
        </div>
        @if (file(); as f) {
          <div class="modal__body">
            <ul class="files">
              <li>
                <span class="ftype" [class.ftype--img]="f.attachment.inline" aria-hidden="true">{{ f.code }}</span>
                <span>
                  <span class="file__name">{{ f.attachment.fileName }}</span>
                  <span class="file__meta"><span>{{ f.kind }} · {{ f.size }}</span><span>{{ f.added }}</span></span>
                </span>
              </li>
            </ul>
            @if (problem(); as problem) {
              <p class="dlg-err" role="alert"><app-icon name="alert" /><span>{{ problem }}</span></p>
            }
            @if (inUse()) {
              <p class="modal__lede" id="del-lede">{{ record().name }} still uses {{ f.attachment.fileName }}, so it can’t be deleted. Take it out of {{ usedIn() }}, save the record, then delete the file.</p>
              <ul class="plist" aria-label="Where it is used">
                @for (use of f.uses; track use.fieldKey) {
                  <li>
                    <a [routerLink]="editLink()" (click)="close()"><span class="chgpath">{{ use.section }}</span>{{ ' ' }}{{ use.label }}</a>
                    <span class="msg">{{ use.how === 'image' ? 'Image in the text' : 'A file in the field' }}</span>
                  </li>
                }
              </ul>
            } @else {
              <p class="modal__lede" id="del-lede">Nothing on {{ record().name }} uses it. Deleting it removes it for everyone, and it can’t be brought back.</p>
            }
          </div>
        }
        <div class="modal__foot">
          <button class="btn" type="button" #cancel (click)="close()">{{ inUse() ? 'Close' : 'Cancel' }}</button>
          @if (inUse()) {
            <a class="btn btn--primary" [routerLink]="editLink()" (click)="close()"><app-icon name="edit" /><span>Edit {{ file()!.uses.length === 1 ? file()!.uses[0]!.label : record().name }}</span></a>
          } @else {
            <button class="btn btn--danger" type="submit" [attr.aria-disabled]="saving() || null"><app-icon name="trash" />{{ saving() ? 'Deleting…' : 'Delete file' }}</button>
          }
        </div>
      </form>
    </dialog>
  `,
})
export class DeleteFileDialog {
  private readonly service = inject(AttachmentsService);
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');
  private readonly cancel = viewChild.required<ElementRef<HTMLButtonElement>>('cancel');

  readonly record = input.required<RecordResponse>();

  /** The file was deleted (or someone else deleted it first). */
  readonly deleted = output<Attachment>();

  protected readonly file = signal<ShownFile | null>(null);
  protected readonly saving = signal(false);
  protected readonly problem = signal<string | null>(null);

  protected readonly inUse = computed(() => (this.file()?.uses.length ?? 0) > 0);
  protected readonly usedIn = computed(() => {
    const labels = this.file()?.uses.map((u) => u.label) ?? [];
    return labels.length <= 1 ? (labels[0] ?? '') : `${labels.slice(0, -1).join(', ')} and ${labels.at(-1)}`;
  });

  protected readonly editLink = computed(() => ['/', this.record().kind === 'system' ? 'systems' : 'components', this.record().id, 'edit']);

  open(file: ShownFile): void {
    this.file.set(file);
    this.problem.set(null);
    this.dialog().nativeElement.showModal();
    this.cancel().nativeElement.focus();
  }

  protected close(): void {
    this.dialog().nativeElement.close();
  }

  protected closed(): void {
    this.saving.set(false);
  }

  protected async remove(event: Event): Promise<void> {
    event.preventDefault();
    const file = this.file();
    if (!file || this.inUse() || this.saving()) {
      return;
    }

    this.saving.set(true);
    try {
      await this.service.delete(file.attachment.id);
      this.close();
      this.deleted.emit(file.attachment);
    } catch (error) {
      if (isNotFound(error)) {
        this.close();
        this.deleted.emit(file.attachment);
      } else {
        this.problem.set(conflictOf(error)?.title ?? actionFailure(error, 'delete files'));
      }
    } finally {
      this.saving.set(false);
    }
  }
}
```

Create `client/src/app/records/attachments/files.ts`:

```ts
import { HttpErrorResponse } from '@angular/common/http';
import type { RecordResponse, Schemas } from '../../api/types';
import { fileSize } from '../../fields/types/attachment';
import { asRecord } from '../../fields/values';

export type UploadLimits = Schemas['UploadLimitsResponse'];

/** Types that can run scripts in a browser: never allowed, whatever the settings say (spec 1, 4.5). */
const ACTIVE = new Set(['svg', 'svgz', 'html', 'htm', 'xhtml', 'xht', 'xml', 'js', 'mjs']);

const KINDS: Readonly<Record<string, string>> = {
  png: 'PNG image',
  jpg: 'JPEG image',
  jpeg: 'JPEG image',
  gif: 'GIF image',
  webp: 'WebP image',
  svg: 'SVG image',
  bmp: 'BMP image',
  tif: 'TIFF image',
  tiff: 'TIFF image',
  pdf: 'PDF',
  docx: 'Word document',
  doc: 'Word document',
  xlsx: 'Excel workbook',
  xls: 'Excel workbook',
  pptx: 'PowerPoint deck',
  ppt: 'PowerPoint deck',
  vsdx: 'Visio drawing',
  txt: 'Text file',
  log: 'Log file',
  md: 'Markdown file',
  csv: 'CSV file',
  zip: 'ZIP archive',
  msg: 'Outlook message',
};

/** The images the API serves in place (spec 1, 4.5). */
export const INLINE = new Set(['png', 'jpg', 'jpeg', 'gif', 'webp']);

/** "pdf" for "Payroll calendar.PDF"; '' for a name without one. */
export function extensionOf(fileName: string): string {
  const dot = fileName.lastIndexOf('.');
  return dot > 0 && dot < fileName.length - 1 ? fileName.slice(dot + 1).toLowerCase() : '';
}

/** "Word document", "PNG image"; "LOG file" for a type it doesn't name. */
export function kindName(fileName: string): string {
  const extension = extensionOf(fileName);
  return KINDS[extension] ?? (extension ? `${extension.toUpperCase()} file` : 'File');
}

/** The plate's code for a file: "PDF", "DOCX". */
export function plateCode(fileName: string): string {
  return extensionOf(fileName).toUpperCase().slice(0, 4) || 'FILE';
}

/** Why a file can't be added, in the sample's words: what is wrong, then what to do. */
export interface Refusal {
  readonly title: string;
  readonly fix: string | null;
}

function listed(extensions: readonly string[]): string {
  const upper = extensions.map((e) => e.toUpperCase());
  return upper.length <= 1 ? (upper[0] ?? '') : `${upper.slice(0, -1).join(', ')} and ${upper.at(-1)}`;
}

/**
 * Refuses, before it is sent, a file the API would refuse for its type or size (spec 2 section 9: the browser checks
 * both against `GET attachments/limits`). The API still checks every upload, its content included.
 */
export function checkFile(file: Pick<File, 'name' | 'size'>, limits: UploadLimits): Refusal | null {
  const extension = extensionOf(file.name);
  if (!extension) {
    return { title: 'The file needs an extension.', fix: 'Rename it so its name ends in its type, such as .pdf, then add it again.' };
  }

  if (ACTIVE.has(extension)) {
    return { title: `${extension.toUpperCase()} files aren’t allowed.`, fix: 'They can run scripts in a browser. Save it as PNG or PDF and add that instead.' };
  }

  if (!limits.extensions.includes(extension)) {
    return { title: `.${extension} files aren’t allowed here.`, fix: `VITALS takes ${listed(limits.extensions)}. Ask a VITALS administrator if you need another type.` };
  }

  if (file.size > limits.maxBytes) {
    return { title: `It’s ${fileSize(file.size)}, larger than ${limits.maxSizeText}.`, fix: `Files can be up to ${limits.maxSizeText}. Compress it or split it, then add it again.` };
  }

  return null;
}

/** What went wrong with an upload the API answered: a refusal (it won't take the file) or a stop (try again). */
export function uploadFailure(error: unknown, fileName: string): { readonly refusal: Refusal; readonly stopped: boolean } {
  const status = error instanceof HttpErrorResponse ? error.status : -1;
  const body = error instanceof HttpErrorResponse && error.error && typeof error.error === 'object' ? (error.error as { title?: unknown; errors?: Record<string, readonly string[]> }) : {};
  const message = body.errors?.['file']?.join(' ') ?? (typeof body.title === 'string' ? body.title : null);
  if (status === 0) {
    return { refusal: { title: 'VITALS couldn’t reach the server. The file wasn’t saved.', fix: 'Check your connection, then try again. It starts from the beginning.' }, stopped: true };
  }

  if (status >= 500) {
    return { refusal: { title: `The server had a problem (error ${status}). The file wasn’t saved.`, fix: 'Try again in a moment.' }, stopped: true };
  }

  if (status === 429) {
    return { refusal: { title: 'Too many uploads at once. The file wasn’t saved.', fix: 'Try again in a minute.' }, stopped: true };
  }

  if (status === 408) {
    return { refusal: { title: 'The server stopped waiting for the file. It wasn’t saved.', fix: 'Try again. It starts from the beginning.' }, stopped: true };
  }

  if (status === 401) {
    return { refusal: { title: 'Your session ended. The file wasn’t saved.', fix: 'Sign in again, then add it again.' }, stopped: true };
  }

  if (status === 403) {
    return { refusal: { title: 'Your role can’t add files.', fix: 'Ask a VITALS administrator if you need to.' }, stopped: false };
  }

  const mismatch = message ? /content is not a \.(\w+) file/i.exec(message) : null;
  if (mismatch) {
    const extension = mismatch[1]!.toLowerCase();
    const kind = KINDS[extension]?.replace(/ (image|document|workbook|deck|drawing|file|archive)$/, '') ?? extension.toUpperCase();
    return {
      refusal: {
        title: `Its content isn’t a ${kind}, though its name ends in .${extension}.`,
        fix: `It may be damaged, or another kind of file renamed. Open it to check, save it again as ${kind}, then add it.`,
      },
      stopped: false,
    };
  }

  return { refusal: { title: message ?? `${fileName} wasn’t added (error ${status}).`, fix: null }, stopped: false };
}

const ATTACHMENT_ID = /[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}/gi;

/** Every attachment id a value names: in an attachment field's list, or as `attachment:{id}` in rich text. */
function idsIn(value: unknown, found: Set<string>): void {
  if (typeof value === 'string') {
    for (const id of value.match(ATTACHMENT_ID) ?? []) {
      found.add(id.toLowerCase());
    }
  } else if (Array.isArray(value)) {
    value.forEach((item) => idsIn(item, found));
  } else if (asRecord(value)) {
    Object.values(asRecord(value)!).forEach((item) => idsIn(item, found));
  }
}

/** Where a record uses one of its files: the field, and the section it is in. */
export interface FileUse {
  readonly fieldKey: string;
  readonly label: string;
  readonly section: string;
  /** A rich-text field shows it as an image; an attachment field lists it. */
  readonly how: 'image' | 'file';
}

/**
 * Where the record uses each of its files, by attachment id (lower case): any text in a field that names the file's id,
 * as the API reads it when it refuses to delete a file still in use (AttachmentService.Mentions).
 */
export function fileUses(record: Pick<RecordResponse, 'layout' | 'values'>): Map<string, FileUse[]> {
  const uses = new Map<string, FileUse[]>();
  for (const section of record.layout) {
    for (const field of section.fields) {
      const found = new Set<string>();
      idsIn(record.values[field.key], found);
      for (const id of found) {
        const how = field.type === 'attachment' || asRecord(field.settings)?.['itemType'] === 'attachment' ? 'file' : 'image';
        uses.set(id, [...(uses.get(id) ?? []), { fieldKey: field.key, label: field.label, section: section.title, how }]);
      }
    }
  }

  return uses;
}
```

Create `client/src/app/records/attachments/intake.ts`:

```ts
import { ChangeDetectionStrategy, Component, Injector, afterNextRender, computed, effect, inject, input, signal } from '@angular/core';
import { fileSize } from '../../fields/types/attachment';
import { uniqueId } from '../../fields/values';
import { Icon } from '../../shared/icon';
import { INLINE, extensionOf, kindName, plateCode } from './files';
import { type Upload, type UploadState, UploadQueue } from './uploads';

/** How many ticks the meter has (the reveal countdown's ticks, in the sample). */
export const TICKS = 24;

/**
 * The files on their way in (the approved sample uploads.html: "the intake list"): one row each, with its kind and size,
 * where it is (added, uploading with its meter, waiting, refused or stopped, with why and what to do) and what can be
 * done (Cancel, Try again, take it off the list). A summary counts them, and offers to clear the list once nothing is
 * on its way. A file refused or stopped is said aloud as it happens (an added one is said by the page's message).
 */
@Component({
  selector: 'app-intake',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="intake" [attr.aria-labelledby]="heading() ? id + '-t' : null" [attr.aria-label]="heading() ? null : label()">
      @if (heading(); as heading) {
        <div class="intake__strip">
          <h3 class="intake__title" [id]="id + '-t'">{{ heading }}</h3>
          <span class="intake__sum">
            @for (part of summary(); track part.word; let last = $last) {
              <span><b>{{ part.count }}</b> {{ part.word }}</span>
              @if (!last) {
                <span aria-hidden="true">·</span>
              }
            }
            @if (queue.settled()) {
              <button class="btn btn--sm" type="button" (click)="clear()">Clear list</button>
            }
          </span>
        </div>
      }
      <ol class="ups">
        @for (u of uploads(); track u.id) {
          <li class="up" [class.is-done]="u.state === 'done'" [class.is-bad]="u.state === 'refused'" [class.is-stopped]="u.state === 'stopped'">
            <span class="ftype" [class.ftype--img]="inline(u)" [class.ftype--bad]="u.state === 'refused'" aria-hidden="true">{{ code(u) }}</span>
            <span>
              <span class="up__name">{{ u.file.name }}</span>
              <span class="up__meta"><span>{{ kind(u) }} · {{ size(u.file.size) }}</span></span>
            </span>
            <span class="up__end">
              @switch (u.state) {
                @case ('waiting') {
                  <span class="stag stag--quiet"><span>Waiting</span></span>
                }
                @case ('up') {
                  <span class="stag"><span>Uploading</span></span>
                }
                @case ('done') {
                  <span class="stag stag--go"><span><app-icon name="check" size="xs" />Added</span></span>
                }
                @case ('refused') {
                  <span class="stag stag--outline-crit"><span><app-icon name="alert" size="xs" />Refused</span></span>
                }
                @case ('stopped') {
                  <span class="stag stag--outline-crit"><span><app-icon name="alert" size="xs" />Stopped</span></span>
                }
              }
              @if (u.state === 'up' || u.state === 'waiting') {
                <button class="btn btn--sm btn--quiet" type="button" (click)="queue.cancel(u.id)">Cancel<span class="sr-only"> {{ u.file.name }}</span></button>
              } @else if (u.state === 'stopped') {
                <button class="btn btn--sm" type="button" (click)="queue.retry(u.id)"><app-icon name="retry" size="xs" />Try again<span class="sr-only"> {{ u.file.name }}</span></button>
                <button class="btn btn--sm btn--icon btn--quiet" type="button" [attr.aria-label]="'Remove ' + u.file.name + ' from the list'" (click)="queue.dismiss(u.id)"><app-icon name="x" /></button>
              } @else if (u.state === 'refused') {
                <button class="btn btn--sm btn--icon btn--quiet" type="button" [attr.aria-label]="'Dismiss ' + u.file.name" (click)="queue.dismiss(u.id)"><app-icon name="x" /></button>
              }
            </span>
            @if (u.state === 'up' || u.state === 'waiting' || u.state === 'stopped') {
              <span class="up__bar" role="progressbar" aria-valuemin="0" aria-valuemax="100" [attr.aria-valuenow]="percent(u)" [attr.aria-label]="u.file.name + ' uploaded'">
                <span class="meter" aria-hidden="true">
                  @for (tick of ticks; track $index) {
                    <i [class.on]="$index < lit(u)"></i>
                  }
                </span>
                @if (u.state === 'waiting') {
                  <span class="up__pct up__pct--wait">Starts when one finishes</span>
                } @else {
                  <span class="up__pct">{{ percent(u) }}% · {{ size(u.loaded) }} of {{ size(u.total) }}</span>
                }
              </span>
            }
            @if (u.problem; as problem) {
              <p class="ferror up__why">
                <app-icon name="alert" size="xs" />
                <span>
                  {{ problem.title }}
                  @if (problem.fix) {
                    <span class="ferror__fix">{{ problem.fix }}</span>
                  }
                </span>
              </p>
            }
          </li>
        }
      </ol>
      <p class="sr-only" aria-live="polite">{{ said() }}</p>
    </section>
  `,
})
export class Intake {
  protected readonly queue = inject(UploadQueue);

  readonly uploads = input.required<readonly Upload[]>();

  /** The strip's title ("Adding files to Harbor HR"); none in an attachment field, which names itself. */
  readonly heading = input<string | null>(null);

  /** The list's name when it has no heading ("Uploading into Runbooks"). */
  readonly label = input('Uploading');

  protected readonly id = uniqueId('intake');
  protected readonly ticks = Array.from({ length: TICKS });

  /** What the live region last said: the files just refused or stopped. */
  protected readonly said = signal('');
  private readonly seen = new Map<number, UploadState>();

  constructor() {
    const injector = inject(Injector);
    effect(() => {
      const news: string[] = [];
      for (const u of this.uploads()) {
        if (this.seen.get(u.id) !== u.state) {
          this.seen.set(u.id, u.state);
          if ((u.state === 'refused' || u.state === 'stopped') && u.problem) {
            news.push(`${u.file.name} ${u.state}. ${u.problem.title}`);
          }
        }
      }

      // Said after the region is on the page, so a list that opens with a refusal still says it.
      if (news.length > 0) {
        afterNextRender(() => this.said.set(news.join(' ')), { injector });
      }
    });
  }

  /** Takes this list's finished, refused and stopped files off it. */
  protected clear(): void {
    this.queue.clear(this.uploads().map((u) => u.id));
  }

  protected readonly summary = computed(() => {
    const count = (state: Upload['state']) => this.uploads().filter((u) => u.state === state).length;
    return [
      { count: count('done'), word: 'added' },
      { count: count('up'), word: 'uploading' },
      { count: count('waiting'), word: 'waiting' },
      { count: count('refused'), word: 'refused' },
      { count: count('stopped'), word: 'stopped' },
    ].filter((part) => part.count > 0);
  });

  protected code(u: Upload): string {
    return plateCode(u.file.name);
  }

  protected kind(u: Upload): string {
    return kindName(u.file.name);
  }

  protected inline(u: Upload): boolean {
    return INLINE.has(extensionOf(u.file.name)) && u.state !== 'refused';
  }

  protected size(bytes: number): string {
    return bytes === 0 ? '0 KB' : fileSize(bytes);
  }

  protected percent(u: Upload): number {
    return u.total > 0 ? Math.min(100, Math.round((u.loaded / u.total) * 100)) : 0;
  }

  protected lit(u: Upload): number {
    return Math.round((this.percent(u) / 100) * TICKS);
  }
}
```

Create `client/src/app/records/attachments/uploads.ts`:

```ts
import { DOCUMENT } from '@angular/common';
import { HttpClient, HttpEventType, HttpRequest, httpResource } from '@angular/common/http';
import { DestroyRef, Injectable, computed, effect, inject, signal, untracked } from '@angular/core';
import type { Subscription } from 'rxjs';
import { apiBase, type Attachment } from '../../api/types';
import { AuthService } from '../../auth/auth.service';
import { type Refusal, type UploadLimits, checkFile, uploadFailure } from './files';

/** Spec 2 section 9: two uploads run at a time; the rest wait their turn. */
export const PARALLEL_UPLOADS = 2;

/** A success the API sent without the file it made: nothing to show, so it can be tried again. */
const NO_ANSWER: Refusal = { title: 'The server didn’t say what it saved.', fix: 'Try again. It starts from the beginning.' };

/** Where a file is on its way in. */
export type UploadState = 'waiting' | 'up' | 'done' | 'refused' | 'stopped';

/** One file being added to a record, as the intake list shows it. */
export interface Upload {
  readonly id: number;
  readonly recordId: string;
  readonly file: File;
  readonly state: UploadState;
  /** Bytes sent so far, and of how many. */
  readonly loaded: number;
  readonly total: number;
  readonly problem: Refusal | null;
  /** The attachment the API made of it, once it is in. */
  readonly attachment: Attachment | null;
  /** Who asked for it: an attachment field takes the file once it is in. */
  readonly target: string | null;
}

/**
 * The size limit and the allowed types (`GET attachments/limits`), read once per session when first needed, and read
 * again when the first read failed. Until they arrive, the API's own checks are the only ones.
 */
@Injectable({ providedIn: 'root' })
export class UploadLimitsService {
  private readonly limits = httpResource<UploadLimits>(() => `${apiBase}/attachments/limits`);

  /** The limits, once they have arrived. */
  readonly value = computed(() => (this.limits.hasValue() ? this.limits.value() : null));

  /** Reads the limits again if the last read failed. */
  ensure(): void {
    if (this.limits.status() === 'error') {
      this.limits.reload();
    }
  }
}

/**
 * The files on their way into records: each is checked against the limits, then sent with its progress, two at a time
 * (spec 2 section 9); a refusal says why and what to do, a stop (a network failure, a server error, a busy server) can
 * be tried again from the beginning. One queue for the whole app, so an upload goes on when its page is left and the
 * file still arrives on its record. Leaving VITALS while files are on their way asks first; signing out stops them. A
 * file dropped where nothing takes files is ignored, rather than the browser leaving VITALS to open it.
 */
@Injectable({ providedIn: 'root' })
export class UploadQueue {
  private readonly http = inject(HttpClient);
  private readonly limits = inject(UploadLimitsService);
  private readonly running = new Map<number, Subscription>();
  private next = 1;
  private readonly finished = new Set<(upload: Upload) => void>();

  private readonly list = signal<readonly Upload[]>([]);
  readonly uploads = this.list.asReadonly();

  /** How many are in each state: "1 added · 2 uploading · 1 waiting". */
  readonly counts = computed(() => {
    const count = (state: UploadState) => this.list().filter((u) => u.state === state).length;
    return { done: count('done'), up: count('up'), waiting: count('waiting'), refused: count('refused'), stopped: count('stopped') };
  });

  /** Nothing is on its way: the list can be cleared. */
  readonly settled = computed(() => this.counts().up === 0 && this.counts().waiting === 0);

  /** Files are on their way. */
  readonly busy = computed(() => !this.settled());

  constructor() {
    const auth = inject(AuthService);
    effect(() => {
      if (auth.user() === null) {
        untracked(() => this.stopAll());
      }
    });

    const window = inject(DOCUMENT).defaultView;
    if (window) {
      const leaving = (event: BeforeUnloadEvent) => {
        if (this.busy()) {
          event.preventDefault();
        }
      };
      const stray = (event: DragEvent) => {
        if (!event.defaultPrevented && event.dataTransfer?.types.includes('Files')) {
          event.preventDefault();
          if (event.type === 'dragover') {
            event.dataTransfer.dropEffect = 'none';
          }
        }
      };
      window.addEventListener('beforeunload', leaving);
      window.addEventListener('dragover', stray);
      window.addEventListener('drop', stray);
      inject(DestroyRef).onDestroy(() => {
        window.removeEventListener('beforeunload', leaving);
        window.removeEventListener('dragover', stray);
        window.removeEventListener('drop', stray);
      });
    }

    inject(DestroyRef).onDestroy(() => this.stopAll());
  }

  /** Called with each file the API took. */
  onAdded(listener: (upload: Upload) => void): () => void {
    this.finished.add(listener);
    return () => this.finished.delete(listener);
  }

  /** Adds files to the record: each is checked, then queued. `target` names who asked (an attachment field's key). */
  add(recordId: string, files: Iterable<File>, target: string | null = null): void {
    this.limits.ensure();
    const limits = this.limits.value();
    const added = [...files].map((file): Upload => {
      const refusal = limits ? checkFile(file, limits) : null;
      return { id: this.next++, recordId, file, state: refusal ? 'refused' : 'waiting', loaded: 0, total: file.size, problem: refusal, attachment: null, target };
    });
    this.list.update((list) => [...list, ...added]);
    this.pump();
  }

  /** Stops a file that is waiting or on its way, and takes it off the list. */
  cancel(id: number): void {
    this.running.get(id)?.unsubscribe();
    this.running.delete(id);
    this.list.update((list) => list.filter((u) => u.id !== id));
    this.pump();
  }

  /** Sends a stopped file again, from the beginning. */
  retry(id: number): void {
    this.change(id, { state: 'waiting', loaded: 0, problem: null });
    this.pump();
  }

  /** Takes a finished, refused or stopped file off the list. */
  dismiss(id: number): void {
    this.list.update((list) => list.filter((u) => u.id !== id || u.state === 'up' || u.state === 'waiting'));
  }

  /** Clears the list (or the files named) of everything that isn't on its way. */
  clear(ids?: Iterable<number>): void {
    const only = ids ? new Set(ids) : null;
    this.list.update((list) => list.filter((u) => u.state === 'up' || u.state === 'waiting' || (only !== null && !only.has(u.id))));
  }

  /** Stops every file and empties the list (signing out). */
  private stopAll(): void {
    this.running.forEach((subscription) => subscription.unsubscribe());
    this.running.clear();
    if (this.list().length > 0) {
      this.list.set([]);
    }
  }

  private pump(): void {
    const waiting = this.list().filter((u) => u.state === 'waiting');
    const free = PARALLEL_UPLOADS - this.list().filter((u) => u.state === 'up').length;
    for (const upload of waiting.slice(0, Math.max(0, free))) {
      this.send(upload);
    }
  }

  private send(upload: Upload): void {
    this.change(upload.id, { state: 'up', loaded: 0 });
    const form = new FormData();
    form.append('file', upload.file, upload.file.name);
    const request = new HttpRequest('POST', `${apiBase}/records/${encodeURIComponent(upload.recordId)}/attachments`, form, { reportProgress: true });
    const subscription = this.http.request<Attachment>(request).subscribe({
      next: (event) => {
        if (event.type === HttpEventType.UploadProgress) {
          this.change(upload.id, { loaded: event.loaded, total: event.total ?? upload.total });
        } else if (event.type === HttpEventType.Response && event.body) {
          this.change(upload.id, { state: 'done', loaded: upload.total, attachment: event.body });
          const done = this.list().find((u) => u.id === upload.id);
          if (done) {
            this.finished.forEach((listener) => listener(done));
          }
        } else if (event.type === HttpEventType.Response) {
          this.change(upload.id, { state: 'stopped', problem: NO_ANSWER });
        }
      },
      error: (error: unknown) => {
        const failure = uploadFailure(error, upload.file.name);
        this.change(upload.id, { state: failure.stopped ? 'stopped' : 'refused', problem: failure.refusal });
        this.running.delete(upload.id);
        this.pump();
      },
      complete: () => {
        this.running.delete(upload.id);
        this.pump();
      },
    });
    this.running.set(upload.id, subscription);
  }

  private change(id: number, changes: Partial<Upload>): void {
    this.list.update((list) => list.map((u) => (u.id === id ? { ...u, ...changes } : u)));
  }
}
```

In `client/src/app/records/record-page.html`, replace:

```html
    <app-add-link-dialog #addLinkDialog [record]="r" [system]="parentSystem()" [links]="linkList()" (added)="linkAdded($event)" />
    <app-remove-link-dialog #removeLinkDialog [record]="r" [system]="parentSystem()" (removed)="linkRemoved($event)" />
    <app-knowledge-dialog #knowledgeDialog [record]="r" (saved)="entrySaved($event, !knowledgeDialog.wasEditing)" />
    <app-create-dialog #createDialog kind="component" [system]="r.kind === 'system' ? r : (parentSystem() ?? null)" [parentId]="r.kind === 'component' ? r.id : null" />
```

with:

```html
    <app-add-link-dialog #addLinkDialog [record]="r" [system]="parentSystem()" [links]="linkList()" (added)="linkAdded($event)" />
    <app-remove-link-dialog #removeLinkDialog [record]="r" [system]="parentSystem()" (removed)="linkRemoved($event)" />
    <app-delete-file-dialog #deleteFileDialog [record]="r" (deleted)="fileDeleted($event)" />
    <app-knowledge-dialog #knowledgeDialog [record]="r" (saved)="entrySaved($event, !knowledgeDialog.wasEditing)" />
    <app-create-dialog #createDialog kind="component" [system]="r.kind === 'system' ? r : (parentSystem() ?? null)" [parentId]="r.kind === 'component' ? r.id : null" />
```

In `client/src/app/records/record-page.html`, replace:

```html
        }

        @if (attachments().length > 0) {
          <section class="rsec" id="sec-panel-attachments" aria-labelledby="h-panel-attachments">
            <div class="rsec__head">
              <span class="rsec__no">{{ number(1 + (otherComponents().length > 0 ? 1 : 0) + (hasLinks() ? 1 : 0)) }}</span>
              <h2 class="rsec__title" id="h-panel-attachments" tabindex="-1">Attachments</h2>
            </div>
            <div class="rsec__body">
              <app-attachments-list [attachments]="attachments()" />
            </div>
          </section>
```

with:

```html
        }

        @if (hasFiles()) {
          <section class="rsec" id="sec-panel-attachments" aria-labelledby="h-panel-attachments">
            <div class="rsec__head">
              <span class="rsec__no">{{ number(1 + (otherComponents().length > 0 ? 1 : 0) + (hasLinks() ? 1 : 0)) }}</span>
              <h2 class="rsec__title" id="h-panel-attachments" tabindex="-1">Attachments</h2>
              @if (attachments().length > 0) {
                <span class="rsec__end">{{ attachments().length === 1 ? '1 file' : attachments().length + ' files' }}</span>
              }
            </div>
            <div class="rsec__body">
              <app-attachments-panel [record]="r" [attachments]="attachments()" [canEdit]="canEdit() && !r.isArchived" (added)="fileAdded($event)" (remove)="deleteFileDialog.open($event)" />
            </div>
          </section>
```

In `client/src/app/records/record-page.html`, replace:

```html
          <section class="rsec" id="sec-panel-knowledge" aria-labelledby="h-panel-knowledge">
            <div class="rsec__head">
              <span class="rsec__no">{{ number(1 + (otherComponents().length > 0 ? 1 : 0) + (hasLinks() ? 1 : 0) + (attachments().length > 0 ? 1 : 0)) }}</span>
              <h2 class="rsec__title" id="h-panel-knowledge" tabindex="-1">Common problems and solutions</h2>
              <span class="rsec__end">
```

with:

```html
          <section class="rsec" id="sec-panel-knowledge" aria-labelledby="h-panel-knowledge">
            <div class="rsec__head">
              <span class="rsec__no">{{ number(1 + (otherComponents().length > 0 ? 1 : 0) + (hasLinks() ? 1 : 0) + (hasFiles() ? 1 : 0)) }}</span>
              <h2 class="rsec__title" id="h-panel-knowledge" tabindex="-1">Common problems and solutions</h2>
              <span class="rsec__end">
```

In `client/src/app/records/record-page.ts`, replace:

```ts
import { OnCall } from './on-call';
import { AddLinkDialog } from './add-link-dialog';
import { AttachmentsList, ComponentsTable, LinksList } from './record-panels';
import { type PlateFact, RecordPlate } from './record-plate';
import { readingLayout } from './record-layout';
```

with:

```ts
import { OnCall } from './on-call';
import { AddLinkDialog } from './add-link-dialog';
import { AttachmentsPanel } from './attachments/attachments-panel';
import { DeleteFileDialog } from './attachments/delete-file-dialog';
import { ComponentsTable, LinksList } from './record-panels';
import { type PlateFact, RecordPlate } from './record-plate';
import { readingLayout } from './record-layout';
```

In `client/src/app/records/record-page.ts`, replace:

```ts
@Component({
  selector: 'app-record-page',
  imports: [AddLinkDialog, ArchiveDialog, AttachmentsList, ComponentsTable, CreateDialog, DatabaseRack, Icon, KnowledgeDialog, KnowledgeEntries, LinksList, OnCall, RecordPlate, RecordSection, RemoveLinkDialog, ReviewDialog, RouterLink],
  // The field types (and every display) load with the record screens, not with the sign-in page.
  providers: [provideFieldTypes(), { provide: RecordContext, useExisting: forwardRef(() => RecordPage) }],
```

with:

```ts
@Component({
  selector: 'app-record-page',
  imports: [AddLinkDialog, ArchiveDialog, AttachmentsPanel, ComponentsTable, CreateDialog, DatabaseRack, DeleteFileDialog, Icon, KnowledgeDialog, KnowledgeEntries, LinksList, OnCall, RecordPlate, RecordSection, RemoveLinkDialog, ReviewDialog, RouterLink],
  // The field types (and every display) load with the record screens, not with the sign-in page.
  providers: [provideFieldTypes(), { provide: RecordContext, useExisting: forwardRef(() => RecordPage) }],
```

In `client/src/app/records/record-page.ts`, replace:

```ts
    }

    if (this.attachments().length > 0) {
      items.push({ id: 'sec-panel-attachments', label: 'Attachments', count: this.attachments().length });
    }
```

with:

```ts
    }

    if (this.hasFiles()) {
      items.push({ id: 'sec-panel-attachments', label: 'Attachments', count: this.attachments().length });
    }
```

In `client/src/app/records/record-page.ts`, replace:

```ts
  }

  /** The knowledge section shows when there are entries, and to Editors on an active record, who can add the first. */
  protected readonly hasKnowledge = computed(() => this.entryList().length > 0 || !!this.entries.error() || (this.canEdit() && !this.loaded()?.isArchived));
```

with:

```ts
  }

  /** The Attachments panel shows when there are files, and to Editors on an active record, who can add some. */
  protected readonly hasFiles = computed(() => this.attachments().length > 0 || (this.canEdit() && !this.loaded()?.isArchived));

  /** A file was added: the list is read again. */
  protected fileAdded(attachment: Attachment): void {
    this.files.reload();
    this.toasts.show(`Added ${attachment.fileName} to ${this.loaded()?.name ?? 'the record'}.`);
  }

  /** A file was deleted: it leaves the list at once, and focus goes to the Attachments heading. */
  protected fileDeleted(attachment: Attachment): void {
    this.files.update((files) => files?.filter((f) => f.id !== attachment.id));
    this.toasts.show(`Deleted ${attachment.fileName}.`);
    afterNextRender(() => this.host.nativeElement.querySelector<HTMLElement>('#h-panel-attachments')?.focus(), { injector: this.injector });
  }

  /** The knowledge section shows when there are entries, and to Editors on an active record, who can add the first. */
  protected readonly hasKnowledge = computed(() => this.entryList().length > 0 || !!this.entries.error() || (this.canEdit() && !this.loaded()?.isArchived));
```

In `client/src/app/records/record-panels.ts`, replace:

```ts
import { ChangeDetectionStrategy, Component, computed, inject, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';
import type { Attachment, ComponentNode, KnowledgeEntry, RecordLink, RecordResponse } from '../api/types';
import { AttachmentFile } from '../fields/types/attachment';
import { Icon } from '../shared/icon';
import { LookupsService } from '../shared/lookups.service';
```

with:

```ts
import { ChangeDetectionStrategy, Component, computed, inject, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';
import type { ComponentNode, KnowledgeEntry, RecordLink, RecordResponse } from '../api/types';
import { Icon } from '../shared/icon';
import { LookupsService } from '../shared/lookups.service';
```

In `client/src/app/records/record-panels.ts`, replace:

```ts
  );
}

/** The record's attachments: images in place, other files as download links. */
@Component({
  selector: 'app-attachments-list',
  imports: [AttachmentFile],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="files">
      @for (file of attachments(); track file.id) {
        <app-attachment-file [attachment]="file" />
      }
    </div>
  `,
})
export class AttachmentsList {
  readonly attachments = input.required<readonly Attachment[]>();
}
```

with:

```ts
  );
}
```

In `client/src/styles.css`, replace:

```css
@import './styles/edit.css';
@import './styles/links.css';
@import './styles/databases.css';
@import './styles/knowledge.css';
```

with:

```css
@import './styles/edit.css';
@import './styles/links.css';
@import './styles/files.css';
@import './styles/databases.css';
@import './styles/knowledge.css';
```

In `client/src/styles/components.css`, replace:

```css

/* A dialog's own element takes no place in the screen's column: only an open dialog shows, over the page */
.screen > :is(app-review-dialog, app-archive-dialog, app-create-dialog, app-add-link-dialog, app-remove-link-dialog, app-knowledge-dialog) { display: contents; }
```

with:

```css

/* A dialog's own element takes no place in the screen's column: only an open dialog shows, over the page */
.screen > :is(app-review-dialog, app-archive-dialog, app-create-dialog, app-add-link-dialog, app-remove-link-dialog, app-knowledge-dialog, app-delete-file-dialog) { display: contents; }
```

Create `client/src/styles/files.css`:

```css
/* =====================================================================
   SUB-PROJECT 2c: FILES (docs/design-samples/sub-project-2c/uploads.html, approved 2026-10-06)
   The drop bay, the files on their way in with their meters, the Attachments panel, an attachment
   field's files and Insert image's pictures.
   ===================================================================== */
/* The bay: where files are dropped. Dashed like an empty slot; lit amber while files hover over it. */
.bay {
  display: grid; grid-template-columns: auto minmax(0, 1fr) auto; gap: var(--s-3) var(--s-4); align-items: center;
  padding: var(--s-3) var(--s-4);
  border: var(--line-2) dashed var(--c-steel); border-radius: var(--r-2); background: var(--c-panel);
  transition: background var(--dur) var(--ease), border-color var(--dur) var(--ease), padding var(--dur) var(--ease);
}
.bay__slot {
  display: grid; place-items: center; width: var(--cls-md); height: var(--cls-md);
  border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); background: var(--c-raised); color: var(--c-steel);
}
.bay__txt { display: flex; flex-direction: column; gap: var(--s-0); min-width: 0; }
.bay__txt strong { font-weight: 600; font-size: var(--fs-md); }
.bay__txt span { font-size: var(--fs-sm); color: var(--c-steel); }
.bay__act { display: flex; gap: var(--s-2); flex-wrap: wrap; }
.bay.is-over { border-style: solid; border-color: var(--c-amber-line); background: var(--c-amber-soft); padding-top: var(--s-6); padding-bottom: var(--s-6); }
.bay.is-over .bay__slot { background: var(--c-amber); border-color: var(--c-amber-line); color: var(--c-on-amber); }
.bay.is-over .bay__txt span { color: var(--c-ink); }
.bay--field { padding: var(--s-2) var(--s-3); }
.bay--field .bay__slot { width: var(--cls-sm); height: var(--cls-sm); }

/* ---------------------------------------------------------------------
   INTAKE: the files on their way in, one row each with its own meter
   --------------------------------------------------------------------- */
.intake { border: var(--line-2) solid var(--c-plate-edge); border-radius: var(--r-2); background: var(--c-raised); overflow: hidden; min-width: 0; }
.intake__strip {
  display: flex; align-items: center; justify-content: space-between; gap: var(--s-2) var(--s-4); flex-wrap: wrap;
  padding: var(--s-2) var(--s-4); background: var(--c-panel); border-bottom: var(--line) solid var(--c-hairline);
}
.intake__title { font: 700 var(--fs-md)/1.2 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; }
.intake__sum { display: inline-flex; align-items: center; gap: var(--s-2) var(--s-3); flex-wrap: wrap; font-size: var(--fs-sm); color: var(--c-steel); }
.intake__sum b { color: var(--c-ink); font-weight: 600; }
.ups > li {
  display: grid; grid-template-columns: auto minmax(0, 1fr) auto; gap: var(--s-1) var(--s-3); align-items: center;
  padding: var(--s-3) var(--s-4); border-bottom: var(--line) solid var(--c-hairline);
}
.ups > li:last-child { border-bottom: 0; }
.up__name { font: 500 var(--fs-mono)/1.4 var(--f-mono); overflow-wrap: anywhere; }
.up__meta { display: flex; flex-wrap: wrap; gap: var(--s-1) var(--s-2); font-size: var(--fs-sm); color: var(--c-steel); }
.up__end { display: flex; align-items: center; gap: var(--s-1); flex-wrap: wrap; justify-content: flex-end; }
.up__bar { grid-column: 2 / -1; display: flex; align-items: center; gap: var(--s-3); flex-wrap: wrap; }
.up__pct--wait { font: 400 var(--fs-sm)/1.2 var(--f-body) !important; color: var(--c-steel) !important; }
.up__pct { font: 500 var(--fs-mono-sm)/1 var(--f-mono); font-variant-numeric: tabular-nums; color: var(--c-ink); white-space: nowrap; }
.up__why { grid-column: 2 / -1; }
.up__why .ferror__fix { color: var(--c-steel); }
.up.is-bad { box-shadow: inset var(--line-3) 0 0 var(--c-red); }
.up.is-stopped { box-shadow: inset var(--line-3) 0 0 var(--c-red); }
.up.is-done { box-shadow: inset var(--line-3) 0 0 var(--c-go); }

/* The meter: the reveal countdown's ticks, filling as the file goes up */
.meter { display: flex; gap: var(--line); padding: var(--s-1); flex: 1 1 auto; max-width: var(--meter-w); min-width: 0; border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); background: var(--c-raised); }
.meter i { flex: 1 1 0; min-width: var(--line); height: var(--tick-h); background: var(--c-hairline); border-radius: var(--line); }
.meter i.on { background: var(--c-amber); }
.up.is-stopped .meter i.on { background: var(--c-steel); }
.up.is-done .meter i { background: var(--c-go); }

/* ---------------------------------------------------------------------
   ATTACHMENTS PANEL
   --------------------------------------------------------------------- */
.att { display: flex; flex-direction: column; gap: var(--s-4); }
.att__k { display: flex; align-items: center; gap: var(--s-2); flex-wrap: wrap; }
.gallery { display: grid; grid-template-columns: repeat(auto-fill, minmax(var(--thumb-w), 1fr)); gap: var(--s-4); }
.gallery .figure--wide { grid-column: 1 / -1; }
.files { border: var(--line) solid var(--c-hairline); border-radius: var(--r-1); background: var(--c-raised); }
.files > li {
  display: grid; grid-template-columns: auto minmax(0, 1fr) auto; gap: var(--s-1) var(--s-3); align-items: center;
  padding: var(--s-2) var(--s-3); border-bottom: var(--line) solid var(--c-hairline);
}
.files > li:last-child { border-bottom: 0; }
.file__name { font: 500 var(--fs-mono)/1.4 var(--f-mono); overflow-wrap: anywhere; }
.file__meta { display: flex; flex-wrap: wrap; gap: var(--s-1) var(--s-2); align-items: center; font-size: var(--fs-sm); color: var(--c-steel); }
.file__act { display: flex; align-items: center; gap: var(--s-1); }
.files > li.is-new, .figure.is-new { animation: flash 1.4s var(--ease); }
.uses {
  display: inline-flex; align-items: center; gap: var(--s-1); padding: 0 var(--s-1);
  border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); background: var(--c-panel);
  color: var(--c-ink); font-size: var(--fs-xs); white-space: nowrap;
}
.uses .ico { color: var(--c-steel); }

/* The field that holds files on the edit page */
.attfield { display: flex; flex-direction: column; gap: var(--s-2); }
.attfield .files > li { padding: var(--s-2) var(--s-3); }
.attfield__act { display: flex; flex-wrap: wrap; gap: var(--s-2); }

/* Insert image: pick one of the record's images */
.thumbs { display: grid; grid-template-columns: repeat(auto-fill, minmax(var(--tplcard-min), 1fr)); gap: var(--s-2); border: 0; padding: 0; margin: 0; min-width: 0; }
.thumbs > legend { padding: 0; margin-bottom: var(--s-2); float: left; width: 100%; grid-column: 1 / -1; }
.thumb {
  position: relative; display: flex; flex-direction: column; min-width: 0;
  border: var(--line) solid var(--c-steel); border-radius: var(--r-1); background: var(--c-raised); cursor: pointer; overflow: hidden;
}
.thumb input { position: absolute; opacity: 0; inset: 0; width: 100%; height: 100%; margin: 0; cursor: pointer; }
.thumb svg { display: block; width: 100%; height: auto; background: var(--c-panel); border-bottom: var(--line) solid var(--c-hairline); }
.thumb__cap { display: grid; grid-template-columns: minmax(0, 1fr) auto; gap: var(--s-0) var(--s-2); align-items: center; padding: var(--s-2) var(--s-3); }
.thumb__name { font: 500 var(--fs-mono-sm)/1.4 var(--f-mono); overflow-wrap: anywhere; }
.thumb__meta { grid-column: 1; font-size: var(--fs-xs); color: var(--c-steel); }
.thumb__lamp { grid-column: 2; grid-row: 1 / span 2; width: var(--lamp); height: var(--lamp); border: var(--line) solid var(--c-steel); border-radius: var(--r-1); }
.thumb:hover { border-color: var(--c-ink); }
.thumb:has(input:checked) { border-color: var(--c-link); box-shadow: inset 0 0 0 var(--line) var(--c-link); }
.thumb:has(input:checked) .thumb__cap { background: var(--c-link-soft); }
.thumb:has(input:checked) .thumb__lamp { background: var(--c-amber); border-color: var(--c-amber-line); }
.thumb:has(input:focus-visible) { outline: var(--line-2) solid var(--c-focus); outline-offset: var(--s-0); }
.orline { display: flex; align-items: center; gap: var(--s-3); font: 600 var(--fs-2xs)/1 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; color: var(--c-steel); }
.orline::before, .orline::after { content: ""; flex: 1; border-top: var(--line) solid var(--c-hairline); }
.modal .plist li { grid-template-columns: minmax(0, 1fr) auto; }
.thumb img { display: block; width: 100%; height: auto; max-height: 160px; object-fit: contain; background: var(--c-panel); border-bottom: var(--line) solid var(--c-hairline); }
.rtx__area img { display: block; width: var(--rtx-img-w); max-width: 100%; margin: var(--s-1) 0; border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); }
.rtx__img { width: var(--rtx-img-w); margin: var(--s-1) 0; border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); overflow: hidden; max-width: 100%; }
.rtx__img svg { display: block; width: 100%; height: auto; }
.rtx__img.is-picked { outline: var(--line-2) solid var(--c-link); outline-offset: var(--line); }
.rtx__btn.is-new { box-shadow: inset 0 calc(-1 * var(--line-2)) 0 var(--c-amber); }

@media (max-width: 700px) {
  .bay { grid-template-columns: auto minmax(0, 1fr); }
  .bay__act { grid-column: 1 / -1; }
  .bay__act .btn { flex: 1 1 auto; }
  .ups > li { padding: var(--s-3); grid-template-columns: auto minmax(0, 1fr); }
  .up__end { grid-column: 2; justify-content: flex-start; }
  .up__bar, .up__why { grid-column: 1 / -1; }
  .files > li { grid-template-columns: auto minmax(0, 1fr); }
  .file__act { grid-column: 1 / -1; justify-content: flex-start; flex-wrap: wrap; }
  .figure__end { margin-left: 0; width: 100%; }
}
@media (max-width: 520px) {
  .gallery { grid-template-columns: minmax(0, 1fr); }
  .intake__strip { flex-direction: column; align-items: flex-start; }
}
@media (forced-colors: active) {
  .ftype--img { forced-color-adjust: none; background: CanvasText; color: Canvas; border: var(--line) solid CanvasText; }
  .ftype--bad { border-width: var(--line-2); }
  .meter i { forced-color-adjust: none; background: Canvas; outline: var(--line) solid GrayText; }
  .meter i.on, .up.is-done .meter i { background: CanvasText; outline: 0; }
  .thumb:has(input:checked) { outline: var(--line-3) solid Highlight; outline-offset: calc(-1 * var(--line-3)); }
  .thumb:has(input:checked) .thumb__lamp { forced-color-adjust: none; background: Highlight; border-color: Highlight; }
  .thumb:has(input:focus-visible) { outline: var(--line-2) solid CanvasText; outline-offset: var(--line-2); }
  .bay.is-over { border-color: Highlight; }
  .up.is-bad, .up.is-stopped, .up.is-done { border-left: var(--line-3) solid; }
}
```

In `client/src/styles/record.css`, replace:

```css
   ADDED FOR THE BUILT PAGE (Direction A's attachment figure; rich text and other field values the samples don't show)
   ===================================================================== */
/* Attachments: an image is shown in place with its caption, any other file is a download link */
.figure { margin: 0; border: var(--line) solid var(--c-hairline); border-radius: var(--r-1); background: var(--c-panel); overflow: hidden; }
.figure img { display: block; max-width: 100%; height: auto; margin: 0 auto; }
.figure figcaption { display: flex; flex-wrap: wrap; align-items: center; gap: var(--s-3); padding: var(--s-2) var(--s-3); border-top: var(--line) solid var(--c-hairline); background: var(--c-raised); font-size: var(--fs-sm); color: var(--c-steel); }
.figure figcaption .mono { color: var(--c-ink); }
.files { display: flex; flex-direction: column; gap: var(--s-3); }
.file { display: inline-flex; align-items: center; gap: var(--s-2); font-size: var(--fs-sm); }

```

with:

```css
   ADDED FOR THE BUILT PAGE (Direction A's attachment figure; rich text and other field values the samples don't show)
   ===================================================================== */
/* Attachments: an image is shown in place with its caption (the 2c samples' figure); other files are listed in styles/files.css */
.figure { margin: 0; border: var(--line) solid var(--c-hairline); border-radius: var(--r-1); background: var(--c-panel); overflow: hidden; min-width: 0; display: flex; flex-direction: column; }
.figure img { display: block; max-width: 100%; height: auto; margin: 0 auto; }
.figure figcaption { display: flex; flex-wrap: wrap; align-items: center; gap: var(--s-1) var(--s-3); padding: var(--s-2) var(--s-3); border-top: var(--line) solid var(--c-hairline); background: var(--c-raised); font-size: var(--fs-sm); color: var(--c-steel); margin-top: auto; }
.figure figcaption .mono { color: var(--c-ink); overflow-wrap: anywhere; }
.figure__end { margin-left: auto; display: inline-flex; align-items: center; gap: var(--s-1); }
/* An attachment field's files on the reading page: images in place, other files as download links */
.att-field { display: flex; flex-direction: column; gap: var(--s-3); }
.file { display: inline-flex; align-items: center; gap: var(--s-2); font-size: var(--fs-sm); }

```

- [ ] **Step 4: Run the tests**

```bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error")
(cd client && npm run build 2>&1 | grep -E "index.html|eval|WARNING")
```

Expected:

```text
      Tests  569 passed (569)
All files pass linting.
index.html has no inline scripts or event handlers.
No script uses eval or new Function.
```

- [ ] **Step 5: Commit**

```bash
git add client/src/app/fields/types/attachment.ts \
  client/src/app/records/attachments/attachments-panel.spec.ts \
  client/src/app/records/attachments/attachments-panel.ts \
  client/src/app/records/attachments/attachments.service.ts \
  client/src/app/records/attachments/delete-file-dialog.ts \
  client/src/app/records/attachments/files.spec.ts \
  client/src/app/records/attachments/files.ts \
  client/src/app/records/attachments/intake.ts \
  client/src/app/records/attachments/uploads.spec.ts \
  client/src/app/records/attachments/uploads.ts \
  client/src/app/records/record-page.html \
  client/src/app/records/record-page.spec.ts \
  client/src/app/records/record-page.ts \
  client/src/app/records/record-panels.ts \
  client/src/app/records/testing.ts \
  client/src/styles.css \
  client/src/styles/components.css \
  client/src/styles/files.css \
  client/src/styles/record.css
git commit -m "feat(client): the Attachments panel: drop or add files, two uploads at a time with their meters, refusals said plainly, and deleting a file the record no longer uses

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 3: An attachment field uploads to the record and holds what it uploaded

Decision 31. An attachment field gets its own drop bay and intake list: a file goes to the record at once and joins
the field when it is in. Its other ways stay: a file can be taken out (it stays in the record's attachments) or chosen
from the record's files. `EditContext` gains the record's name, and the edit page reads the record's files again after
each upload and waits for a field's uploads before saving.

**Files:**
- Modify: `client/src/app/fields/edit-context.ts`, `client/src/app/fields/editors/attachment.ts`, `client/src/app/records/edit/edit-page.html`, `client/src/app/records/edit/edit-page.ts`
- Test: `client/src/app/fields/editors/composite-editors.spec.ts`, `client/src/app/fields/editors/testing.ts`, `client/src/app/records/edit/edit-page.spec.ts`, `client/src/app/records/edit/testing.ts`

- [ ] **Step 1: Write the failing tests**

In `client/src/app/fields/editors/composite-editors.spec.ts`, replace:

```ts
import { CLOCK } from '../../shared/dates';
import { LookupsService } from '../../shared/lookups.service';
import { RecordNames } from '../../shared/record-names.service';
import { lookupItem, words } from '../../testing';
```

with:

```ts
import { CLOCK } from '../../shared/dates';
import { LookupsService } from '../../shared/lookups.service';
import { UploadLimitsService } from '../../records/attachments/uploads';
import { RecordNames } from '../../shared/record-names.service';
import { lookupItem, words } from '../../testing';
```

In `client/src/app/fields/editors/composite-editors.spec.ts`, replace:

```ts
        { provide: LookupsService, useValue: { values: (category: string) => values[category] ?? [], label: (_c: string, code: string) => code } },
        { provide: RecordNames, useValue: { find } },
      ],
    });
```

with:

```ts
        { provide: LookupsService, useValue: { values: (category: string) => values[category] ?? [], label: (_c: string, code: string) => code } },
        { provide: RecordNames, useValue: { find } },
        { provide: UploadLimitsService, useValue: { value: () => null, ensure: () => undefined } },
      ],
    });
```

In `client/src/app/fields/editors/composite-editors.spec.ts`, replace:

```ts
  describe('attachments', () => {
    const file = (id: string, fileName: string): Attachment =>
      ({ id, recordId: 'rec-1', fileName, contentType: 'image/png', sizeBytes: 48_000, uploadedAt: '2026-09-01T00:00:00Z', uploadedBy: 'Marcus Lee' }) as Attachment;

    it('chooses among the record’s files, and keeps an id the record has no file for', async () => {
      context.attachments.set([file('a-1', 'harbor-architecture.png'), file('a-2', 'runbook.pdf')]);
      const editor = await renderEditor('attachment', { attachmentIds: ['a-1', 'gone-1'] }, { label: 'Diagrams' });
      const boxes = [...editor.element.querySelectorAll<HTMLInputElement>('input[type=checkbox]')];

      expect(boxes.map((box) => words(box.closest('label')))).toEqual([
        'harbor-architecture.png 47 KB',
        'runbook.pdf 47 KB',
        'A file this record no longer has (gone-1)',
      ]);
      expect(boxes.map((box) => box.checked)).toEqual([true, false, true]);

      boxes[1]!.click();
      boxes[2]!.click();
      expect(editor.value()).toEqual({ attachmentIds: ['a-1', 'a-2'] });
    });
  });
```

with:

```ts
  describe('attachments', () => {
    const file = (id: string, fileName: string): Attachment =>
      ({ id, recordId: 'rec-1', fileName, contentType: 'image/png', sizeBytes: 48_000, inline: fileName.endsWith('.png'), uploadedAt: '2026-09-01T00:00:00Z', uploadedBy: 'Marcus Lee' }) as Attachment;

    it('lists the files the field holds, and keeps an id the record has no file for until it is taken out', async () => {
      context.attachments.set([file('a-1', 'harbor-architecture.png'), file('a-2', 'runbook.pdf')]);
      const editor = await renderEditor('attachment', { attachmentIds: ['a-1', 'gone-1'] }, { label: 'Diagrams' });

      expect([...editor.element.querySelectorAll('.files li')].map((li) => words(li))).toEqual([
        'PNG harbor-architecture.png PNG image · 47 KB Added Sep 1 by Marcus Lee Remove',
        '? A file this record no longer has (gone-1) Remove',
      ]);
      expect(words(editor.element.querySelector('[id$="-keep"]'))).toBe('Removing a file here keeps it in Harbor HR’s attachments.');

      editor.element.querySelector<HTMLButtonElement>('[aria-label="Remove A file this record no longer has (gone-1) from Diagrams"]')!.click();
      expect(editor.value()).toEqual({ attachmentIds: ['a-1'] });
    });

    it('uploads a file to the record at once, and holds it once it is in', async () => {
      const http = TestBed.inject(HttpTestingController);
      const editor = await renderEditor('attachment', { attachmentIds: [] }, { label: 'Runbooks' });
      expect(words(editor.element.querySelector('.bay'))).toBe('Drop files here They upload now; the field keeps them when you save. Add files to Runbooks');
      const input = editor.element.querySelector<HTMLInputElement>('.bay input[type=file]')!;
      Object.defineProperty(input, 'files', { value: [new File(['%PDF-1.7'], 'failover-checklist.pdf')] });
      input.dispatchEvent(new Event('change'));
      await editor.settle();

      expect(words(editor.element.querySelector('.intake'))).toContain('failover-checklist.pdf PDF · 1 KB Uploading');
      http.expectOne({ method: 'POST', url: '/api/v1/records/rec-1/attachments' }).flush(file('f-1', 'failover-checklist.pdf'));
      await editor.settle();

      expect(editor.value()).toEqual({ attachmentIds: ['f-1'] });
      expect(editor.element.querySelector('.intake')).toBeNull();
    });

    it('chooses among the record’s other files', async () => {
      context.attachments.set([file('a-1', 'harbor-architecture.png'), file('a-2', 'runbook.pdf')]);
      const editor = await renderEditor('attachment', { attachmentIds: ['a-1'] }, { label: 'Diagrams' });
      const choose = editor.element.querySelector<HTMLButtonElement>('.attfield__act button')!;
      expect(words(choose)).toBe('Choose from Harbor HR’s attachments');

      choose.click();
      await editor.settle();
      expect([...editor.element.querySelectorAll('.choices label')].map((l) => words(l))).toEqual(['runbook.pdf 47 KB']);
      editor.element.querySelector<HTMLInputElement>('.choices input')!.click();
      await editor.settle();

      expect(editor.value()).toEqual({ attachmentIds: ['a-1', 'a-2'] });
      expect(editor.element.querySelector('.choices')).toBeNull();
    });
  });
```

In `client/src/app/fields/editors/testing.ts`, replace:

```ts
export class TestEditContext extends EditContext {
  readonly recordId: Signal<string> = signal('rec-1');
  readonly attachments: WritableSignal<readonly Attachment[]> = signal([]);
  readonly secrets = new PendingSecrets();
```

with:

```ts
export class TestEditContext extends EditContext {
  readonly recordId: Signal<string> = signal('rec-1');
  readonly recordName: Signal<string> = signal('Harbor HR');
  readonly attachments: WritableSignal<readonly Attachment[]> = signal([]);
  readonly secrets = new PendingSecrets();
```

In `client/src/app/records/edit/edit-page.spec.ts`, replace:

```ts
import { HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Title } from '@angular/platform-browser';
```

with:

```ts
import { HttpTestingController, type TestRequest } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Title } from '@angular/platform-browser';
```

In `client/src/app/records/edit/edit-page.spec.ts`, replace:

```ts
import { supportDialogs, words } from '../../testing';
import { FEED_ID, HARBOR_ID, SFTP_SECRET_ID, feed, harbor } from '../testing';
import { editPageProviders, editUser, openEditPage, shownToasts } from './testing';

/** Harbor HR as the API sends it: its own Operations section is in its layout and its definitions alike. */
```

with:

```ts
import { supportDialogs, words } from '../../testing';
import { FEED_ID, HARBOR_ID, SFTP_SECRET_ID, feed, harbor } from '../testing';
import { UploadQueue } from '../attachments/uploads';
import { editPageProviders, editUser, openEditPage, shownToasts } from './testing';

const attachmentOf = (fileName: string) => ({
  id: '0199b1a0-0000-7000-8000-0000000000f1', recordId: HARBOR_ID, fileName, contentType: 'application/pdf', sizeBytes: 1, sha256: 'x', inline: false, uploadedAt: '2026-10-06T12:00:00Z', uploadedBy: 'Marcus Lee',
});

/** Harbor HR as the API sends it: its own Operations section is in its layout and its definitions alike. */
```

In `client/src/app/records/edit/edit-page.spec.ts`, replace:

```ts

    expect(shownToasts).toHaveBeenCalledWith('There are no changes to save.');
  });

```

with:

```ts

    expect(shownToasts).toHaveBeenCalledWith('There are no changes to save.');
  });

  it('waits for files on their way into an attachment field before saving', async () => {
    const page = await openEditPage(harness, harborHr());
    TestBed.inject(UploadQueue).add(HARBOR_ID, [new File(['x'], 'harbor-dr-runbook.pdf')], 'w-runbooks');
    const upload = http.expectOne({ method: 'POST', url: `/api/v1/records/${HARBOR_ID}/attachments` });
    await harness.fixture.whenStable();
    const waiting = words(page.querySelector('.savebar__status'));
    const disabled = button(page, 'Save changes').getAttribute('aria-disabled');
    button(page, 'Save changes').click();
    await harness.fixture.whenStable();

    // The file arrives, and the page reads the record's files again.
    upload.flush(attachmentOf('harbor-dr-runbook.pdf'));
    const reads: TestRequest[] = [];
    await vi
      .waitFor(() => {
        reads.push(...http.match(`/api/v1/records/${HARBOR_ID}/attachments`));
        expect(reads).toHaveLength(1);
      })
      .catch(() => undefined);
    reads.forEach((read) => read.flush([attachmentOf('harbor-dr-runbook.pdf')]));
    await harness.fixture.whenStable();

    expect(waiting).toBe('No unsaved changes Wait for 1 upload to finish, then save.');
    expect(disabled).toBe('true');
    expect(shownToasts).toHaveBeenCalledWith('Wait for 1 upload to finish, then save.');
    expect(reads).toHaveLength(1);
    expect(words(page.querySelector('.savebar__status'))).not.toContain('Wait for');
  });

```

In `client/src/app/records/edit/testing.ts`, replace:

```ts
import { unsavedChangesGuard } from '../../shared/unsaved-changes';
import { EditPage } from './edit-page';

const lookup = (code: string, label: string, reviewCycleDays: number | null = null): LookupValue => ({ code, label, sortOrder: 10, isActive: true, reviewCycleDays, inverseLabel: null });
```

with:

```ts
import { unsavedChangesGuard } from '../../shared/unsaved-changes';
import { EditPage } from './edit-page';
import { FIXED_UPLOAD_LIMITS } from '../testing';

const lookup = (code: string, label: string, reviewCycleDays: number | null = null): LookupValue => ({ code, label, sortOrder: 10, isActive: true, reviewCycleDays, inverseLabel: null });
```

In `client/src/app/records/edit/testing.ts`, replace:

```ts
    { provide: AuthService, useValue: { user: editUser } },
    { provide: ToastService, useValue: { show: shownToasts } },
  ];
}
```

with:

```ts
    { provide: AuthService, useValue: { user: editUser } },
    { provide: ToastService, useValue: { show: shownToasts } },
    FIXED_UPLOAD_LIMITS,
  ];
}
```

- [ ] **Step 2: Run them to see them fail**

```bash
(cd client && NO_COLOR=1 npx ng test --watch=false --include src/app/fields/editors/composite-editors.spec.ts --include src/app/records/edit/edit-page.spec.ts 2>&1 | grep -m1 -E "^✘ \[ERROR\]|^ +Tests ")
```

Expected:

```text
      Tests  4 failed | 43 passed (47)
```

Four fail: three about the field (the files it holds, its drop bay, its choice among the record's files) and the edit page's wait for uploads.

- [ ] **Step 3: Implement**

In `client/src/app/fields/edit-context.ts`, replace:

```ts

/**
 * What the editors on one edit page share, provided by that page: the record's id and its attachments (an attachment
 * field offers the record's files), the secret values typed so far, and sending the refused ones again.
 */
export abstract class EditContext {
  abstract readonly recordId: Signal<string>;
  abstract readonly attachments: Signal<readonly Attachment[]>;
  abstract readonly secrets: PendingSecrets;
```

with:

```ts

/**
 * What the editors on one edit page share, provided by that page: the record's id and name and its attachments (an
 * attachment field offers the record's files, and uploads new ones to it), the secret values typed so far, and sending
 * the refused ones again.
 */
export abstract class EditContext {
  abstract readonly recordId: Signal<string>;
  abstract readonly recordName: Signal<string>;
  abstract readonly attachments: Signal<readonly Attachment[]>;
  abstract readonly secrets: PendingSecrets;
```

Replace the whole of `client/src/app/fields/editors/attachment.ts` with:

```ts
import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, computed, inject, signal, viewChild } from '@angular/core';
import type { Upload } from '../../records/attachments/uploads';
import { UploadLimitsService, UploadQueue } from '../../records/attachments/uploads';
import { Intake } from '../../records/attachments/intake';
import { kindName, plateCode } from '../../records/attachments/files';
import { formatShortDay } from '../../shared/dates';
import { Icon } from '../../shared/icon';
import { EditContext } from '../edit-context';
import { fileSize } from '../types/attachment';
import { asArray, asRecord } from '../values';
import { FieldEditorBase, FieldErrorsView, FieldMarksView, describedBy, item, messagesOf, part } from './editor-base';

/**
 * The files an attachment field holds (`{ attachmentIds }`; the approved sample uploads.html): each with its kind and
 * size and a way to take it out of the field (it stays in the record's attachments), a drop bay that uploads new files
 * to the record at once and puts them in the field (spec 2 section 9: discarding the edit leaves them in the record's
 * Attachments), and a choice among the files the record already has. An id the record has no file for is kept, and
 * said so, until it is taken out.
 */
@Component({
  selector: 'app-attachment-editor',
  imports: [FieldErrorsView, FieldMarksView, Icon, Intake],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="field" [class.is-local]="marks()?.local" role="group" [attr.aria-labelledby]="id + '-l'" [attr.aria-describedby]="describedBy()">
      <span class="flabel" [id]="id + '-l'">{{ ariaLabel() ?? field().label }}<app-field-marks [marks]="marks()" /></span>
      <div class="attfield">
        @if (mine().length > 0) {
          <app-intake [uploads]="mine()" [label]="'Uploading into ' + field().label" />
        }
        @if (held().length > 0) {
          <ul class="files" [attr.aria-label]="'Files in ' + field().label">
            @for (file of held(); track file.id; let i = $index) {
              <li>
                <span class="ftype" [class.ftype--img]="file.inline" aria-hidden="true">{{ file.code }}</span>
                <span>
                  <span class="file__name">{{ file.name }}</span>
                  <span class="file__meta">
                    @if (file.meta) {
                      <span>{{ file.meta }}</span>
                    }
                    @if (file.added) {
                      <span>{{ file.added }}</span>
                    }
                  </span>
                  <app-field-errors [for]="id + '-' + i + '-err'" [errors]="file.errors" />
                </span>
                <span class="file__act">
                  <button class="btn btn--sm btn--quiet" type="button" [attr.aria-label]="'Remove ' + file.name + ' from ' + field().label" (click)="toggle(file.id, false)"><app-icon name="x" size="xs" />Remove</button>
                </span>
              </li>
            }
          </ul>
        }
        <div class="bay bay--field" [class.is-over]="over()" (dragenter)="dragOver($event)" (dragover)="dragOver($event)" (dragleave)="over.set(false)" (drop)="drop($event)">
          <span class="bay__slot" aria-hidden="true"><app-icon name="upload" size="xs" /></span>
          <span class="bay__txt">
            <strong>Drop files here</strong>
            <span>@if (limit(); as limit) {Up to {{ limit }} each. }They upload now; the field keeps them when you save.</span>
          </span>
          <span class="bay__act">
            <button class="btn btn--sm" type="button" (click)="picker.click()"><app-icon name="plus" size="xs" />Add files<span class="sr-only"> to {{ field().label }}</span></button>
          </span>
          <input #picker type="file" multiple hidden tabindex="-1" aria-hidden="true" (change)="picked($event)" />
        </div>
        @if (others().length > 0) {
          <div class="attfield__act">
            <button class="btn btn--sm" type="button" [attr.aria-expanded]="choosing()" [attr.aria-controls]="id + '-choices'" (click)="choosing.set(!choosing())">
              <app-icon name="file" size="xs" />Choose from {{ context.recordName() }}’s attachments
            </button>
          </div>
          @if (choosing()) {
            <ul class="choices" [id]="id + '-choices'">
              @for (file of others(); track file.id) {
                <li>
                  <label class="check">
                    <input type="checkbox" (change)="toggle(file.id, true)" />
                    <span>{{ file.name }} <small>{{ file.size }}</small></span>
                  </label>
                </li>
              }
            </ul>
          }
        }
      </div>
      @if (field().help && !ariaLabel()) {
        <p class="help" [id]="id + '-help'">{{ field().help }}</p>
      }
      <p class="help" [id]="id + '-keep'">Removing a file here keeps it in {{ context.recordName() || 'the record' }}’s attachments.</p>
      <app-field-errors [for]="id + '-err'" [errors]="errors()" />
    </div>
  `,
})
export class AttachmentEditor extends FieldEditorBase {
  protected readonly context = inject(EditContext);
  protected readonly uploads = inject(UploadQueue);
  private readonly limits = inject(UploadLimitsService);
  private readonly pickerInput = viewChild<ElementRef<HTMLInputElement>>('picker');

  protected readonly over = signal(false);
  protected readonly choosing = signal(false);
  protected readonly limit = computed(() => this.limits.value()?.maxSizeText ?? null);

  private readonly ids = computed(() => asArray(asRecord(this.control()().value())?.['attachmentIds']).filter((id): id is string => typeof id === 'string'));
  protected readonly errors = computed(() => messagesOf(this.control()));
  protected readonly describedBy = computed(() =>
    describedBy(this.field().help && !this.ariaLabel() && `${this.id}-help`, `${this.id}-keep`, this.errors().length > 0 && `${this.id}-err`),
  );

  /** This field's uploads on their way in. */
  protected readonly mine = computed(() => this.uploads.uploads().filter((u) => u.target === this.id && u.state !== 'done'));

  /** The files the field holds, in its order: the record's files, and any id the record has no file for. */
  protected readonly held = computed(() => {
    const list = part(this.control(), 'attachmentIds');
    return this.ids().map((id, index) => {
      const file = this.context.attachments().find((a) => a.id.toLowerCase() === id.toLowerCase());
      return {
        id,
        name: file?.fileName ?? `A file this record no longer has (${id})`,
        code: file ? plateCode(file.fileName) : '?',
        inline: file?.inline ?? false,
        meta: file ? `${kindName(file.fileName)} · ${fileSize(file.sizeBytes)}` : null,
        added: file ? `Added ${formatShortDay(file.uploadedAt.slice(0, 10))} by ${file.uploadedBy}` : null,
        errors: list ? messagesOf(item(list, index)) : [],
      };
    });
  });

  /** The record's files the field doesn't hold yet. */
  protected readonly others = computed(() =>
    this.context
      .attachments()
      .filter((file) => !this.ids().some((id) => id.toLowerCase() === file.id.toLowerCase()))
      .map((file) => ({ id: file.id, name: file.fileName, size: fileSize(file.sizeBytes) })),
  );

  constructor() {
    super();
    // A file this field uploaded joins the field as soon as the record has it.
    const stop = this.uploads.onAdded((upload: Upload) => {
      if (upload.target === this.id && upload.attachment) {
        this.toggle(upload.attachment.id, true);
      }
    });
    inject(DestroyRef).onDestroy(stop);
  }

  protected toggle(id: string, hold: boolean): void {
    const others = this.ids().filter((held) => held.toLowerCase() !== id.toLowerCase());
    this.control()().value.update((value) => ({ ...asRecord(value), attachmentIds: hold ? [...others, id] : others }));
    if (hold) {
      this.choosing.set(false);
    }
  }

  protected picked(event: Event): void {
    const input = event.target as HTMLInputElement;
    if (input.files && input.files.length > 0) {
      this.uploads.add(this.context.recordId(), input.files, this.id);
    }

    input.value = '';
  }

  protected dragOver(event: DragEvent): void {
    if (event.dataTransfer?.types.includes('Files')) {
      event.preventDefault();
      this.over.set(true);
    }
  }

  protected drop(event: DragEvent): void {
    event.preventDefault();
    this.over.set(false);
    const files = event.dataTransfer?.files;
    if (files && files.length > 0) {
      this.uploads.add(this.context.recordId(), files, this.id);
    }
  }

  /** Opens the file chooser (for tests and the page). */
  choose(): void {
    this.pickerInput()?.nativeElement.click();
  }
}
```

In `client/src/app/records/edit/edit-page.html`, replace:

```html
                <a class="errcount" href="#err-summary" (click)="goToSummary($event)"><app-icon name="alert" size="xs" />{{ errors().length === 1 ? '1 error' : errors().length + ' errors' }} to fix</a>
              }
              @if (!saving() && !secretsOnly() && !conflict()) {
                <span class="muted">{{ lastSaved() }}</span>
              }
```

with:

```html
                <a class="errcount" href="#err-summary" (click)="goToSummary($event)"><app-icon name="alert" size="xs" />{{ errors().length === 1 ? '1 error' : errors().length + ' errors' }} to fix</a>
              }
              @if (fieldUploads() > 0 && !saving()) {
                <span class="muted">{{ waitText() }}</span>
              } @else if (!saving() && !secretsOnly() && !conflict()) {
                <span class="muted">{{ lastSaved() }}</span>
              }
```

In `client/src/app/records/edit/edit-page.html`, replace:

```html
                  <button class="btn" type="button" [attr.aria-disabled]="saving()" (click)="saving() || discard()">Discard changes</button>
                }
                <button class="btn btn--primary" type="submit" [attr.aria-disabled]="saving()">{{ conflict() ? 'Review and save' : 'Save changes' }}</button>
              }
            </div>
```

with:

```html
                  <button class="btn" type="button" [attr.aria-disabled]="saving()" (click)="saving() || discard()">Discard changes</button>
                }
                <button class="btn btn--primary" type="submit" [attr.aria-disabled]="saving() || fieldUploads() > 0">{{ conflict() ? 'Review and save' : 'Save changes' }}</button>
              }
            </div>
```

In `client/src/app/records/edit/edit-page.ts`, replace:

```ts
import { type PathName, type PlacedError, type ServerError, describePath, isServerError, placeErrors, standing } from './error-paths';
import { type UpgradeOutcome, countWord } from '../template-update-page';
import { IdentitySection } from './identity-section';
import { LeaveDialog } from './leave-dialog';
```

with:

```ts
import { type PathName, type PlacedError, type ServerError, describePath, isServerError, placeErrors, standing } from './error-paths';
import { type UpgradeOutcome, countWord } from '../template-update-page';
import { UploadQueue } from '../attachments/uploads';
import { IdentitySection } from './identity-section';
import { LeaveDialog } from './leave-dialog';
```

In `client/src/app/records/edit/edit-page.ts`, replace:

```ts
  readonly secrets = new PendingSecrets();
  readonly recordId = computed(() => this.id());
  readonly attachments = computed(() => (this.files.hasValue() ? this.files.value() : []));
  protected readonly identityKey = IDENTITY.key;
```

with:

```ts
  readonly secrets = new PendingSecrets();
  readonly recordId = computed(() => this.id());
  readonly recordName = computed(() => this.baseline()?.name ?? '');
  private readonly uploadQueue = inject(UploadQueue);

  /** How many files are still on their way into this record's attachment fields: saving waits for them. */
  protected readonly fieldUploads = computed(
    () => this.uploadQueue.uploads().filter((u) => u.recordId === this.id() && u.target !== null && (u.state === 'up' || u.state === 'waiting')).length,
  );
  protected readonly waitText = computed(() => `Wait for ${this.fieldUploads() === 1 ? '1 upload' : this.fieldUploads() + ' uploads'} to finish, then save.`);
  readonly attachments = computed(() => (this.files.hasValue() ? this.files.value() : []));
  protected readonly identityKey = IDENTITY.key;
```

In `client/src/app/records/edit/edit-page.ts`, replace:

```ts
  constructor() {
    super();
    inject(DestroyRef).onDestroy(inject(UnsavedChanges).register(this));

```

with:

```ts
  constructor() {
    super();
    // A file an attachment field uploaded joins the record's files at once (the field takes it too).
    const stopListening = this.uploadQueue.onAdded((upload) => {
      if (upload.recordId === this.id()) {
        this.files.reload();
      }
    });
    inject(DestroyRef).onDestroy(stopListening);

    inject(DestroyRef).onDestroy(inject(UnsavedChanges).register(this));

```

In `client/src/app/records/edit/edit-page.ts`, replace:

```ts
  protected async save(event?: Event): Promise<void> {
    event?.preventDefault();
    const record = this.baseline();
    if (!record || this.saving()) {
      return;
    }

    if (this.conflict()) {
```

with:

```ts
  protected async save(event?: Event): Promise<void> {
    event?.preventDefault();
    const record = this.baseline();
    if (!record || this.saving()) {
      return;
    }

    if (this.fieldUploads() > 0) {
      this.toasts.show(this.waitText());
      return;
    }

    if (this.conflict()) {
```

- [ ] **Step 4: Run the tests**

```bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error")
(cd client && npm run build 2>&1 | grep -E "index.html|eval|WARNING")
```

Expected:

```text
      Tests  572 passed (572)
All files pass linting.
index.html has no inline scripts or event handlers.
No script uses eval or new Function.
```

- [ ] **Step 5: Commit**

```bash
git add client/src/app/fields/edit-context.ts \
  client/src/app/fields/editors/attachment.ts \
  client/src/app/fields/editors/composite-editors.spec.ts \
  client/src/app/fields/editors/testing.ts \
  client/src/app/records/edit/edit-page.html \
  client/src/app/records/edit/edit-page.spec.ts \
  client/src/app/records/edit/edit-page.ts \
  client/src/app/records/edit/testing.ts
git commit -m "feat(client): an attachment field uploads files to the record at once and holds them, lists what it holds, and still chooses among the record's files

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 4: Insert image

Decision 32. On the edit page, the rich-text toolbar gets "Insert image" (after a separator, as in the sample). Its
dialog offers the record's images, or one new upload, and requires alt text; the image goes in at the cursor as the
record's own file. The knowledge drawer's rich text has no Insert image: it only appears where an `EditContext` is.

**Files:**
- Create: `client/src/app/fields/editors/insert-image.ts`
- Modify: `client/src/app/fields/editors/rich-text.ts`
- Test: `client/src/app/fields/editors/rich-text.spec.ts`

- [ ] **Step 1: Write the failing tests**

In `client/src/app/fields/editors/rich-text.spec.ts`, replace:

```ts
import { TestBed } from '@angular/core/testing';
import type { Editor } from '@tiptap/core';
import { words } from '../../testing';
import { EditContext } from '../edit-context';
import { provideFieldTypes } from '../field-types';
```

with:

```ts
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import type { Editor } from '@tiptap/core';
import type { Attachment } from '../../api/types';
import { supportDialogs, words } from '../../testing';
import { UploadLimitsService } from '../../records/attachments/uploads';
import { EditContext } from '../edit-context';
import { provideFieldTypes } from '../field-types';
```

In `client/src/app/fields/editors/rich-text.spec.ts`, replace:

```ts
describe('the rich-text editor', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideFieldTypes(), { provide: EditContext, useClass: TestEditContext }] });
  });

```

with:

```ts
describe('the rich-text editor', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideFieldTypes(),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: EditContext, useClass: TestEditContext },
        { provide: UploadLimitsService, useValue: { value: () => null, ensure: () => undefined } },
      ],
    });
  });

```

In `client/src/app/fields/editors/rich-text.spec.ts`, replace:

```ts
    expect(words(editor.element.querySelector(`#${area.getAttribute('aria-describedby')}`))).toBe('What the system does.');
    expect(words(area)).toBe('Northwind hosts the application. Payroll export');
    expect([...editor.element.querySelectorAll('.rtx__btn')].map((b) => b.getAttribute('aria-label'))).toEqual(['Bold', 'Italic', 'Bulleted list', 'Numbered list', 'Add link', 'Code']);
    expect([...editor.element.querySelectorAll('.rtx__btn')].map((b) => b.getAttribute('tabindex'))).toEqual(['0', '-1', '-1', '-1', '-1', '-1']);
    expect(editor.element.ownerDocument.querySelector('style[data-tiptap-style]')).toBeNull();
  });
```

with:

```ts
    expect(words(editor.element.querySelector(`#${area.getAttribute('aria-describedby')}`))).toBe('What the system does.');
    expect(words(area)).toBe('Northwind hosts the application. Payroll export');
    expect([...editor.element.querySelectorAll('.rtx__btn')].map((b) => b.getAttribute('aria-label'))).toEqual(['Bold', 'Italic', 'Bulleted list', 'Numbered list', 'Add link', 'Code', 'Insert image']);
    expect([...editor.element.querySelectorAll('.rtx__btn')].map((b) => b.getAttribute('tabindex'))).toEqual(['0', '-1', '-1', '-1', '-1', '-1', '-1']);
    expect(editor.element.ownerDocument.querySelector('style[data-tiptap-style]')).toBeNull();
  });
```

In `client/src/app/fields/editors/rich-text.spec.ts`, replace:

```ts
    await editor.settle();

    expect(document.activeElement).toBe(buttons[5]);
    expect(buttons[5]!.getAttribute('tabindex')).toBe('0');
    expect(buttons[0]!.getAttribute('tabindex')).toBe('-1');
  });
```

with:

```ts
    await editor.settle();

    expect(document.activeElement).toBe(buttons[6]);
    expect(buttons[6]!.getAttribute('tabindex')).toBe('0');
    expect(buttons[0]!.getAttribute('tabindex')).toBe('-1');
  });
```

In `client/src/app/fields/editors/rich-text.spec.ts`, replace:

```ts
    expect(words(editor.element.querySelector('.ferror'))).toBe('This text is too long.');
  });
});
```

with:

```ts
    expect(words(editor.element.querySelector('.ferror'))).toBe('This text is too long.');
  });

  describe('Insert image', () => {
    const image = (id: string, fileName: string): Attachment =>
      ({ id, recordId: 'rec-1', fileName, contentType: 'image/png', sizeBytes: 98_304, sha256: 'x', inline: true, uploadedAt: '2026-09-30T15:00:00Z', uploadedBy: 'Marcus Lee' }) as Attachment;

    async function openDialog(cursor: number | 'end' = 'end') {
      const context = TestBed.inject(EditContext) as TestEditContext;
      context.attachments.set([image('0199b1a0-0000-7000-8000-00000000d1a6', 'harbor-architecture.png'), { ...image('f-1', 'runbook.pdf'), inline: false }]);
      const editor = await renderEditor('richText', '<p>Rules:</p>', { label: 'Long description' });
      tiptap(editor.element).commands.focus(cursor);
      editor.element.querySelector<HTMLButtonElement>('[aria-label="Insert image"]')!.click();
      await editor.settle();
      return { editor, dialog: editor.element.querySelector<HTMLDialogElement>('app-insert-image dialog')! };
    }

    beforeEach(() => {
      supportDialogs();
      // jsdom draws nothing: ProseMirror asks where the cursor is to scroll to it.
      const empty = () => Object.assign([], { item: () => null }) as unknown as DOMRectList;
      Range.prototype.getClientRects ??= empty;
      Range.prototype.getBoundingClientRect ??= () => new DOMRect();
      Element.prototype.getClientRects ??= empty;
    });

    it('offers the record’s images, with what each is, and asks what the image shows', async () => {
      const { dialog } = await openDialog();

      expect(dialog.hasAttribute('open')).toBe(true);
      expect(words(dialog.querySelector('.modal__lede'))).toBe('Into Long description , where your cursor is. Pick one of Harbor HR’s images, or upload a new one.');
      expect([...dialog.querySelectorAll('.thumb')].map((t) => words(t))).toEqual(['harbor-architecture.png PNG image · 96 KB']);
      expect(dialog.querySelector('.thumb img')?.getAttribute('src')).toBe('/api/v1/attachments/0199b1a0-0000-7000-8000-00000000d1a6');
      expect(words(dialog.querySelector('label.flabel'))).toBe('Alt text * (required)');
    });

    it('needs an image and its alt text before it inserts anything', async () => {
      const { editor, dialog } = await openDialog();

      dialog.querySelector<HTMLButtonElement>('[type="submit"]')!.click();
      await editor.settle();

      expect([...dialog.querySelectorAll('.ferror')].map((p) => words(p))).toEqual(['Choose an image, or upload one.', 'Describe the image for people who can’t see it.']);
      expect(dialog.hasAttribute('open')).toBe(true);
      expect(editor.value()).toBe('<p>Rules:</p>');
    });

    it('puts the chosen image into the text as the record’s own file, with its alt text', async () => {
      const { editor, dialog } = await openDialog();
      dialog.querySelector<HTMLInputElement>('.thumb input')!.click();
      const alt = dialog.querySelector<HTMLInputElement>('input.input')!;
      alt.value = 'How Harbor HR fits together';
      alt.dispatchEvent(new Event('input'));

      dialog.querySelector<HTMLButtonElement>('[type="submit"]')!.click();
      await editor.settle();

      expect(dialog.hasAttribute('open')).toBe(false);
      expect(editor.value()).toBe('<p>Rules:</p><img src="attachment:0199b1a0-0000-7000-8000-00000000d1a6" alt="How Harbor HR fits together">');
    });

    /** Chooses files with the dialog's "Upload image". */
    function upload(dialog: HTMLDialogElement, ...files: File[]): void {
      const input = dialog.querySelector<HTMLInputElement>('input[type="file"]')!;
      Object.defineProperty(input, 'files', { value: files, configurable: true });
      input.dispatchEvent(new Event('change'));
    }

    function writeAlt(dialog: HTMLDialogElement, text: string): void {
      const alt = dialog.querySelector<HTMLInputElement>('input.input')!;
      alt.value = text;
      alt.dispatchEvent(new Event('input'));
    }

    it('puts the image where the cursor is, in the middle of the text too', async () => {
      const { editor, dialog } = await openDialog(4);
      dialog.querySelector<HTMLInputElement>('.thumb input')!.click();
      writeAlt(dialog, 'How Harbor HR fits together');

      dialog.querySelector<HTMLButtonElement>('[type="submit"]')!.click();
      await editor.settle();

      expect(editor.value()).toBe('<p>Rul</p><img src="attachment:0199b1a0-0000-7000-8000-00000000d1a6" alt="How Harbor HR fits together"><p>es:</p>');
    });

    it('uploads a new image to the record and chooses it once it is in', async () => {
      const http = TestBed.inject(HttpTestingController);
      const { editor, dialog } = await openDialog();
      upload(dialog, new File([new Uint8Array(10)], 'fw-edge-02-rule.png'));
      await editor.settle();

      http.expectOne({ method: 'POST', url: '/api/v1/records/rec-1/attachments' }).flush(image('0199b1a0-0000-7000-8000-0000000000e1', 'fw-edge-02-rule.png'));
      writeAlt(dialog, 'Rule RIV-HR-SFTP allows port 22');
      dialog.querySelector<HTMLButtonElement>('[type="submit"]')!.click();
      await editor.settle();

      expect(editor.value()).toBe('<p>Rules:</p><img src="attachment:0199b1a0-0000-7000-8000-0000000000e1" alt="Rule RIV-HR-SFTP allows port 22">');
      http.verify();
    });

    it('refuses, before sending anything, a file the text can’t show and more than one image at a time', async () => {
      const http = TestBed.inject(HttpTestingController);
      const { editor, dialog } = await openDialog();

      upload(dialog, new File(['%PDF'], 'runbook.pdf'));
      await editor.settle();
      expect(words(dialog.querySelector('.ferror'))).toBe('runbook.pdf isn’t an image the text can show. Choose a PNG, JPEG, GIF or WebP image.');

      upload(dialog, new File(['a'], 'a.png'), new File(['b'], 'b.png'));
      await editor.settle();
      expect(words(dialog.querySelector('.ferror'))).toBe('One image at a time. Drop or choose just one.');
      http.verify();
    });
  });
});
```

- [ ] **Step 2: Run them to see them fail**

```bash
(cd client && NO_COLOR=1 npx ng test --watch=false --include src/app/fields/editors/rich-text.spec.ts 2>&1 | grep -m1 -E "^✘ \[ERROR\]|^ +Tests ")
```

Expected:

```text
      Tests  8 failed | 6 passed (14)
```

Eight fail: the six about Insert image, and the two about the toolbar, which has no "Insert image" yet.

- [ ] **Step 3: Implement**

Create `client/src/app/fields/editors/insert-image.ts`:

```ts
import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, Injector, afterNextRender, computed, inject, input, output, signal, viewChild } from '@angular/core';
import { apiBase } from '../../api/types';
import { Intake } from '../../records/attachments/intake';
import { INLINE, extensionOf, kindName } from '../../records/attachments/files';
import { type Upload, UploadLimitsService, UploadQueue } from '../../records/attachments/uploads';
import { Icon } from '../../shared/icon';
import { EditContext } from '../edit-context';
import { fileSize } from '../types/attachment';
import { uniqueId } from '../values';

/** The image to put in the text: one of the record's files, and what it shows. */
export interface ChosenImage {
  readonly id: string;
  readonly alt: string;
}

/** What an image upload may be: the four types the API shows in place. */
const ACCEPT = 'image/png,image/jpeg,image/gif,image/webp';

const IMAGES_ONLY = 'Choose a PNG, JPEG, GIF or WebP image.';

/**
 * "Insert image" (the approved sample uploads.html): one of the record's images, or a new one uploaded to the record
 * (it joins the record's attachments too, and is chosen once it is in), with alt text, which is required (spec 2
 * section 9). It offers only the record's own files (`attachment:{id}`); that an `attachment:` image in pasted text or
 * sent to the API belongs to the record isn't checked yet (carried from the Foundation).
 */
@Component({
  selector: 'app-insert-image',
  imports: [Icon, Intake],
  changeDetection: ChangeDetectionStrategy.OnPush,
  styles: `:host { display: contents; }`,
  template: `
    <dialog class="modal" #dialog [attr.aria-labelledby]="id + '-title'" [attr.aria-describedby]="id + '-lede'">
      <form novalidate (submit)="insert($event)">
        <div class="modal__head">
          <h2 [id]="id + '-title'">Insert image</h2>
          <button class="btn btn--sm btn--icon btn--quiet" type="button" aria-label="Close" (click)="close()"><app-icon name="x" /></button>
        </div>
        <div class="modal__body">
          <p class="modal__lede" [id]="id + '-lede'">Into <strong>{{ field() }}</strong>, where your cursor is. Pick one of {{ owner() }} images, or upload a new one.</p>
          @if (images().length > 0) {
            <fieldset class="thumbs" [attr.aria-describedby]="imageError() ? id + '-pick-err' : null">
              <legend class="flabel">{{ owner() }} images</legend>
              @for (image of images(); track image.id) {
                <label class="thumb">
                  <img [src]="image.url" alt="" loading="lazy" />
                  <input type="radio" [name]="id + '-image'" [value]="image.id" [checked]="chosen() === image.id" [attr.aria-describedby]="id + '-' + image.id + '-m'" (change)="choose(image.id)" />
                  <span class="thumb__cap">
                    <span class="thumb__name">{{ image.name }}</span>
                    <span class="thumb__lamp" aria-hidden="true"></span>
                    <span class="thumb__meta" [id]="id + '-' + image.id + '-m'">{{ image.meta }}</span>
                  </span>
                </label>
              }
            </fieldset>
            <p class="orline" aria-hidden="true">or</p>
          }
          @if (mine().length > 0) {
            <app-intake [uploads]="mine()" label="Uploading the image" />
          }
          <div class="bay bay--field" [class.is-over]="over()" (dragenter)="dragOver($event)" (dragover)="dragOver($event)" (dragleave)="over.set(false)" (drop)="drop($event)">
            <span class="bay__slot" aria-hidden="true"><app-icon name="image" /></span>
            <span class="bay__txt">
              <strong>Drop an image here</strong>
              <span>PNG, JPEG, GIF or WebP@if (limit(); as limit) {, up to {{ limit }}}. It’s added to {{ owner() }} attachments too.</span>
            </span>
            <span class="bay__act"><button class="btn btn--sm" type="button" (click)="picker.click()"><app-icon name="upload" size="xs" />Upload image</button></span>
            <input #picker type="file" [accept]="accept" hidden tabindex="-1" aria-hidden="true" (change)="picked($event)" />
          </div>
          @if (imageError(); as error) {
            <p class="ferror" [id]="id + '-pick-err'"><app-icon name="alert" size="xs" /><span>{{ error }}</span></p>
          }
          <div class="field">
            <label class="flabel" [for]="id + '-alt'">Alt text <span class="req" aria-hidden="true">*</span><span class="sr-only">(required)</span></label>
            <input class="input" #alt [id]="id + '-alt'" autocomplete="off" [attr.aria-invalid]="altError() ? true : null" [attr.aria-describedby]="id + '-alt-help' + (altError() ? ' ' + id + '-alt-err' : '')" (input)="altError.set(null)" />
            <p class="help" [id]="id + '-alt-help'">Read out to people who can’t see the image. Say what it shows, for example “Rule RIV-HR-SFTP allows port 22 to sftp.northwind.example”.</p>
            @if (altError(); as error) {
              <p class="ferror" [id]="id + '-alt-err'"><app-icon name="alert" size="xs" /><span>{{ error }}</span></p>
            }
          </div>
        </div>
        <div class="modal__foot">
          <button class="btn" type="button" (click)="close()">Cancel</button>
          <button class="btn btn--primary" type="submit"><app-icon name="image" />Insert image</button>
        </div>
      </form>
    </dialog>
  `,
})
export class InsertImage {
  private readonly context = inject(EditContext);
  protected readonly uploads = inject(UploadQueue);
  private readonly limits = inject(UploadLimitsService);
  private readonly injector = inject(Injector);
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');
  private readonly altInput = viewChild.required<ElementRef<HTMLInputElement>>('alt');

  /** The rich-text field the image goes into ("Long description"). */
  readonly field = input.required<string>();

  /** The person chose an image and described it. */
  readonly inserted = output<ChosenImage>();

  protected readonly id = uniqueId('img');
  protected readonly accept = ACCEPT;
  protected readonly chosen = signal<string | null>(null);
  protected readonly over = signal(false);
  protected readonly imageError = signal<string | null>(null);
  protected readonly altError = signal<string | null>(null);
  protected readonly limit = computed(() => this.limits.value()?.maxSizeText ?? null);

  /** "Harbor HR’s". */
  protected readonly owner = computed(() => `${this.context.recordName() || 'The record'}’s`);

  /** The record's images, newest first, as the API lists them. */
  protected readonly images = computed(() =>
    this.context
      .attachments()
      .filter((file) => file.inline && INLINE.has(extensionOf(file.fileName)))
      .map((file) => ({ id: file.id, name: file.fileName, url: `${apiBase}/attachments/${file.id}`, meta: `${kindName(file.fileName)} · ${fileSize(file.sizeBytes)}` })),
  );

  /** This dialog's upload on its way in. */
  protected readonly mine = computed(() => this.uploads.uploads().filter((u) => u.target === this.id && u.state !== 'done'));

  constructor() {
    const stop = this.uploads.onAdded((upload: Upload) => {
      if (upload.target === this.id && upload.attachment) {
        if (upload.attachment.inline) {
          this.choose(upload.attachment.id);
        } else {
          this.imageError.set(`${upload.file.name} is in ${this.owner()} attachments, but it can’t be shown in the text. ${IMAGES_ONLY}`);
        }
      }
    });
    inject(DestroyRef).onDestroy(stop);
  }

  open(): void {
    this.chosen.set(null);
    this.imageError.set(null);
    this.altError.set(null);
    this.altInput().nativeElement.value = '';
    this.dialog().nativeElement.showModal();
    afterNextRender(() => this.dialog().nativeElement.querySelector<HTMLElement>('.thumb input, .bay button')?.focus(), { injector: this.injector });
  }

  protected close(): void {
    this.dialog().nativeElement.close();
  }

  protected choose(id: string): void {
    this.chosen.set(id);
    this.imageError.set(null);
  }

  protected picked(event: Event): void {
    const input = event.target as HTMLInputElement;
    if (input.files && input.files.length > 0) {
      this.upload([...input.files]);
    }

    input.value = '';
  }

  protected dragOver(event: DragEvent): void {
    if (event.dataTransfer?.types.includes('Files')) {
      event.preventDefault();
      this.over.set(true);
    }
  }

  protected drop(event: DragEvent): void {
    event.preventDefault();
    this.over.set(false);
    const files = [...(event.dataTransfer?.files ?? [])];
    if (files.length > 0) {
      this.upload(files);
    }
  }

  /** Uploads one image to the record; anything else is refused here, before it is sent. */
  private upload(files: readonly File[]): void {
    const file = files[0]!;
    if (files.length > 1) {
      this.imageError.set('One image at a time. Drop or choose just one.');
    } else if (!INLINE.has(extensionOf(file.name))) {
      this.imageError.set(`${file.name} isn’t an image the text can show. ${IMAGES_ONLY}`);
    } else {
      this.imageError.set(null);
      this.uploads.add(this.context.recordId(), [file], this.id);
    }
  }

  protected insert(event: Event): void {
    event.preventDefault();
    const id = this.chosen();
    const alt = this.altInput().nativeElement.value.trim();
    this.imageError.set(id ? null : 'Choose an image, or upload one.');
    this.altError.set(alt ? null : 'Describe the image for people who can’t see it.');
    if (!id) {
      this.dialog().nativeElement.querySelector<HTMLElement>('.thumb input, .bay button')?.focus();
      return;
    }

    if (!alt) {
      this.altInput().nativeElement.focus();
      return;
    }

    this.close();
    this.inserted.emit({ id, alt });
  }
}
```

In `client/src/app/fields/editors/rich-text.ts`, replace:

```ts
import { apiBase } from '../../api/types';
import { Icon, type IconName } from '../../shared/icon';
import { FieldEditorBase, FieldErrorsView, FieldMarksView, describedBy, messagesOf } from './editor-base';

/** Link addresses the server keeps (spec 1, 11): web, mail and a record's own files. */
```

with:

```ts
import { apiBase } from '../../api/types';
import { Icon, type IconName } from '../../shared/icon';
import { EditContext } from '../edit-context';
import { FieldEditorBase, FieldErrorsView, FieldMarksView, describedBy, messagesOf } from './editor-base';
import { type ChosenImage, InsertImage } from './insert-image';

/** Link addresses the server keeps (spec 1, 11): web, mail and a record's own files. */
```

In `client/src/app/fields/editors/rich-text.ts`, replace:

```ts
}

/** The sample's toolbar: bold and italic, the two lists, then link and code. */
const TOOLBAR: readonly (ToolbarButton | 'sep')[] = [
  { label: 'Bold', icon: 'bold', active: (e) => e.isActive('bold'), run: (e) => e.chain().focus().toggleBold().run() },
```

with:

```ts
}

/** The sample's toolbar: bold and italic, the two lists, then link and code (and, on the edit page, Insert image). */
const TOOLBAR: readonly (ToolbarButton | 'sep')[] = [
  { label: 'Bold', icon: 'bold', active: (e) => e.isActive('bold'), run: (e) => e.chain().focus().toggleBold().run() },
```

In `client/src/app/fields/editors/rich-text.ts`, replace:

```ts
];

/**
 * Rich text in Tiptap (MIT, loaded only with the edit page's rich-text fields), limited to the server's sanitized subset.
```

with:

```ts
];

/** Insert image: on the edit page only, where the record's files are (the approved sample uploads.html). */
const IMAGE: readonly (ToolbarButton | 'sep')[] = ['sep', { label: 'Insert image', icon: 'image', active: () => false, run: () => undefined }];

/**
 * Rich text in Tiptap (MIT, loaded only with the edit page's rich-text fields), limited to the server's sanitized subset.
```

In `client/src/app/fields/editors/rich-text.ts`, replace:

```ts
@Component({
  selector: 'app-rich-text-editor',
  imports: [FieldErrorsView, FieldMarksView, Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
```

with:

```ts
@Component({
  selector: 'app-rich-text-editor',
  imports: [FieldErrorsView, FieldMarksView, Icon, InsertImage],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
```

In `client/src/app/fields/editors/rich-text.ts`, replace:

```ts
      <app-field-errors [for]="id + '-err'" [errors]="errors()" />
    </div>
  `,
})
export class RichTextEditor extends FieldEditorBase {
  private readonly area = viewChild.required<ElementRef<HTMLElement>>('area');
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);

  protected readonly toolbar = TOOLBAR;
  protected readonly errors = computed(() => messagesOf(this.control()));

  /** The toolbar's one tab stop (its first button until the arrow keys move it). */
  protected readonly stop = signal(0);

  /** Whether each toolbar button's format is on where the cursor is. */
  protected readonly pressed = signal<readonly (boolean | null)[]>(TOOLBAR.map(() => null));

  protected readonly linking = signal(false);
```

with:

```ts
      <app-field-errors [for]="id + '-err'" [errors]="errors()" />
    </div>
    @if (images) {
      <app-insert-image [field]="ariaLabel() ?? field().label" (inserted)="insertImage($event)" />
    }
  `,
})
export class RichTextEditor extends FieldEditorBase {
  private readonly area = viewChild.required<ElementRef<HTMLElement>>('area');
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);
  private readonly insertDialog = viewChild(InsertImage);

  /** On the edit page, images come from the record's own files. */
  protected readonly images = inject(EditContext, { optional: true }) !== null;

  protected readonly toolbar = this.images ? [...TOOLBAR, ...IMAGE] : TOOLBAR;
  protected readonly errors = computed(() => messagesOf(this.control()));

  /** The toolbar's one tab stop (its first button until the arrow keys move it). */
  protected readonly stop = signal(0);

  /** Whether each toolbar button's format is on where the cursor is. */
  protected readonly pressed = signal<readonly (boolean | null)[]>(this.toolbar.map(() => null));

  protected readonly linking = signal(false);
```

In `client/src/app/fields/editors/rich-text.ts`, replace:

```ts
        this.control()().value.set(this.written);
      },
      onTransaction: ({ editor }) => this.pressed.set(TOOLBAR.map((button) => (button === 'sep' ? null : button.active(editor)))),
    });
  }

  protected press(button: ToolbarButton, index: number): void {
    this.stop.set(index);
    if (!this.editor) {
      return;
    }
```

with:

```ts
        this.control()().value.set(this.written);
      },
      onTransaction: ({ editor }) => this.pressed.set(this.toolbar.map((button) => (button === 'sep' ? null : button.active(editor)))),
    });
  }

  protected press(button: ToolbarButton, index: number): void {
    this.stop.set(index);
    if (!this.editor) {
      return;
    }

    if (button.icon === 'image') {
      this.insertDialog()?.open();
      return;
    }
```

In `client/src/app/fields/editors/rich-text.ts`, replace:

```ts
  }

  protected closeLink(): void {
    this.linking.set(false);
```

with:

```ts
  }

  /** Puts the chosen image where the cursor was, as `attachment:{id}` with its alt text. */
  protected insertImage(image: ChosenImage): void {
    this.editor?.chain().focus().setImage({ src: `attachment:${image.id}`, alt: image.alt }).run();
  }

  protected closeLink(): void {
    this.linking.set(false);
```

In `client/src/app/fields/editors/rich-text.ts`, replace:

```ts
      event.preventDefault();
      buttons[next]!.focus();
      this.stop.set(TOOLBAR.indexOf(TOOLBAR.filter((b) => b !== 'sep')[next]!));
    }
  }
```

with:

```ts
      event.preventDefault();
      buttons[next]!.focus();
      this.stop.set(this.toolbar.indexOf(this.toolbar.filter((b) => b !== 'sep')[next]!));
    }
  }
```

- [ ] **Step 4: Run the tests**

```bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error")
(cd client && npm run build 2>&1 | grep -E "index.html|eval|WARNING")
```

Expected:

```text
      Tests  578 passed (578)
All files pass linting.
index.html has no inline scripts or event handlers.
No script uses eval or new Function.
```

- [ ] **Step 5: Commit**

```bash
git add client/src/app/fields/editors/insert-image.ts \
  client/src/app/fields/editors/rich-text.spec.ts \
  client/src/app/fields/editors/rich-text.ts
git commit -m "feat(client): Insert image puts one of the record's images, or a new upload, into rich text, with alt text required

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 5: End-to-end: a knowledge entry, uploads and an image in rich text

Stop any `dotnet run` of your own first: the tests need ports 5180 and 4200. The knowledge flow adds an entry for the
Payroll export feed from Harbor HR's page, finds it there and edits it; the uploads flow adds an image, an SVG (refused
before it is sent) and a PDF that isn't one (refused by the API) to Permit Portal, sees the image in place and deletes
a file; the image flow inserts an uploaded image into Keystone Access's long description with its alt text, sees it on
the record, and finds the file kept from deletion. Axe checks four new screens in light and dark, and the screenshots
gain three.

**Files:**
- Test: `client/e2e/recording.spec.ts`, `client/e2e/screens.spec.ts`

- [ ] **Step 1: Write the tests**

Create `client/e2e/recording.spec.ts`:

```ts
import { type Page, expect, test } from '@playwright/test';
import { readFileSync } from 'node:fs';
import { resolve } from 'node:path';
import { chooseTheme, expectAccessible, openHarbor, openSystem, signIn, words } from './support';

/** A real PNG: the sample data's diagram (src/Vitals.Data/Seeding/harbor-architecture.png). */
const PNG = { name: 'harbor-architecture.png', mimeType: 'image/png', buffer: readFileSync(resolve(__dirname, '..', '..', 'src', 'Vitals.Data', 'Seeding', 'harbor-architecture.png')) };

/** The 2c flows of recording what people know (sub-project 2 spec 3, "2c", and 7): knowledge entries and files. */
test('knowledge: add an entry for a component from Harbor HR’s page, find it there, and edit it', async ({ page }) => {
  await signIn(page);
  await openHarbor(page);

  // 1. Add knowledge entry: the drawer, with only title and solution required.
  await page.locator('.toolbar').getByRole('button', { name: 'Add knowledge entry' }).click();
  const drawer = page.getByRole('dialog', { name: 'Add knowledge entry' });
  await expect(drawer.getByLabel(/^Title/)).toBeFocused();
  await drawer.getByRole('button', { name: 'Add knowledge entry' }).click();
  await expect(drawer.locator('.ferror')).toHaveText(['Enter a title.', 'Enter a solution.']);

  await drawer.getByLabel(/^Title/).fill('Bank rejects the payroll file');
  await drawer.getByLabel('Component').selectOption({ label: 'Payroll export feed' });
  await drawer.getByRole('textbox', { name: 'Symptoms' }).fill('The bank answers “file format error” at 03:10.');
  await drawer.getByRole('textbox', { name: /^Solution/ }).fill('Re-run the export with the bank’s new header, then call the bank.');
  await drawer.getByLabel('Tags').fill('bank, export');
  await drawer.getByRole('button', { name: 'Add knowledge entry' }).click();
  await expect(drawer).toBeHidden();

  // 2. It is the newest entry, on the component, open, and the address names it (its number is the next one free).
  const added = page.getByText(/^Added KB-\d{4} to Payroll export feed\.$/);
  await expect(added).toBeVisible();
  const number = /KB-\d{4}/.exec((await added.textContent()) ?? '')![0];
  const anchor = number.toLowerCase();
  await expect(page).toHaveURL(new RegExp(`#${anchor}$`));
  const entry = page.locator(`#${anchor}`);
  await expect(entry.locator('.kb__title')).toHaveText(words(`${number} Bank rejects the payroll file`));
  await expect(entry.locator('.kb__meta')).toContainText('Payroll export feed');
  await expect(entry.locator('.kb__body')).toContainText('Re-run the export with the bank’s new header');
  await expect(page.locator('#sec-panel-knowledge article.kb').first()).toHaveId(anchor);

  // 3. Edit it: the drawer opens on the entry, and saves it on its own.
  await entry.getByRole('button', { name: `Edit ${number}` }).click();
  const edit = page.getByRole('dialog', { name: `Edit ${number}` });
  await expect(edit.getByLabel(/^Title/)).toHaveValue('Bank rejects the payroll file');
  await edit.getByLabel(/^Title/).fill('Bank rejects the payroll file’s header');
  await edit.getByRole('button', { name: 'Save entry' }).click();
  await expect(edit).toBeHidden();
  await expect(entry.locator('.kb__title')).toContainText('Bank rejects the payroll file’s header');

  // 4. The Knowledge list has it first.
  await page.goto('/knowledge');
  await expect(page.locator('tr.krow').first()).toContainText('Bank rejects the payroll file’s header');
});

test('uploads: an image shown in place, files refused for their type and their content, and a deleted file', async ({ page }) => {
  await signIn(page);
  await openSystem(page, 'Permit Portal');
  const panel = page.locator('#sec-panel-attachments');
  await expect(panel.locator('.bay')).toContainText('Drop files here to attach them');

  // 1. Three files at once: an image, an SVG (refused before it is sent) and a PDF that isn't one (refused by the API).
  await panel.locator('.bay input[type=file]').setInputFiles([
    PNG,
    { name: 'permit-network.svg', mimeType: 'image/svg+xml', buffer: Buffer.from('<svg xmlns="http://www.w3.org/2000/svg"/>') },
    { name: 'inspection-invoice.pdf', mimeType: 'application/pdf', buffer: Buffer.from('not a pdf') },
  ]);
  const intake = panel.locator('.intake');
  await expect(intake.locator('.intake__strip')).toHaveText(words('Adding files to Permit Portal 1 added · 2 refused Clear list'));
  await expect(intake.locator('.up').filter({ hasText: 'permit-network.svg' })).toContainText('SVG files aren’t allowed. They can run scripts in a browser.');
  await expect(intake.locator('.up').filter({ hasText: 'inspection-invoice.pdf' })).toContainText('Its content isn’t a PDF, though its name ends in .pdf.');

  // 2. The image shows in place, loaded from VITALS.
  const figure = panel.locator('.figure').filter({ hasText: 'harbor-architecture.png' });
  await expect(figure.locator('img')).toHaveJSProperty('complete', true);
  expect(await figure.locator('img').evaluate((img: HTMLImageElement) => img.naturalWidth)).toBeGreaterThan(0);
  await expect(page.getByText('Added harbor-architecture.png to Permit Portal.')).toBeVisible();

  // 3. Clear the list, and delete the image (nothing uses it).
  await intake.getByRole('button', { name: 'Clear list' }).click();
  await expect(panel.locator('.intake')).toHaveCount(0);
  await figure.getByRole('button', { name: 'Delete harbor-architecture.png' }).click();
  const confirm = page.getByRole('dialog', { name: 'Delete this file?' });
  await expect(confirm.getByRole('button', { name: 'Cancel' })).toBeFocused();
  await confirm.getByRole('button', { name: 'Delete file' }).click();
  await expect(confirm).toBeHidden();
  await expect(panel.locator('.figure')).toHaveCount(0);
  await expect(page.locator('#h-panel-attachments')).toBeFocused();
});

test('insert image: an image uploaded into rich text with its alt text, shown on the record and kept from deletion', async ({ page }) => {
  await signIn(page);
  await openSystem(page, 'Keystone Access');
  await page.getByRole('link', { name: 'Edit', exact: true }).click();
  await expect(page.locator('#edit-title')).toHaveText('Keystone Access');

  // 1. Insert image from the long description's toolbar, uploading a new image there.
  const description = page.locator('.rtx').filter({ has: page.getByRole('textbox', { name: 'Long description' }) });
  await description.getByRole('textbox', { name: 'Long description' }).click();
  await description.getByRole('button', { name: 'Insert image' }).click();
  const dialog = page.getByRole('dialog', { name: 'Insert image' });
  await dialog.locator('.bay input[type=file]').setInputFiles(PNG);
  await expect(dialog.locator('.thumb input')).toBeChecked();
  await dialog.getByRole('button', { name: 'Insert image' }).click();
  await expect(dialog.locator('.ferror')).toHaveText('Describe the image for people who can’t see it.');
  await dialog.getByLabel(/^Alt text/).fill('Badge readers and the console, as wired');
  await dialog.getByRole('button', { name: 'Insert image' }).click();
  await expect(dialog).toBeHidden();
  await expect(description.locator('img[alt="Badge readers and the console, as wired"]')).toBeVisible();

  // 2. Save: the record page shows it in the long description.
  await page.getByRole('button', { name: 'Save changes' }).click();
  await expect(page.getByRole('heading', { level: 1, name: 'Keystone Access' })).toBeVisible();
  const shown = page.locator('#sec-overview img[alt="Badge readers and the console, as wired"]');
  await expect(shown).toBeVisible();
  expect(await shown.evaluate((img: HTMLImageElement) => img.naturalWidth)).toBeGreaterThan(0);

  // 3. The file is in use, so it can't be deleted until the text lets it go.
  const panel = page.locator('#sec-panel-attachments');
  await expect(panel.locator('.figure .uses')).toHaveText(words('Used in Long description'));
  await panel.getByRole('button', { name: 'Delete harbor-architecture.png' }).click();
  const inUse = page.getByRole('dialog', { name: 'This file is in use' });
  await expect(inUse.locator('.plist')).toHaveText(words('Overview Long description Image in the text'));
  await inUse.locator('.modal__foot').getByRole('button', { name: 'Close' }).click();
  await expect(inUse).toBeHidden();
});

/** The 2c screens of recording, and the states that add something to look at. */
const screens: { name: string; open: (page: Page) => Promise<void> }[] = [
  {
    name: 'the knowledge drawer',
    open: async (page) => {
      await openHarbor(page);
      await page.locator('.toolbar').getByRole('button', { name: 'Add knowledge entry' }).click();
      await expect(page.locator('dialog.drawer .ProseMirror')).toHaveCount(3);
    },
  },
  {
    name: 'the Attachments panel with refused files',
    open: async (page) => {
      await openHarbor(page);
      await page.locator('#sec-panel-attachments .bay input[type=file]').setInputFiles([{ name: 'harbor-network.svg', mimeType: 'image/svg+xml', buffer: Buffer.from('<svg/>') }]);
      await expect(page.locator('.intake .up')).toHaveCount(1);
    },
  },
  {
    name: 'the delete confirmation',
    open: async (page) => {
      await openHarbor(page);
      await page.getByRole('button', { name: 'Delete harbor-architecture.png' }).click();
      await expect(page.getByRole('dialog', { name: 'Delete this file?' })).toBeVisible();
    },
  },
  {
    name: 'the Insert image dialog',
    open: async (page) => {
      await openHarbor(page);
      await page.getByRole('link', { name: 'Edit', exact: true }).click();
      await page.getByRole('button', { name: 'Insert image' }).first().click();
      await expect(page.getByRole('dialog', { name: 'Insert image' }).locator('.thumb').first()).toBeVisible();
    },
  },
];

for (const theme of ['Light', 'Dark'] as const) {
  for (const screen of screens) {
    test(`${screen.name} meets WCAG 2.2 A and AA in ${theme}`, async ({ page }) => {
      await signIn(page);
      await chooseTheme(page, theme);
      await screen.open(page);
      await expectAccessible(page);
    });
  }
}
```

In `client/e2e/screens.spec.ts`, replace:

```ts
  },
  {
    name: 'add-link',
    open: async (page) => {
```

with:

```ts
  },
  {
    name: 'knowledge-drawer',
    open: async (page) => {
      await openHarbor(page);
      await page.locator('.toolbar').getByRole('button', { name: 'Add knowledge entry' }).click();
      await expect(page.locator('dialog.drawer .ProseMirror')).toHaveCount(3);
    },
  },
  {
    name: 'attachments-refused',
    open: async (page) => {
      await openHarbor(page);
      await page.locator('#sec-panel-attachments .bay input[type=file]').setInputFiles([
        { name: 'harbor-network.svg', mimeType: 'image/svg+xml', buffer: Buffer.from('<svg/>') },
        { name: 'payroll-run-recording.mov', mimeType: 'video/quicktime', buffer: Buffer.from('x') },
      ]);
      await expect(page.locator('.intake .up')).toHaveCount(2);
      await page.locator('#sec-panel-attachments').scrollIntoViewIfNeeded();
    },
  },
  {
    name: 'insert-image',
    open: async (page) => {
      await openHarbor(page);
      await page.getByRole('link', { name: 'Edit', exact: true }).click();
      await page.getByRole('button', { name: 'Insert image' }).first().click();
      await expect(page.getByRole('dialog', { name: 'Insert image' }).locator('.thumb').first()).toBeVisible();
    },
  },
  {
    name: 'add-link',
    open: async (page) => {
```

- [ ] **Step 2: Run the tests**

```bash
(cd client && npm run e2e 2>&1 | grep -E "^ +[0-9]+ (passed|failed)" | sed -E "s/ \([0-9.]+m?s?\)//")
ls client/e2e-screenshots | wc -l | tr -d " "
```

Expected:

```text
  63 passed
61
```

The 63 tests are the 52 before, the 3 flows and the 8 axe checks. The 61 pictures are the fifteen screens at 1440 and
390 wide in Light and Dark, and the review of someone else's changes from the 2b flow. Put the new ones beside the
samples in `docs/design-samples/sub-project-2c/`; nothing is compared automatically. On macOS the shutdown may print
a `libc++abi … mutex lock failed` line; it is harmless.

- [ ] **Step 3: Commit**

```bash
git add client/e2e/recording.spec.ts \
  client/e2e/screens.spec.ts
git commit -m "test(e2e): a knowledge entry added and edited, an image uploaded and shown in place, refused uploads, an image inserted into rich text, axe in light and dark, and screenshots

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 6: README and design log

The README says what the client now does; the design log gets a 2c section with Decisions 15 to 32 and what is
accepted for now.

**Files:**
- Modify: `README.md`, `docs/design-log.md`

- [ ] **Step 1: Update the README and the design log**

In `README.md`, replace:

```markdown
## Reference data and sample data

Every database gets the reference data when the API starts, in every environment: the system types (Vended, Developed), the system classes A to D with their review cycles (90, 180, 365 and 365 days), the environments (Development, Integration, Production), the link types (depends on, integrates with, replaced by), the default settings, and five templates: Vended System, Developed System, Interface, Integration and Scheduled Job. The setting `Seed:ReferenceDataVersion` in the `AppSettings` table records which version of the reference data the database has, and each version is added only once. Lookup values, settings and templates that an administrator deletes, renames or changes afterwards stay that way; a later release that adds reference data adds only its new items.

In Development (`Seed:SampleData` is `true` in `appsettings.Development.json`, and nowhere else), an empty database also gets the sample systems of the design samples: Harbor HR with its three components, six knowledge entries, certificates and secrets, a field added to it only and an architecture diagram; Permit Portal, whose review is overdue; Keystone Access, whose management console's certificate expires within a week; and Riverton ERP, Active Directory and PeopleTrack (archived), which Harbor HR's links point at. Dates are counted from the day the sample data is added, so on that day the certificate is about to expire and the review is overdue. The secret svc_harbor_sftp on the Payroll export feed has a stored value, `not-a-real-password (VITALS sample data)`. Sample data is added only when there are no systems at all, so it never mixes with your own. Outside Development it is not added even when `Seed:SampleData` is `true`, unless `Seed:SampleDataOutsideDevelopment` is `true` as well. To see it on a development database you already have, stop the API and delete the `App_Data` folder; if the sample data cannot be added and the API stops, do the same, or set `Seed:SampleData` to `false`.

## Sign in from a script
```

with:

```markdown
## Reference data and sample data

Every database gets the reference data when the API starts, in every environment: the system types (Vended, Developed, Infrastructure), the system classes A to D with their review cycles (90, 180, 365 and 365 days), the environments (Development, Integration, Production), the link types (depends on, integrates with, replaced by), the default settings, and seven templates: Vended System, Developed System, Interface, Integration, Scheduled Job, and, for shared database servers, Database server (a system) and Database (one of its components). The setting `Seed:ReferenceDataVersion` in the `AppSettings` table records which version of the reference data the database has, and each version is added only once. Lookup values, settings and templates that an administrator deletes, renames or changes afterwards stay that way; a later release that adds reference data adds only its new items.

In Development (`Seed:SampleData` is `true` in `appsettings.Development.json`, and nowhere else), an empty database also gets the sample systems of the design samples: Harbor HR with its three components, six knowledge entries, certificates and secrets, a field added to it only and an architecture diagram; Permit Portal, whose review is overdue; Keystone Access, whose management console's certificate expires within a week; and Riverton ERP, Active Directory and PeopleTrack (archived), which Harbor HR's links point at; and SQLCLUS01, a two-node virtual SQL Server cluster with a generic host name and DNS aliases, holding the Payroll database that Harbor HR and its Payroll export feed depend on. Dates are counted from the day the sample data is added, so on that day the certificate is about to expire and the review is overdue. The secret svc_harbor_sftp on the Payroll export feed has a stored value, `not-a-real-password (VITALS sample data)`. Sample data is added only when there are no systems at all, so it never mixes with your own. Outside Development it is not added even when `Seed:SampleData` is `true`, unless `Seed:SampleDataOutsideDevelopment` is `true` as well. To see it on a development database you already have, stop the API and delete the `App_Data` folder; if the sample data cannot be added and the API stops, do the same, or set `Seed:SampleData` to `false`.

## Sign in from a script
```

In `README.md`, replace:

````markdown
curl -s -b jar $B/records/$ID/attachments | jq '.[] | {fileName, contentType, sizeBytes}'
curl -s -b jar -o downloaded.png $B/attachments/$ATTACHMENT
```

The extension must be allowed (`Storage:AllowedExtensions`) and the content must match it: a PNG must really be a PNG. SVG and HTML are never allowed, and neither are `docx`, `xlsx`, `pptx` and `vsdx` files that contain a macro project (`vbaProject.bin`). The legacy `doc`, `xls` and `ppt` formats can carry macros too and are not in the default list; if an administrator allows them, only their signature is checked, so allow them only if that is acceptable. The content type always comes from the extension. Downloads are sent with `X-Content-Type-Options: nosniff` and a Content-Security-Policy that runs nothing; PNG, JPEG, GIF and WebP images are shown inline and everything else downloads. An attachment that the record still uses cannot be deleted, and archived records keep their attachments readable but take no changes.

## The Angular client

`client/` is the Angular app (Angular 22: standalone components, signals, zoneless, strict TypeScript, Vitest for unit tests). It has the sign-in page, the signed-in frame (the rail, and the top bar with the theme switch, the user and "Sign out") and the reading screens: the Systems list (the start page), each system's and component's page with its on-call panel, revealing a secret value (Editors and Administrators), Mark reviewed, and the Knowledge list. Editors and Administrators also get the editing screens: New system and Add component, the edit page (`/systems/{id}/edit`, `/components/{id}/edit`), adding a field to one record, the review of someone else's changes after a conflict, the template update and Archive and Restore. Knowledge entries, uploads and links come next (sub-project 2c); Dashboard and Search are placeholders until sub-projects 5 and 4. Its look follows the approved design, Direction A (`docs/design-samples/direction-a-nameplate.html`): `client/src/styles/tokens.css` holds the design's tokens, in light and dark (dark follows the system, or `<html data-theme="dark">`), and the fonts (Barlow Condensed, Martian Mono and Public Sans, under the SIL Open Font License) are installed from npm and served by VITALS itself.

From `client/`:
````

with:

````markdown
curl -s -b jar $B/records/$ID/attachments | jq '.[] | {fileName, contentType, sizeBytes}'
curl -s -b jar -o downloaded.png $B/attachments/$ATTACHMENT
curl -s -b jar $B/attachments/limits
```

The extension must be allowed (`Storage:AllowedExtensions`) and the content must match it: a PNG must really be a PNG. SVG and HTML are never allowed, and neither are `docx`, `xlsx`, `pptx` and `vsdx` files that contain a macro project (`vbaProject.bin`). The legacy `doc`, `xls` and `ppt` formats can carry macros too and are not in the default list; if an administrator allows them, only their signature is checked, so allow them only if that is acceptable. The content type always comes from the extension. Downloads are sent with `X-Content-Type-Options: nosniff` and a Content-Security-Policy that runs nothing; PNG, JPEG, GIF and WebP images are shown inline and everything else downloads. An attachment that the record still uses cannot be deleted, and archived records keep their attachments readable but take no changes. `GET attachments/limits` gives any reader the size limit and the allowed extensions, so the app refuses a file of the wrong type or size before sending it.

## Finding records by name, alias or host name

`GET records/lookup?q=` is the record picker behind "Add link" and "Link to a system": active systems, then components, whose name or one of whose aliases contains `q` (ignoring case), then host names that start with it (a server's host, a server's DNS aliases, and host-name fields such as a database server's generic host name), each saying where it sits. `q` is trimmed and at most 100 characters; under 2 characters finds nothing; `limit` (1 to 50, 20 by default) applies to each of the three.

```bash
curl -s -b jar "$B/records/lookup?q=hrsql" | jq '.[] | {name, match, host: .host.name, source: .host.source}'
```

## The Angular client

`client/` is the Angular app (Angular 22: standalone components, signals, zoneless, strict TypeScript, Vitest for unit tests). It has the sign-in page, the signed-in frame (the rail, and the top bar with the theme switch, the user and "Sign out") and the reading screens: the Systems list (the start page), each system's and component's page with its on-call panel, revealing a secret value (Editors and Administrators), Mark reviewed, and the Knowledge list. Editors and Administrators also get the editing screens: New system and Add component, the edit page (`/systems/{id}/edit`, `/components/{id}/edit`), adding a field to one record, the review of someone else's changes after a conflict, the template update and Archive and Restore. On a record's page they also add and edit knowledge entries, upload, show and delete files, and add and remove links with the record picker, which finds systems, components and databases by name and records by host name. A database server's page shows its databases and the systems that need them. Dashboard and Search are placeholders until sub-projects 5 and 4. Its look follows the approved design, Direction A (`docs/design-samples/direction-a-nameplate.html`): `client/src/styles/tokens.css` holds the design's tokens, in light and dark (dark follows the system, or `<html data-theme="dark">`), and the fonts (Barlow Condensed, Martian Mono and Public Sans, under the SIL Open Font License) are installed from npm and served by VITALS itself.

From `client/`:
````

In `README.md`, replace:

```markdown
| `npm run check:api` | Fails when `src/app/api/schema.d.ts` is out of date with the API. |
| `npm run e2e:install` | Installs the browser the end-to-end tests use (Chromium, for Playwright). Once per machine, and after Playwright is upgraded. |
| `npm run e2e` | The end-to-end tests (Playwright): starts VITALS with `dotnet run` on data of its own, signs in as the development administrator and walks through the screens (reading; creating, editing and saving a system, with a refused value and a conflict), with axe accessibility checks in light and dark. Pictures of every screen land in `client/e2e-screenshots/`. |

The end-to-end tests need ports 5180 and 4200 free (stop your own `dotnet run` first). They never touch your database, attachments, user-secrets or `~/.aspnet`: `e2e/start-vitals.mjs` gives the run a new temporary folder with its own SQLite database, attachments folder, secret key and home folder, and removes it afterwards. The browser goes where Playwright keeps browsers (`PLAYWRIGHT_BROWSERS_PATH`, or its default cache folder).

The client's types for the API are generated from the OpenAPI document that every `dotnet build` writes to `artifacts/openapi/Vitals.Api.json`, and the generated file is committed. After changing an endpoint or a contract, run `dotnet build Vitals.slnx`, then `npm run generate:api` in `client/`, and commit the result. `npm run check:api` (after a build) fails when someone forgot; a CI pipeline should run it.

The edit page shows the whole record as a form, built with Angular's signal forms (`@angular/forms/signals`) over a copy of the record, and saves it whole. Each field type has an editor next to its display in `client/src/app/fields/`, loaded the first time a page needs it; rich text is edited with Tiptap (MIT), which loads only with the edit page's rich-text fields and keeps to the HTML the server keeps. The API decides what is valid: its problems are placed on their fields by path and counted in the outline, and an empty required field never stops a save. New secret values are stored after the record is saved, one by one, and stay on the page if one fails. Leaving the page, closing the tab or signing out with unsaved changes asks first; nothing is kept in the browser.

The client keeps no tokens of its own. The sign-in cookie is HttpOnly; Angular reads the `XSRF-TOKEN` cookie and sends it back as `X-XSRF-TOKEN` on every POST, PUT and DELETE, and the app fetches a new token at startup and after signing in and out. A 401 from the API sends the user to the sign-in page, which returns them where they were.
```

with:

```markdown
| `npm run check:api` | Fails when `src/app/api/schema.d.ts` is out of date with the API. |
| `npm run e2e:install` | Installs the browser the end-to-end tests use (Chromium, for Playwright). Once per machine, and after Playwright is upgraded. |
| `npm run e2e` | The end-to-end tests (Playwright): starts VITALS with `dotnet run` on data of its own, signs in as the development administrator and walks through the screens (reading; creating, editing and saving a system, with a refused value and a conflict; links, a database server, knowledge entries, uploads and an image in rich text), with axe accessibility checks in light and dark. Pictures of every screen land in `client/e2e-screenshots/`. |

The end-to-end tests need ports 5180 and 4200 free (stop your own `dotnet run` first). They never touch your database, attachments, user-secrets or `~/.aspnet`: `e2e/start-vitals.mjs` gives the run a new temporary folder with its own SQLite database, attachments folder, secret key and home folder, and removes it afterwards. The browser goes where Playwright keeps browsers (`PLAYWRIGHT_BROWSERS_PATH`, or its default cache folder).

The client's types for the API are generated from the OpenAPI document that every `dotnet build` writes to `artifacts/openapi/Vitals.Api.json`, and the generated file is committed. After changing an endpoint or a contract, run `dotnet build Vitals.slnx`, then `npm run generate:api` in `client/`, and commit the result. `npm run check:api` (after a build) fails when someone forgot; a CI pipeline should run it.

The edit page shows the whole record as a form, built with Angular's signal forms (`@angular/forms/signals`) over a copy of the record, and saves it whole. Each field type has an editor next to its display in `client/src/app/fields/`, loaded the first time a page needs it; rich text is edited with Tiptap (MIT), which loads only with the edit page's rich-text fields and keeps to the HTML the server keeps. The API decides what is valid: its problems are placed on their fields by path and counted in the outline, and an empty required field never stops a save. New secret values are stored after the record is saved, one by one, and stay on the page if one fails. Files go to the record as soon as they are chosen (two at a time, with their progress, and on while you move to another page): an attachment field holds the ones uploaded through it, and Insert image offers only the record's own images, each with its alt text. Leaving the page, closing the tab or signing out with unsaved changes asks first; nothing is kept in the browser.

The client keeps no tokens of its own. The sign-in cookie is HttpOnly; Angular reads the `XSRF-TOKEN` cookie and sends it back as `X-XSRF-TOKEN` on every POST, PUT and DELETE, and the app fetches a new token at startup and after signing in and out. A 401 from the API sends the user to the sign-in page, which returns them where they were.
```

In `docs/design-log.md`, replace:

```markdown
- A browser's password manager may still offer to save a secret value typed on the edit page; the value's input asks it not to (`autocomplete="new-password"` and the managers' own "ignore" attributes).
- The archived banner names who changed the record last and when, which is who archived it unless something changed since (restore and archive are the only changes an archived record takes).
```

with:

```markdown
- A browser's password manager may still offer to save a secret value typed on the edit page; the value's input asks it not to (`autocomplete="new-password"` and the managers' own "ignore" attributes).
- The archived banner names who changed the record last and when, which is who archived it unless something changed since (restore and archive are the only changes an archived record takes).


## 2026-10-06: Sub-project 2c (knowledge entries, uploads, links and database platforms)

**Servers show the columns their template chooses.** The server type has a setting, `columns` (host, DNS aliases, platform, IP, role, environment, URL, notes; host always), and its default is the set every server field had before. Parts a template leaves out are still kept and checked. A template sets it on the core Environments field through that list's item settings: a re-declared core list keeps its own item settings when its item type stays the same. *Why:* spec 2 section 3a; a database server's nodes need no IP, role or URL, and no record loses a value because its template stopped asking.

**A server can have DNS aliases and a platform.** Aliases are host names (at most 50), typed as chips or as one line, trimmed, with repeats dropped ignoring case; they are checked, searched and indexed (`FieldIndex`, Host) like the server's own host. The platform is `physical` or `virtual`. *Why:* spec 2 section 3a; the record picker finds a server by any name that points at it.

**Reference data version 2 adds the Infrastructure type and the Database server and Database templates** (ids `…06` and `…07`). The Database template also has an Instance field, which the approved sample shows; the database server's Instances table keeps ports as text (a port is a name, not an amount: 1433, never 1,433). A database at version 1 gets only these items, once. *Why:* spec 2 section 3a; reference data is added a version at a time and never re-created.

**The sample data gains SQLCLUS01,** a two-node virtual SQL Server cluster on the Database server template (a generic host name, two DNS aliases, a server with a DNS alias of its own, two instances), holding the Payroll database on the Database template. Harbor HR and its Payroll export feed depend on the database, SQLCLUS01 depends on Active Directory, and three knowledge entries (KB-0039, KB-0041, KB-0045) and a review match the approved sample `database-server.html`. *Why:* spec 2 section 3a; the record picker's host-name search and the database pages need something to show.

**The record picker's lookup (`GET records/lookup`) reads names in memory and host names from `FieldIndex`.** Systems, then components, whose name or an alias contains the text (names that start with it first), then host names that start with it: active records only, at most `limit` (20) of each, nothing under 2 characters, at most 100. Host names are matched in the database by their lower-case start (EF escapes the LIKE wildcards; the tests check it on SQLite), in a fixed order and capped at 1,000 rows; each is described from its record (a server, a server's DNS alias, or another field, the server first when several fields name it). *Why:* spec 2 section 5 item 4; nothing is queried inside JSON, and a two-letter search must not read the catalogue's documents.

**`GET attachments/limits` tells any reader the size limit and the allowed types,** so the browser refuses a wrong type or an oversized file before sending it. The API still checks every upload. *Why:* spec 2 section 9.

**A link names the other record's system, class and template, and a system can list its components' links (`includeComponents`).** *Why:* a link reads "DB Payroll database · SQLCLUS01", and a database server's page gathers its databases' "Required by" in one request.

**The record picker is one component, used by "Add link" and by "Link to a system".** It waits for typing to pause (0.2 s), drops answers to older searches, groups results as systems, components and databases, and host names, and says where a host sits ("DNS alias of sqlclus01-n1, a server in SQLCLUS01"). The record itself is left out, whether found by name or by a host name; records already linked are tagged. Up, down, Enter and Escape work as in a combobox. *Why:* spec 2 sections 3 and 9.

**A "Link to a system" field finds its record with the same picker,** so it can point at a component or a database too; the list of active systems it offered before is gone. A field links one way: only its record shows it. *Why:* spec 2 section 3 "2c".

**Adding a link refuses the same link twice before sending it** (same record, same type, this direction), and says how the link reads on both records. Links save on their own. The Links panel shows to Editors even when empty, so they can add the first. *Why:* spec 2 section 9; the API refuses duplicates too.

**Database servers and databases are known by the seeded templates' ids, or by those templates' names.** A database server's page shows its databases as the sample's rack, after its servers, each with the systems and components that need it (incoming "Depends on" links); its plate counts them, and its on-call panel says where to connect (the generic host name) and which systems need it. A database's page says who needs it, where to connect (its server's generic host name, its instance and port) and how many steps its restore procedure has. "Add database" opens Add component with the Database template chosen. *Why:* spec 2 sections 3a and 9; an administrator may have had a template called "Database" before version 2.

**Small rules of the 2c record pages:**
- A pinned contact shows on the plate as its name, with its role and phone under it.
- A section whose only field is rich text named as the section is shows it as prose, without a label (a database's restore procedure).
- With nothing expiring within 30 days, the on-call panel names the next certificate or secret to expire.
- A host name's tag says ALIAS when its field is about aliases ("DNS aliases"), HOST otherwise.
- A dialog's own element takes no place in the page's column.

**Knowledge entries are added and edited in the sample's drawer.** Title and solution are required (the solution's is said after a try at saving, as rich text shows its messages at once); symptoms, cause and solution use the edit page's rich-text editor (no images: an entry has no files of its own); tags are one line, split at commas. On a system, the entry can go on one of its components. Each saves on its own. Someone else's save of the same entry keeps what was typed and offers their version. Closing with typed text asks first, as leaving the page or signing out does (the record routes now have the unsaved-changes guard). After a save the page goes to the entry, open. *Why:* spec 2 section 3 "2c"; spec 1 section 4.5.

**Uploads go two at a time, each with its meter, from one queue for the whole app.** A file is checked against the limits first; the API's refusals are said in plain words with what to do (a PDF that isn't one, the size limit), and are read out as they happen; a network failure, a server error, a busy server (429) or a lapsed session stops the file, which can be tried again from the beginning. When every file is in, the list clears itself; otherwise it stays until cleared. An upload goes on when its page is left, and the file still arrives on its record; closing the tab while files are on their way asks first, and signing out stops them. A file dropped where nothing takes files is ignored rather than opened by the browser. *Why:* spec 2 sections 3 and 9; the sample's intake list; a file chosen is not lost to a click elsewhere.

**The Attachments panel shows images in place and other files to download, each saying where the record uses it.** A file is "used" wherever any text in a field names its id, exactly as the API decides when it refuses a delete; a file in use says where instead of offering Delete. *Why:* spec 2 section 3; one rule on both sides.

**An attachment field uploads straight to the record and holds what it uploaded;** taking a file out of the field keeps it in the record's attachments, and discarding the edit leaves uploaded files there too. Saving waits until the field's uploads are in. **Insert image** (edit page only) puts one of the record's images, or a new upload, at the cursor as `attachment:{id}`, with alt text required; it takes one PNG, JPEG, GIF or WebP image at a time, and offers only the record's own files. *Why:* spec 2 section 9.

**The 2c flows join the end-to-end tests:** a link to SQLCLUS01 found by a server's DNS alias, seen on both records and removed; the SQLCLUS01 and Payroll database pages; a knowledge entry added and edited; files uploaded, refused and deleted; an image inserted into rich text. Axe checks each new screen and dialog in light and dark, and the screenshots cover the new screens. *Why:* spec 2 section 7.

**Accepted for now (2c):**
- Host names are indexed as typed (lower case): an internationalised name typed in its `xn--` form, or the other way round, isn't found.
- The lookup reads every active record's name and aliases; search (sub-project 4) takes over beyond a department's catalogue.
- A database server's page reads each of its databases' records for the rack's facts (one request each, four at a time).
- A link between two components of the same system is listed on both sides when a system lists its components' links.
- Pinned fields stay in the plate only, as on every record page, though the database sample also shows them in their section; the plate keeps its Template and Next review cells.
- A knowledge entry can't be deleted from the page yet (the API can).
- Upload limits are read once per session (again only if that read failed); a change to them shows after a reload.
- A file an attachment field was uploading when its edit page was left arrives in the record's attachments, not in the field.
- Neither the page nor the server checks that an `attachment:` image in rich text is one of the record's own files (Insert image only offers those); every reader can read every attachment anyway.
- The lookup's escaping of LIKE wildcards is tested on SQLite; on SQL Server it rests on EF's translation.
- The end-to-end tests share one database and run in file order: the knowledge flow adds a seventh entry to Harbor HR after the reading flow has counted six.

```

- [ ] **Step 2: Check**

```bash
grep -c "^## 2026-10-06: Sub-project 2c" docs/design-log.md
```

Expected:

```text
1
```

- [ ] **Step 3: Commit**

```bash
git add README.md \
  docs/design-log.md
git commit -m "docs: README covers links, uploads, knowledge entries and database servers; 2c decisions in the design log

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

## Sub-project 2c exit criteria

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
      Tests  578 passed (578)
All files pass linting.
src/app/api/schema.d.ts matches the API.
index.html has no inline scripts or event handlers.
No script uses eval or new Function.
  63 passed
```

- `dotnet build` reports 0 warnings; Core 444, Data 604 and Api 674 tests pass (no server change in this plan); the client's 578 unit tests pass, lint is clean, the types match the API (`check:api`), `index.html` has no inline script and no script uses `eval` or `new Function`; Playwright passes 63 tests.
- The 2c flows of the brief all run in Playwright: a link added through a host-name match (plan 2c-2), a knowledge entry added and edited, an image uploaded and shown in place, refused uploads, the SQLCLUS01 page (plan 2c-2), with axe on every new screen in light and dark.
- `dotnet build` and `dotnet test` still work without Node.js.
- No independent review round and no screenshot sign-off (Michael, 2026-10-05): these checks are the exit criteria. The pictures in `client/e2e-screenshots/` are there to put beside the samples. The plans' code was reviewed while they were written, with a security lens on uploads.
- [ ] `docs/design-log.md` has the 2c section (Task 6) and "Status at merge" below is filled in; then a "ready to merge" message with the PR link.

## Status at merge (recorded after execution)

- **Delivery:** `feature/2c`, recreated from main `31a303e` after 2c-2 merged (PR #23), the code base the plan expected. This plan is its own pull request, and it completes sub-project 2.
- **Final counts:** Core 444, Data 604, Api 674, with 0 warnings. The client has 578 tests, lint is clean, and `check:api` and the build checks pass. Playwright passes 63 tests and writes 61 screenshots.
- **Divergences:** none in what was committed. Commit trailers name the model that wrote each commit. The executor's apply script first cut off Task 6's four-backtick README blocks; the README was reverted and reapplied, so the committed README matches the plan.
- **Reviews:** none, as Michael chose on 2026-10-05.
- **Still open:** see "Next".

## Next: sub-project 3 (exports)

Sub-project 2 (the record editor and viewer) is complete with this plan. Sub-project 3 (exports) comes next, then search (4), the dashboard and reminders (5), and SSO, roles and the audit screens (6).

- **Carried from 2c:**
  - A knowledge entry can't be deleted from the page (the API can).
  - Upload limits are read once per session, again only if that read failed; a change shows after a reload.
  - A file an attachment field was uploading when its edit page was left arrives in the record's attachments, not in the field.
  - Host names are indexed as typed, so an internationalised name's `xn--` and Unicode forms don't find each other.
  - The lookup reads every active record's name and aliases (search, sub-project 4, takes over at scale).
  - A database server's page reads each database's record (four at a time).
  - Neither the page nor the server checks that an `attachment:` image in rich text is one of the record's own files (Insert image only offers those; every reader can read every attachment).
  - The lookup's escaping of LIKE wildcards is tested on SQLite only; on SQL Server it rests on EF's translation.
  - The end-to-end tests share one database and run in file order: the knowledge flow adds a seventh entry to Harbor HR after the reading flow has counted six.
  - Pinned fields stay in the plate only, though the database sample also shows them in their section.
- **Carried from 2b:** fields are compared whole in the review of someone else's changes; a record-only field can't be taken off once saved; template settings aren't listed in the change notice; a password manager may still offer to save a typed secret value.
- **Carried from the Foundation and 2a:**
  - Before the first server install: persist the data-protection keys, handle forwarded headers from known proxies only, use SQL Server 2016 or later, and keep the secret key and attachments folder outside the application folder.
  - Not built yet: re-encrypting secret values with a new key, audit retention, a link in the To record's history, checking `attachment:` images in rich text on the server, a disk quota and orphaned files.
  - Known quirks: the build-time OpenAPI run writes a data-protection key to `~/.aspnet`; a preference change followed within 0.4 s by a full page reload is lost.
  - Platforms: the end-to-end tests need ports 5180 and 4200 and are verified on macOS only; the first run on Windows (SQL Server, `dotnet run`, SpaProxy) is still to come.
  - Scalar loads its fonts from fonts.scalar.com, and there is no API-only launch profile.
