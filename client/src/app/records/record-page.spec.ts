import { HttpTestingController } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Title } from '@angular/platform-browser';
import { Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import type { Editor } from '@tiptap/core';
import type { Attachment, KnowledgeEntry, MeResponse, RecordLink, RecordReminders, RecordResponse } from '../api/types';
import { history as historyOf } from '../audit/testing';
import { AuthService } from '../auth/auth.service';
import { TLS_REMINDER, acknowledgedEvent, harborReminders, harborTls } from '../reminders/testing';
import { Handover } from '../shared/handover';
import { ToastService } from '../shared/toast.service';
import { supportDialogs, words } from '../testing';
import { FEED_ID, HARBOR_ENTRIES, HARBOR_ID, HARBOR_LINKS, PAYROLL_DB_ID, entry, PAYROLL_DB_LINKS, SQL_ID, feed, harbor, link, lookupsFailed, payrollDb, recordPageProviders, reloadLookups, sqlclus01 } from './testing';

const diagram: Attachment = {
  id: '0199b1a0-0000-7000-8000-00000000d1a6', recordId: HARBOR_ID, fileName: 'harbor-architecture.png', contentType: 'image/png',
  sizeBytes: 188_416, sha256: 'ab', inline: true, uploadedAt: '2026-09-30T15:00:00Z', uploadedBy: 'Marcus Lee', available: true,
};

describe('RecordPage: a system', () => {
  let http: HttpTestingController;
  let harness: RouterTestingHarness;

  beforeEach(async () => {
    TestBed.configureTestingModule({ providers: recordPageProviders });
    http = TestBed.inject(HttpTestingController);
    harness = await RouterTestingHarness.create();
  });

  afterEach(() => {
    http.verify();
    lookupsFailed.set(false);
    reloadLookups.mockClear();
  });

  /** Opens a system's page and answers its four requests. */
  async function open(
    url: string,
    system: RecordResponse = harbor(),
    entries: KnowledgeEntry[] = HARBOR_ENTRIES,
    links: RecordLink[] = HARBOR_LINKS,
    files: Attachment[] = [diagram],
    reminders: RecordReminders = harborReminders(),
  ): Promise<HTMLElement> {
    void harness.navigateByUrl(url);
    await vi.waitFor(() => http.expectOne(`/api/v1/systems/${HARBOR_ID}`).flush(system), { interval: 1 });
    http.expectOne(`/api/v1/records/${HARBOR_ID}/knowledge-entries?includeComponents=true`).flush(entries);
    http.expectOne(`/api/v1/records/${HARBOR_ID}/links?includeComponents=true`).flush(links);
    http.expectOne(`/api/v1/records/${HARBOR_ID}/attachments`).flush(files);
    http.expectOne(`/api/v1/records/${HARBOR_ID}/reminders`).flush(reminders);
    await harness.fixture.whenStable();
    return harness.routeNativeElement!;
  }

  it('shows the data plate: name, aliases, class, pinned fields and review state', async () => {
    const page = await open(`/systems/${HARBOR_ID}`);

    expect(page.querySelector('h1[data-focus]')?.textContent).toBe('Harbor HR');
    expect(TestBed.inject(Title).getTitle()).toBe('Harbor HR · VITALS');
    expect(words(page.querySelector('.aliases'))).toBe('Also known as HRIS Harbor');
    expect(page.querySelector('.plate__class')?.getAttribute('aria-label')).toBe('Class A, reviewed every 90 days');
    expect([...page.querySelectorAll('.plate__grid dt')].map((dt) => dt.textContent)).toEqual(['ServiceNow CI', 'Type', 'Template', 'Owner', 'Last reviewed', 'Next review due']);
    expect(words(page.querySelector('.plate__grid .cell'))).toBe('ServiceNow CI CI0004127 Harbor HR Production');
    expect(words(page.querySelectorAll('.plate__grid .cell')[4]!)).toBe('Last reviewed Aug 23, 2026 41 days ago by Dana Whitfield');
    expect(words(page.querySelectorAll('.plate__grid .cell')[5]!)).toBe('Next review due Nov 21, 2026 In 49 days · class A, every 90 days');
    expect(words(page.querySelector('.plate__foot'))).toBe('Last changed 3 days ago by Marcus Lee Reminder open cert · 12 d In cycle 49 days to review');
    expect(page.querySelector('.plate__foot a.stag')?.getAttribute('href')).toContain('#sec-panel-reminders');
  });

  it('has two views under the plate: the record, and its history', async () => {
    const page = await open(`/systems/${HARBOR_ID}`);

    const views = [...page.querySelectorAll<HTMLAnchorElement>('.rview a')];
    expect(views.map((a) => [words(a), a.getAttribute('aria-current'), a.getAttribute('href')])).toEqual([
      ['Record', 'page', `/systems/${HARBOR_ID}`],
      ['History', null, `/systems/${HARBOR_ID}/history`],
    ]);
  });

  it('shows the History view under the plate at /systems/{id}/history', async () => {
    void harness.navigateByUrl(`/systems/${HARBOR_ID}/history`);
    await vi.waitFor(() => http.expectOne(`/api/v1/systems/${HARBOR_ID}`).flush(harbor()), { interval: 1 });
    http.expectOne(`/api/v1/records/${HARBOR_ID}/knowledge-entries?includeComponents=true`).flush(HARBOR_ENTRIES);
    http.expectOne(`/api/v1/records/${HARBOR_ID}/links?includeComponents=true`).flush(HARBOR_LINKS);
    http.expectOne(`/api/v1/records/${HARBOR_ID}/attachments`).flush([diagram]);
    http.expectOne(`/api/v1/records/${HARBOR_ID}/reminders`).flush(harborReminders());
    await vi.waitFor(() => http.expectOne((r) => r.url === `/api/v1/records/${HARBOR_ID}/history`).flush(historyOf()), { interval: 1 });
    await harness.fixture.whenStable();
    const page = harness.routeNativeElement!;

    expect(TestBed.inject(Title).getTitle()).toBe('History · Harbor HR · VITALS');
    expect(page.querySelector('.rview a[aria-current="page"]')?.textContent?.trim()).toMatch(/^History/);
    expect(page.querySelector('.record')).toBeNull();
    expect(words(page.querySelector('.tlog__pos'))).toBe('Showing 3 of 214 saves');
  });

  it('shows every section with something in it, numbered, with empty fields offered and record-only fields marked', async () => {
    const page = await open(`/systems/${HARBOR_ID}`);

    expect([...page.querySelectorAll('.rsec__title')].map((h) => h.textContent?.trim())).toEqual([
      'Overview', 'Environments', 'Support contacts', 'Vendor', 'Certificates and secrets', 'Operations', 'Components', 'Links', 'Attachments', 'Common problems and solutions', 'Reminders',
    ]);
    expect([...page.querySelectorAll('.rsec__no')].map((n) => n.textContent)).toEqual(['01', '02', '03', '04', '05', '06', '07', '08', '09', '10', '11']);
    expect(page.querySelector('#sec-overview .prose .rte')?.innerHTML).toBe('<p>Northwind hosts the application.</p>');
    expect(page.querySelector('#sec-overview')?.textContent).not.toContain('CI0004127');
    expect(page.querySelector('#sec-operations .field--local .local')?.textContent).toBe('This record only');
    expect(page.querySelector('#sec-environments .rsec__end')?.textContent?.trim()).toBe('2 servers in 2 environments');
    expect(words(page.querySelector('#sec-certificatesAndSecrets .rsec__end'))).toBe('1 expires within 30 days');
    expect(page.querySelector('#sec-certificatesAndSecrets .rsec__end .stag')?.className).toBe('stag stag--warn');

    const toggle = page.querySelector<HTMLButtonElement>('#sec-vendor .empty-line button')!;
    expect(words(page.querySelector('#sec-vendor .empty-line'))).toBe('2 empty fields hidden · Show');
    expect(page.querySelector<HTMLElement>('#empty-vendor')!.hidden).toBe(true);
    toggle.click();
    await harness.fixture.whenStable();
    expect(toggle.getAttribute('aria-expanded')).toBe('true');
    expect(page.querySelector<HTMLElement>('#empty-vendor')!.hidden).toBe(false);
    expect([...page.querySelectorAll('#empty-vendor dt')].map((dt) => dt.textContent)).toEqual(['Contract number', 'Renewal date']);
  });

  it('outlines the sections, with counts, as links to their anchors', async () => {
    const page = await open(`/systems/${HARBOR_ID}`);
    const links = [...page.querySelectorAll<HTMLAnchorElement>('.secnav a')];

    expect(links.map((a) => words(a))).toEqual(['Overview', 'Environments 2', 'Support contacts 2', 'Vendor', 'Certificates and secrets 1', 'Operations', 'Components 1', 'Links 2', 'Attachments 1', 'Problems 4', 'Reminders 1']);
    expect(links[3]!.getAttribute('href')).toBe(`/systems/${HARBOR_ID}#sec-vendor`);
  });

  it('keeps a system’s own links in its Links panel when its components’ links come back with them', async () => {
    const page = await open(`/systems/${HARBOR_ID}`, harbor(), HARBOR_ENTRIES, [...HARBOR_LINKS, link({ id: 'c1', recordId: FEED_ID, otherRecordId: 'bank', otherRecordName: 'Bank SFTP' })]);

    expect([...page.querySelectorAll('#sec-panel-links .rel > li')].map((li) => words(li))).toEqual(['Depends on C Riverton ERP The roster sync reads the ERP.', 'Replaces C PeopleTrack Archived']);
    expect(words(page.querySelector('#sec-panel-links .rsec__end'))).toBe('2 links');
  });

  it('lists components, links, attachments and knowledge entries, newest first', async () => {
    const page = await open(`/systems/${HARBOR_ID}`);

    expect(words(page.querySelector('#sec-panel-components tbody tr'))).toBe('Payroll export feed Sends the payroll file to the bank. Interface Developed 1');
    expect(page.querySelector('#sec-panel-components a')?.getAttribute('href')).toBe(`/components/${FEED_ID}`);
    expect([...page.querySelectorAll('#sec-panel-links .rel > li')].map((li) => words(li))).toEqual([
      'Depends on C Riverton ERP The roster sync reads the ERP.',
      'Replaces C PeopleTrack Archived',
    ]);
    expect(page.querySelector('#sec-panel-attachments img')?.getAttribute('src')).toBe(`/api/v1/attachments/${diagram.id}`);
    expect([...page.querySelectorAll('.kb')].map((kb) => kb.id)).toEqual(['kb-0031', 'kb-0027', 'kb-0024', 'kb-0019']);
    expect(words(page.querySelector('#kb-0031 .kb__meta'))).toBe('Payroll export feed Sep 12, 2026 · Dana Whitfield sftp firewall');
    expect(page.querySelector('#kb-0031 .kb__comp')?.getAttribute('href')).toBe(`/components/${FEED_ID}`);
    expect(page.querySelector('#kb-0027 .kb__comp')).toBeNull();
  });

  it('opens and closes an entry from its title', async () => {
    const page = await open(`/systems/${HARBOR_ID}`);
    const toggle = page.querySelector<HTMLButtonElement>('#kb-0027 .kb__toggle')!;

    expect(toggle.getAttribute('aria-expanded')).toBe('true');
    toggle.click();
    await harness.fixture.whenStable();

    expect(toggle.getAttribute('aria-expanded')).toBe('false');
    expect(page.querySelector<HTMLElement>('#kb-0027-body')!.hidden).toBe(true);
  });

  it('opens the entry an address names, and moves focus to it', async () => {
    const page = await open(`/systems/${HARBOR_ID}`);
    page.querySelector<HTMLButtonElement>('#kb-0024 .kb__toggle')!.click();
    await harness.fixture.whenStable();

    await harness.navigateByUrl(`/systems/${HARBOR_ID}#kb-0024`);
    await harness.fixture.whenStable();

    expect(page.querySelector('#kb-0024 .kb__toggle')?.getAttribute('aria-expanded')).toBe('true');
    expect(page.querySelector('#kb-0024')?.classList.contains('flash')).toBe(true);
    expect(document.activeElement).toBe(page.querySelector('#kb-0024 .kb__toggle'));
  });

  it('goes to a section that arrives after the record', async () => {
    void harness.navigateByUrl(`/systems/${HARBOR_ID}#sec-panel-knowledge`);
    await vi.waitFor(() => http.expectOne(`/api/v1/systems/${HARBOR_ID}`).flush(harbor()), { interval: 1 });
    http.expectOne(`/api/v1/records/${HARBOR_ID}/links?includeComponents=true`).flush([]);
    http.expectOne(`/api/v1/records/${HARBOR_ID}/attachments`).flush([]);
    http.expectOne(`/api/v1/records/${HARBOR_ID}/reminders`).flush(harborReminders({ items: [] }));
    TestBed.tick();
    expect(harness.routeNativeElement?.querySelector('#sec-panel-knowledge')).toBeNull();
    http.expectOne(`/api/v1/records/${HARBOR_ID}/knowledge-entries?includeComponents=true`).flush(HARBOR_ENTRIES);
    await harness.fixture.whenStable();

    expect(document.activeElement?.id).toBe('h-panel-knowledge');
  });

  it('goes back to a section chosen again from the outline', async () => {
    const page = await open(`/systems/${HARBOR_ID}#sec-vendor`);
    expect(document.activeElement?.id).toBe('h-vendor');
    page.querySelector<HTMLElement>('#rec-title')!.focus();

    await harness.navigateByUrl(`/systems/${HARBOR_ID}#sec-vendor`);
    await harness.fixture.whenStable();

    expect(document.activeElement?.id).toBe('h-vendor');
  });

  it('gives the record’s name the focus the loading heading had', async () => {
    void harness.navigateByUrl(`/systems/${HARBOR_ID}`);
    const loading = await vi.waitFor(
      () => {
        const heading = harness.routeNativeElement?.querySelector<HTMLElement>('#loading-title');
        if (!heading) {
          throw new Error('Not on the page yet');
        }

        return heading;
      },
      { interval: 1 },
    );
    loading.focus();

    http.expectOne(`/api/v1/systems/${HARBOR_ID}`).flush(harbor());
    http.match((r) => r.url.startsWith(`/api/v1/records/${HARBOR_ID}/`)).forEach((r) => r.flush([]));
    await harness.fixture.whenStable();

    expect(document.activeElement?.id).toBe('rec-title');
  });

  it('marks an archived record and its plate', async () => {
    const page = await open(`/systems/${HARBOR_ID}`, harbor({ isArchived: true }));

    expect(page.querySelector('.arch strong')?.textContent).toBe('This system is archived');
    expect(page.querySelector('.plate__strip')?.textContent).toContain('System record · Archived');
    expect(words(page.querySelector('.plate__foot .stag'))).toBe('Archived');
  });

  it('offers to read the lookups again when they failed', async () => {
    lookupsFailed.set(true);
    const page = await open(`/systems/${HARBOR_ID}`);
    const note = page.querySelector('.note[role="alert"]')!;

    expect(words(note)).toBe('Some labels and review cycles didn’t load, so codes show instead. Try again');
    note.querySelector<HTMLButtonElement>('button')!.click();
    expect(reloadLookups).toHaveBeenCalledOnce();

    lookupsFailed.set(false);
    await harness.fixture.whenStable();
    expect(page.querySelector('.note[role="alert"]')).toBeNull();
  });

  it('says when the record doesn’t exist, with a way back to Systems', async () => {
    void harness.navigateByUrl(`/systems/${HARBOR_ID}`);
    await vi.waitFor(() => http.expectOne(`/api/v1/systems/${HARBOR_ID}`).flush({ title: 'This system does not exist.' }, { status: 404, statusText: 'Not Found' }), { interval: 1 });
    http.match(() => true).forEach((r) => r.flush([]));
    await harness.fixture.whenStable();
    const page = harness.routeNativeElement!;

    expect(page.querySelector('h1[data-focus]')?.textContent).toBe('This record doesn’t exist or was deleted');
    expect(page.querySelector('a.btn')?.getAttribute('href')).toBe('/systems');
  });

  it('says what failed when the record didn’t load, and tries again', async () => {
    void harness.navigateByUrl(`/systems/${HARBOR_ID}`);
    await vi.waitFor(() => http.expectOne(`/api/v1/systems/${HARBOR_ID}`).flush(null, { status: 503, statusText: 'Unavailable' }), { interval: 1 });
    http.match(() => true).forEach((r) => r.flush([]));
    await harness.fixture.whenStable();
    const page = harness.routeNativeElement!;

    expect(page.querySelector('[role="alert"] p')?.textContent).toBe('The server had a problem (error 503). Try again in a moment.');
    page.querySelector<HTMLButtonElement>('[role="alert"] .btn')!.click();
    TestBed.tick();
    http.expectOne(`/api/v1/systems/${HARBOR_ID}`).flush(harbor());
    await harness.fixture.whenStable();

    expect(page.querySelector('h1[data-focus]')?.textContent).toBe('Harbor HR');
  });
});

describe('RecordPage: a component', () => {
  let http: HttpTestingController;
  let harness: RouterTestingHarness;

  beforeEach(async () => {
    TestBed.configureTestingModule({ providers: recordPageProviders });
    http = TestBed.inject(HttpTestingController);
    harness = await RouterTestingHarness.create();
  });

  afterEach(() => http.verify());

  /** Opens the Payroll export feed's page and answers its requests, its system's included. */
  async function open(component: RecordResponse = feed()): Promise<HTMLElement> {
    void harness.navigateByUrl(`/components/${FEED_ID}`);
    await vi.waitFor(() => http.expectOne(`/api/v1/components/${FEED_ID}`).flush(component), { interval: 1 });
    http.expectOne(`/api/v1/records/${FEED_ID}/knowledge-entries?includeComponents=true`).flush([HARBOR_ENTRIES[0]]);
    http.expectOne(`/api/v1/records/${FEED_ID}/links`).flush([]);
    http.expectOne(`/api/v1/records/${FEED_ID}/attachments`).flush([]);
    http.expectOne(`/api/v1/records/${FEED_ID}/reminders`).flush(harborReminders({ items: [], components: [] }));
    await vi.waitFor(() => http.expectOne(`/api/v1/systems/${HARBOR_ID}`).flush(harbor({ components: [...harbor().components, { ...harbor().components[0]!, id: 'sync', name: 'Nightly roster sync' }] })), { interval: 1 });
    await harness.fixture.whenStable();
    return harness.routeNativeElement!;
  }

  it('says which system it is part of, and takes that system’s class', async () => {
    const page = await open();

    expect(TestBed.inject(Title).getTitle()).toBe('Payroll export feed · Harbor HR · VITALS');
    expect(words(page.querySelector('.crumbs'))).toBe('Systems Harbor HR Payroll export feed');
    expect(page.querySelector('.parent')?.getAttribute('href')).toBe(`/systems/${HARBOR_ID}`);
    expect(words(page.querySelector('.parent'))).toBe('Part of A Harbor HR');
    expect([...page.querySelectorAll('.plate__strip span')].map((span) => words(span))).toEqual(['VITALS · Component record', 'Riverton County IT', 'Interface template v1']);
    expect(words(page.querySelector('.plate__class'))).toBe('Class A Set by Harbor HR');
    expect(page.querySelector('.plate__class')?.getAttribute('aria-label')).toBe('Class A, set by Harbor HR, reviewed every 90 days');
  });

  it('shows its system’s owner when it has none of its own, and what of it expires soon', async () => {
    const page = await open();
    const cells = [...page.querySelectorAll('.plate__grid .cell')].map((cell) => words(cell));

    expect(cells).toEqual([
      'Owner Dana Whitfield Owner of Harbor HR',
      'Type Developed',
      'Template Interface (v1) A feed or file transfer between two systems.',
      'Last reviewed Not yet Added Sep 2, 2026 by Marcus Lee',
      'Next review due Dec 1, 2026 In 59 days · class A, every 90 days',
      'Expiring ≤ 30 days 1 secret svc_harbor_sftp · Oct 31',
    ]);
    expect(words(page.querySelector('.plate__foot .stag'))).toBe('In cycle first review in 59 d');
  });

  it('shows its own owner when it has one', async () => {
    const page = await open(feed({ ownerName: 'Priya Raman', ownerEmail: 'priya.raman@riverton.example' }));

    expect(words(page.querySelector('.plate__grid .cell'))).toBe('Owner Priya Raman priya.raman@riverton.example');
  });

  it('starts its links with the system it is part of and that system’s other components', async () => {
    const page = await open();

    expect(words(page.querySelector('#sec-panel-links .rel > li'))).toBe('Part of A Harbor HR The system this component belongs to. Its other components: Nightly roster sync.');
  });
});

describe('RecordPage: Mark reviewed', () => {
  const user = signal<MeResponse | null>({ id: 'u-1', userName: 'mlee', displayName: 'Marcus Lee', email: null, roles: ['Reader', 'Editor'] });
  const show = vi.fn();
  let http: HttpTestingController;
  let harness: RouterTestingHarness;

  beforeEach(async () => {
    supportDialogs();
    show.mockClear();
    user.set({ id: 'u-1', userName: 'mlee', displayName: 'Marcus Lee', email: null, roles: ['Reader', 'Editor'] });
    TestBed.configureTestingModule({ providers: [...recordPageProviders, { provide: AuthService, useValue: { user } }, { provide: ToastService, useValue: { show } }] });
    http = TestBed.inject(HttpTestingController);
    harness = await RouterTestingHarness.create();
  });

  afterEach(() => http.verify());

  async function open(system: RecordResponse = harbor()): Promise<HTMLElement> {
    void harness.navigateByUrl(`/systems/${HARBOR_ID}`);
    await vi.waitFor(() => http.expectOne(`/api/v1/systems/${HARBOR_ID}`).flush(system), { interval: 1 });
    http.match((r) => r.url.startsWith(`/api/v1/records/${HARBOR_ID}/`)).forEach((r) => r.flush([]));
    await harness.fixture.whenStable();
    return harness.routeNativeElement!;
  }

  const markButton = (page: HTMLElement) => [...page.querySelectorAll<HTMLButtonElement>('.toolbar .btn')].find((b) => b.textContent?.toLowerCase().includes('review'));

  it('is offered to Editors on a record that isn’t archived', async () => {
    expect(markButton(await open())?.textContent?.trim()).toBe('Mark reviewed');
  });

  it('is not offered to Readers', async () => {
    user.set({ id: 'u-2', userName: 'pr', displayName: 'Priya Raman', email: null, roles: ['Reader'] });
    expect(markButton(await open())).toBeUndefined();
  });

  it('is not offered on an archived record', async () => {
    expect(markButton(await open(harbor({ isArchived: true })))).toBeUndefined();
  });

  const editLink = (page: HTMLElement) => [...page.querySelectorAll<HTMLAnchorElement>('.toolbar a.btn')].find((a) => a.textContent?.trim() === 'Edit');

  it('offers Editors “Edit”, which opens the edit page', async () => {
    expect(editLink(await open())?.getAttribute('href')).toBe(`/systems/${HARBOR_ID}/edit`);
  });

  it('offers “Add component” on a system, which opens the dialog for it', async () => {
    const page = await open();
    const add = [...page.querySelectorAll<HTMLButtonElement>('.toolbar button')].find((b) => b.textContent?.trim() === 'Add component')!;
    add.click();
    await harness.fixture.whenStable();

    const dialog = page.querySelector('app-create-dialog dialog')!;
    expect(dialog.hasAttribute('open')).toBe(true);
    expect(words(dialog.querySelector('h2'))).toBe('Add component');
    http.match((r) => r.url === '/api/v1/templates').forEach((r) => r.flush([]));
  });

  it('offers Editors the template’s newer version, saying what it changes', async () => {
    void harness.navigateByUrl(`/systems/${HARBOR_ID}`);
    (await vi.waitFor(() => http.expectOne(`/api/v1/systems/${HARBOR_ID}`))).flush(harbor({ templateCurrentVersion: 2 }));
    http.match((r) => r.url.startsWith(`/api/v1/records/${HARBOR_ID}/`)).forEach((r) => r.flush([]));
    (await vi.waitFor(() => http.expectOne('/api/v1/templates/t-vended/versions/1'))).flush({
      templateId: 't-vended', version: 1, createdAt: '2026-09-01T00:00:00Z', createdBy: 'System', sections: [],
      fields: [{ key: 'vendorName', section: 'vendor', label: 'Vendor name', type: 'text', settings: null, help: null, required: false, order: 10, pinned: false }],
    });
    http.expectOne('/api/v1/templates/t-vended/versions/2').flush({
      templateId: 't-vended', version: 2, createdAt: '2026-10-01T00:00:00Z', createdBy: 'System', sections: [],
      fields: [
        { key: 'vendorName', section: 'vendor', label: 'Vendor', type: 'text', settings: null, help: null, required: false, order: 10, pinned: false },
        { key: 'vendorStatusPage', section: 'vendor', label: 'Vendor status page', type: 'url', settings: null, help: null, required: false, order: 20, pinned: false },
      ],
    });
    await harness.fixture.whenStable();
    const page = harness.routeNativeElement!;

    expect(words(page.querySelector('[aria-labelledby="tu-notice-title"]'))).toBe(
      '1 2 Template version Vended System has a newer version Harbor HR uses version 1. Version 2 adds 1 field and changes 1. See what it changes on Harbor HR before you accept; no values are lost. Review template update',
    );
    expect(page.querySelector('[aria-labelledby="tu-notice-title"] a')!.getAttribute('href')).toBe(`/systems/${HARBOR_ID}/template-update`);
    expect(words(page.querySelectorAll('.plate__grid .cell')[2]!)).toBe('Template Vended System (v1) Version 2 is available');
  });

  it('says what moved after a template update, and offers to fill in the new fields', async () => {
    const upgraded = {
      templateName: 'Vended System', from: 1, to: 2, errors: {},
      moved: [{ key: 'licenseModel', where: 'License and contract', label: 'License model', value: 'Named users, annual subscription', why: 'Removed from the template.' }],
      empty: ['Vendor status page', 'License terms'],
    };
    TestBed.inject(Handover).give(HARBOR_ID, 'upgraded', upgraded);
    void TestBed.inject(Router).navigateByUrl(`/systems/${HARBOR_ID}`);
    (await vi.waitFor(() => http.expectOne(`/api/v1/systems/${HARBOR_ID}`))).flush(harbor({ templateVersion: 2, templateCurrentVersion: 2 }));
    http.match((r) => r.url.startsWith(`/api/v1/records/${HARBOR_ID}/`)).forEach((r) => r.flush([]));
    await harness.fixture.whenStable();
    const page = harness.routeNativeElement!;

    expect(words(page.querySelector('[aria-labelledby="done-title"]'))).toBe(
      '1 2 Updated Harbor HR now uses Vended System v2 One value moved to fields added to this record only, so nothing was lost: ' +
        'License and contract License model Named users, annual subscription · Removed from the template. Two new fields are empty: Vendor status page and License terms. ' +
        'Fill in the new fields Dismiss',
    );
    expect(document.activeElement?.id).toBe('done-title');

    [...page.querySelectorAll<HTMLButtonElement>('[aria-labelledby="done-title"] button')].find((b) => b.textContent?.trim() === 'Dismiss')!.click();
    await harness.fixture.whenStable();
    expect(page.querySelector('[aria-labelledby="done-title"]')).toBeNull();
  });

  it('archives the system with its components after naming them, and restores the same batch', async () => {
    const page = await open();
    const button = (name: string) => [...page.querySelectorAll<HTMLButtonElement>('button')].find((b) => b.textContent?.trim() === name)!;
    button('Archive system').click();
    await harness.fixture.whenStable();
    const dialog = page.querySelector('app-archive-dialog dialog')!;

    expect(dialog.hasAttribute('open')).toBe(true);
    expect(words(dialog.querySelector('#ar-lede'))).toBe('Harbor HR and its 1 component are archived together, as one batch. They stay readable, and restoring Harbor HR brings both back.');
    expect([...dialog.querySelectorAll('.manifest li')].map((li) => words(li))).toEqual([
      'A Harbor HR Vended System',
      'Payroll export feed Developed · holds svc_harbor_sftp Interface',
    ]);
    expect(words(dialog.querySelector('.callout'))).toBe(
      'Two items expire within 30 days and will get no reminders The certificate harbor.riverton.example expires Oct 15. The secret svc_harbor_sftp on Payroll export feed expires Oct 31.',
    );
    expect(document.activeElement?.textContent?.trim()).toBe('Cancel');

    button('Archive Harbor HR').click();
    const remove = await vi.waitFor(() => http.expectOne({ method: 'DELETE', url: `/api/v1/systems/${HARBOR_ID}` }));
    remove.flush(harbor({ isArchived: true, updatedBy: 'Marcus Lee', updatedAt: '2026-10-03T15:00:00Z' }));
    await vi.waitFor(() => expect(page.querySelector('.arch')).not.toBeNull());
    await harness.fixture.whenStable();

    expect(words(page.querySelector('.arch'))).toBe(
      'Archived This system is archived Marcus Lee archived Harbor HR and its 1 component on Oct 3, 2026. They read as before, but nothing on them can change until they are restored. ' +
        'They are left out of the Systems list unless “Show archived” is on, and out of expiry reminders. Restore',
    );
    expect(show).toHaveBeenCalledWith('Archived Harbor HR and its 1 component.');
    expect(document.activeElement?.id).toBe('arch-title');

    button('Restore').click();
    await harness.fixture.whenStable();
    expect(words(dialog.querySelector('#ar-lede'))).toBe('Restores Harbor HR and the 1 component archived with it.');
    expect(words(dialog.querySelector('.manifest__strip'))).toBe('Archived together on Oct 3, 2026 2 records');
    button('Restore Harbor HR').click();
    (await vi.waitFor(() => http.expectOne({ method: 'POST', url: `/api/v1/records/${HARBOR_ID}/restore` }))).flush(
      { title: 'A system named Harbor HR already exists.', status: 409 },
      { status: 409, statusText: 'Conflict' },
    );
    await vi.waitFor(() => expect(words(dialog.querySelector('.dlg-err'))).toBe('A system named Harbor HR already exists.'));
    expect(dialog.hasAttribute('open')).toBe(true);
  });

  it('offers Editors “Add link” and a way to remove each link, which ask first', async () => {
    const show2 = show;
    void harness.navigateByUrl(`/systems/${HARBOR_ID}`);
    await vi.waitFor(() => http.expectOne(`/api/v1/systems/${HARBOR_ID}`).flush(harbor()), { interval: 1 });
    http.expectOne(`/api/v1/records/${HARBOR_ID}/links?includeComponents=true`).flush(HARBOR_LINKS);
    http.match((r) => r.url.startsWith(`/api/v1/records/${HARBOR_ID}/`)).forEach((r) => r.flush([]));
    await harness.fixture.whenStable();
    const page = harness.routeNativeElement!;

    expect(words(page.querySelector('#sec-panel-links .rsec__end'))).toBe('2 links Add link');
    page.querySelector<HTMLButtonElement>('[aria-label="Remove link: depends on Riverton ERP"]')!.click();
    await harness.fixture.whenStable();
    const dialog = page.querySelector('app-remove-link-dialog dialog')!;
    expect(dialog.hasAttribute('open')).toBe(true);

    dialog.querySelector<HTMLButtonElement>('[type="submit"]')!.click();
    http.expectOne({ method: 'DELETE', url: '/api/v1/links/l1' }).flush(null, { status: 204, statusText: 'No Content' });
    await harness.fixture.whenStable();

    expect([...page.querySelectorAll('#sec-panel-links .rel > li')].map((li) => words(li))).toEqual(['Replaces C PeopleTrack Archived']);
    expect(show2).toHaveBeenCalledWith('Removed the link to Riverton ERP.');
    expect(document.activeElement?.id).toBe('h-panel-links');
  });

  it('offers Editors “Add knowledge entry”, and shows an entry once it is saved', async () => {
    const page = await open();
    expect(words(page.querySelector('#sec-panel-knowledge'))).toBe(
      '10 Common problems and solutions Add knowledge entry No problems recorded yet. When someone fixes something on Harbor HR, choose “Add knowledge entry” and write down the symptoms, the cause and the fix.',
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

    expect(words(page.querySelector('#sec-panel-links'))).toBe('08 Links Add link None yet No links yet. Add one to show what Harbor HR depends on, integrates with or replaces.');
  });

  it('keeps “Edit” from archived records', async () => {
    expect(editLink(await open(harbor({ isArchived: true })))).toBeUndefined();
  });

  it('keeps “Edit” from Readers', async () => {
    user.set({ id: 'u-2', userName: 'pr', displayName: 'Priya Raman', email: null, roles: ['Reader'] });
    expect(editLink(await open())).toBeUndefined();
  });

  it('offers “Export” to Readers too, which opens the export dialog for the record', async () => {
    user.set({ id: 'u-2', userName: 'pr', displayName: 'Priya Raman', email: null, roles: ['Reader'] });
    const page = await open();

    const exportButton = [...page.querySelectorAll<HTMLButtonElement>('.toolbar button')].find((b) => b.textContent?.trim() === 'Export')!;
    expect(exportButton.getAttribute('aria-haspopup')).toBe('dialog');
    exportButton.click();
    http.expectOne('/api/v1/settings/export-theme').flush({ organizationName: null, logo: null, accent: '#111B27', headingFont: 'Barlow Condensed', bodyFont: 'Public Sans', footerLine: null, paper: 'letter', version: 0 });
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

    markButton(page)!.click();
    await harness.fixture.whenStable();

    const dialog = page.querySelector('dialog')!;
    expect(dialog.hasAttribute('open')).toBe(true);
    expect(words(dialog.querySelector('.rv-facts'))).toBe('Reviewed Today, Oct 3, 2026 Next review due Jan 1, 2027');
    expect(document.activeElement).toBe(dialog.querySelector('textarea'));
  });

  it('records the review with its note, then shows the new dates in the header', async () => {
    const page = await open();
    markButton(page)!.click();
    await harness.fixture.whenStable();
    page.querySelector('textarea')!.value = '  Confirmed the schedule with Payroll. ';

    page.querySelector<HTMLButtonElement>('dialog [type="submit"]')!.click();
    const request = http.expectOne({ method: 'POST', url: `/api/v1/records/${HARBOR_ID}/reviews` });
    expect(request.request.body).toEqual({ note: 'Confirmed the schedule with Payroll.' });
    request.flush({
      review: { id: 'rv-1', recordId: HARBOR_ID, reviewedAt: '2026-10-03T12:00:00Z', reviewedBy: 'Marcus Lee', note: 'Confirmed the schedule with Payroll.' },
      lastReviewedAt: '2026-10-03T12:00:00Z',
      nextReviewDue: '2027-01-01',
    });
    await harness.fixture.whenStable();

    expect(page.querySelector('dialog')!.hasAttribute('open')).toBe(false);
    const cells = [...page.querySelectorAll('.plate__grid .cell')].map((cell) => words(cell));
    expect(cells).toContain('Last reviewed Oct 3, 2026 today by Marcus Lee');
    expect(cells).toContain('Next review due Jan 1, 2027 In 90 days · class A, every 90 days');
    expect(markButton(page)?.disabled).toBe(true);
    expect(markButton(page)?.textContent?.trim()).toBe('Reviewed today');
    expect(show).toHaveBeenCalledWith('Marked reviewed. Next review due Jan 1, 2027.');
    expect(document.activeElement?.id).toBe('rec-title');
  });

  it('says why a review was refused and keeps the dialog open', async () => {
    const page = await open();
    markButton(page)!.click();
    await harness.fixture.whenStable();

    page.querySelector<HTMLButtonElement>('dialog [type="submit"]')!.click();
    http.expectOne({ method: 'POST' }).flush({ title: 'This record is archived. Restore it before reviewing it.' }, { status: 409, statusText: 'Conflict' });
    await harness.fixture.whenStable();

    expect(page.querySelector('dialog [role="alert"]')?.textContent?.trim()).toBe('This record is archived. Restore it before reviewing it.');
    expect(page.querySelector('dialog')!.hasAttribute('open')).toBe(true);
  });
});

describe('RecordPage: database platforms', () => {
  const user = signal<MeResponse | null>({ id: 'u-1', userName: 'mlee', displayName: 'Marcus Lee', email: null, roles: ['Reader', 'Editor'] });
  let http: HttpTestingController;
  let harness: RouterTestingHarness;

  beforeEach(async () => {
    supportDialogs();
    TestBed.configureTestingModule({ providers: [...recordPageProviders, { provide: AuthService, useValue: { user } }] });
    http = TestBed.inject(HttpTestingController);
    harness = await RouterTestingHarness.create();
  });

  afterEach(() => http.verify());

  async function openServer(): Promise<HTMLElement> {
    void harness.navigateByUrl(`/systems/${SQL_ID}`);
    await vi.waitFor(() => http.expectOne(`/api/v1/systems/${SQL_ID}`).flush(sqlclus01()), { interval: 1 });
    await vi.waitFor(() => http.expectOne(`/api/v1/records/${SQL_ID}/links?includeComponents=true`).flush(PAYROLL_DB_LINKS));
    await vi.waitFor(() => http.expectOne(`/api/v1/components/${PAYROLL_DB_ID}`).flush(payrollDb()));
    http.match((r) => r.url.startsWith(`/api/v1/records/${SQL_ID}/`)).forEach((r) => r.flush([]));
    await harness.fixture.whenStable();
    return harness.routeNativeElement!;
  }

  it('shows a database server’s databases after its servers, each with the systems that need it', async () => {
    const page = await openServer();

    expect([...page.querySelectorAll('.rsec__title')].map((h) => h.textContent?.trim())).toEqual(['Overview', 'Database server', 'Environments', 'Databases', 'Support contacts', 'Links', 'Attachments', 'Common problems and solutions']);
    expect([...page.querySelectorAll('.rsec__no')].map((n) => n.textContent)).toEqual(['01', '02', '03', '04', '05', '06', '07', '08']);
    expect(words(page.querySelector('#sec-panel-databases .rsec__end'))).toBe('1 database · required by 1 system Add database');
    expect(words(page.querySelector('.dbs > li'))).toBe('DB Payroll database HarborPayroll MSSQLSERVER Data owner: Priya Raman Pay runs for Harbor HR. Required by A Harbor HR INT Payroll export feed · Harbor HR');
    expect(page.querySelector('.dbs a')?.getAttribute('href')).toBe(`/components/${PAYROLL_DB_ID}`);
    expect([...page.querySelectorAll('.secnav a')].map((a) => words(a))).toContain('Databases 1');
  });

  it('says on its plate and on call how many databases it has, who needs them and where to connect', async () => {
    const page = await openServer();

    expect(words([...page.querySelectorAll('.plate__grid .cell')].find((c) => c.textContent?.includes('Databases')))).toBe('Databases 1 database Required by 1 system');
    const sections = [...page.querySelectorAll('.oncall__sec')].map((s) => words(s));
    expect(sections[0]).toBe('Connect to sqlclus01.corp.riverton.example Generic host name. Instance MSSQLSERVER on port 1433.');
    expect(sections).toContain('Systems that need it A Harbor HR through the Payroll database');
    expect(sections.find((s) => s.startsWith('Watch'))).toBe('Watch Nothing expires within 30 days. Next: sqlclus01.corp.riverton.example on Nov 20.');
  });

  it('opens “Add component” with the Database template chosen from “Add database”', async () => {
    const page = await openServer();

    page.querySelector<HTMLButtonElement>('#sec-panel-databases .rsec__end button')!.click();
    await harness.fixture.whenStable();

    expect(page.querySelector('app-create-dialog dialog')?.hasAttribute('open')).toBe(true);
    http.match((r) => r.url === '/api/v1/templates').forEach((r) => r.flush([]));
  });

  it('says on a database’s page who needs it, where to connect and how to restore it', async () => {
    void harness.navigateByUrl(`/components/${PAYROLL_DB_ID}`);
    await vi.waitFor(() => http.expectOne(`/api/v1/components/${PAYROLL_DB_ID}`).flush(payrollDb()), { interval: 1 });
    await vi.waitFor(() => http.expectOne(`/api/v1/systems/${SQL_ID}`).flush(sqlclus01()));
    http.expectOne(`/api/v1/records/${PAYROLL_DB_ID}/links`).flush(PAYROLL_DB_LINKS);
    http.match((r) => r.url.startsWith(`/api/v1/records/${PAYROLL_DB_ID}/`)).forEach((r) => r.flush([]));
    await harness.fixture.whenStable();
    const page = harness.routeNativeElement!;

    const cells = [...page.querySelectorAll('.plate__grid .cell')].map((cell) => words(cell));
    expect(cells.slice(0, 2)).toEqual(['Database name HarborPayroll Instance MSSQLSERVER, port 1433', 'Data owner Priya Raman Payroll lead · x4471']);
    expect(cells).toContain('Required by Harbor HR and its Payroll export feed');
    const sections = [...page.querySelectorAll('.oncall__sec')].map((s) => words(s));
    expect(sections[0]).toBe('Connect to sqlclus01.corp.riverton.example Generic host name of SQLCLUS01. Database HarborPayroll, instance MSSQLSERVER, port 1433.');
    expect(sections).toContain('Required by A Harbor HR and its Payroll export feed');
    expect(sections).toContain('Restore Restore procedure · 2 steps.');
    expect(page.querySelector('#sec-restore .prose .rte')?.innerHTML).toBe('<ol><li>Tell Payroll.</li><li>Restore.</li></ol>');
  });
});

describe('RecordPage: reminders', () => {
  const user = signal<MeResponse | null>({ id: 'u-1', userName: 'mlee', displayName: 'Marcus Lee', email: null, roles: ['Reader', 'Editor'] });
  const show = vi.fn();
  let http: HttpTestingController;
  let harness: RouterTestingHarness;

  beforeEach(async () => {
    supportDialogs();
    show.mockClear();
    user.set({ id: 'u-1', userName: 'mlee', displayName: 'Marcus Lee', email: null, roles: ['Reader', 'Editor'] });
    TestBed.configureTestingModule({ providers: [...recordPageProviders, { provide: AuthService, useValue: { user } }, { provide: ToastService, useValue: { show } }] });
    http = TestBed.inject(HttpTestingController);
    harness = await RouterTestingHarness.create();
  });

  afterEach(() => http.verify());

  async function open(url = `/systems/${HARBOR_ID}`, reminders: RecordReminders = harborReminders(), system: RecordResponse = harbor()): Promise<HTMLElement> {
    void harness.navigateByUrl(url);
    await vi.waitFor(() => http.expectOne(`/api/v1/systems/${HARBOR_ID}`).flush(system), { interval: 1 });
    http.expectOne(`/api/v1/records/${HARBOR_ID}/reminders`).flush(reminders);
    http.match((r) => r.url.startsWith(`/api/v1/records/${HARBOR_ID}/`)).forEach((r) => r.flush([]));
    await harness.fixture.whenStable();
    return harness.routeNativeElement!;
  }

  it('lists its reminders last: who gets them, each with its ladder and history, and its components’', async () => {
    const page = await open();
    const section = page.querySelector<HTMLElement>('#sec-panel-reminders')!;

    expect(words(section.querySelector('.rsec__head'))).toBe('11 Reminders 1 open 1 closed');
    expect(words(section.querySelector('.rsec__intro'))).toBe(
      'Emailed each morning at 07:00 to the owner and the internal support contacts with an email: Dana Whitfield, HRIS Team, Priya Raman and Marcus Lee. Northwind Support Desk is an external contact and never gets them.',
    );
    const threads = [...section.querySelectorAll('app-reminder-thread')];
    expect(threads.map((t) => words(t.querySelector('.rthread__title')))).toEqual([
      'Certificate harbor.riverton.example (TLS) Open 30-day window',
      'Secret Northwind API client secret Closed renewed Sep 22',
    ]);
    expect(words(threads[0]!.querySelector('.rthread__sub'))).toBe('Expires Oct 15, 2026, in 12 days');
    expect(threads[0]!.querySelectorAll('.ladder__stop')).toHaveLength(4);
    expect([...threads[0]!.querySelectorAll('.rlog .ev')].map((e) => words(e))).toEqual(['Sent · 90 days', 'Sent · 30 days', 'Sent again', 'Next · 7 days']);
    expect(words(threads[1]!.querySelector('.rthread__sub'))).toBe('It was due to expire Oct 31, 2026. It now expires Feb 14, 2027.');
    expect(threads[1]!.querySelector('.ladder')).toBeNull();
    expect(words(section.querySelector('.rsec__intro--foot'))).toBe('Components keep their own reminders. Payroll export feed has 1 open.');
  });

  it('acknowledges from its section, and reads its reminders again', async () => {
    const page = await open();
    page.querySelector<HTMLButtonElement>('#sec-panel-reminders .rthread__act button')!.click();
    http.expectOne(`/api/v1/records/${HARBOR_ID}/reminders`).flush(harborReminders());
    await harness.fixture.whenStable();
    const dialog = page.querySelector('app-acknowledge-dialog dialog')!;
    expect(dialog.hasAttribute('open')).toBe(true);

    const note = dialog.querySelector<HTMLTextAreaElement>('#ack-note')!;
    note.value = 'Renewal requested.';
    note.dispatchEvent(new Event('input'));
    dialog.querySelector('form')!.dispatchEvent(new Event('submit'));
    http.expectOne({ method: 'POST', url: '/api/v1/reminders/acknowledge' }).flush(harborTls({ state: 'acknowledged' }));
    await vi.waitFor(() => http.expectOne(`/api/v1/records/${HARBOR_ID}/reminders`).flush(harborReminders({ items: [harborTls({ state: 'acknowledged' })] })));
    await harness.fixture.whenStable();

    expect(words(page.querySelector('.plate__foot a.stag'))).toBe('Reminder acknowledged cert · 12 d');
    expect(page.querySelector('.plate__foot a.stag')!.getAttribute('aria-label')).toBe('Reminder acknowledged, cert · 12 d');
  });

  it('opens Acknowledge from an email’s link for an Editor, and drops the link from the address', async () => {
    const page = await open(`/systems/${HARBOR_ID}?acknowledge=${TLS_REMINDER}`);
    await vi.waitFor(() => http.expectOne(`/api/v1/records/${HARBOR_ID}/reminders`).flush(harborReminders()));
    await harness.fixture.whenStable();

    expect(words(page.querySelector('.notice'))).toBe(
      'From email Opened from a reminder email The dialog is open for the certificate the email named. Close it to read Harbor HR first; Acknowledge stays in the Reminders section below.',
    );
    expect(page.querySelector('app-acknowledge-dialog dialog')?.hasAttribute('open')).toBe(true);
    expect(TestBed.inject(Router).url).toBe(`/systems/${HARBOR_ID}`);
  });

  it('says who already acknowledged a reminder an email’s link names', async () => {
    const acknowledged = harborTls({ state: 'acknowledged', events: [acknowledgedEvent('2026-09-30T14:12:00Z', 'Dana Whitfield', 'PKI request RITM0041877 is in.', '2026-10-08', 30)] });
    const page = await open(`/systems/${HARBOR_ID}?acknowledge=${TLS_REMINDER}`, harborReminders({ items: [acknowledged] }));

    const at = new Intl.DateTimeFormat('en-US', { hour: '2-digit', minute: '2-digit', hourCycle: 'h23' }).format(new Date('2026-09-30T14:12:00Z'));
    expect(words(page.querySelector('.notice'))).toBe(
      `Done Dana Whitfield already acknowledged this on Sep 30 at ${at} “PKI request RITM0041877 is in.” It stays quiet until the 7-day reminder on Oct 8. Nothing more to do unless the plan changes. See its reminders`,
    );
    expect(page.querySelector('app-acknowledge-dialog dialog')?.hasAttribute('open')).toBe(false);
  });

  it('says an archived record’s reminders close at the next run, rather than opening the dialog', async () => {
    const page = await open(`/systems/${HARBOR_ID}?acknowledge=${TLS_REMINDER}`, harborReminders(), harbor({ isArchived: true }));

    expect(words(page.querySelector('.notice .notice__txt'))).toBe('Harbor HR is archived Its reminders close at the next run. Restore it to acknowledge them.');
    expect(page.querySelector('app-acknowledge-dialog dialog')?.hasAttribute('open')).toBe(false);
  });

  it('tells a Reader that only Editors acknowledge', async () => {
    user.set({ id: 'u-2', userName: 'pr', displayName: 'Priya Raman', email: null, roles: ['Reader'] });
    const page = await open(`/systems/${HARBOR_ID}?acknowledge=${TLS_REMINDER}`);

    expect(words(page.querySelector('.notice .notice__txt'))).toBe(
      'Only Editors can acknowledge reminders You can read Harbor HR and its reminders. To record what was done, ask Dana Whitfield, the owner, or an Editor to acknowledge it.',
    );
    expect(page.querySelector('#sec-panel-reminders .rthread__act')).toBeNull();
  });
});
