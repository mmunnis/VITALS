import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import type { MeResponse, SystemListItem } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { Downloads, type ExportedFile } from '../records/export.service';
import { CLOCK, formatTime } from '../shared/dates';
import { ToastService } from '../shared/toast.service';
import { supportDialogs, words } from '../testing';
import { BulkExportDialog, type ChosenSystem } from './bulk-export-dialog';
import { BULK_POLL_MS, type BulkExport, BulkExports } from './bulk-export.service';
import { READY, WAITING, bulkJob } from './testing';

const named = (name: string) => ({ id: `id-${name}`, name }) as SystemListItem;
const chosen = (name: string, classCode = 'A', isArchived = false): ChosenSystem => ({ id: `id-${name}`, name, classCode, isArchived });
const THREE = [chosen('Harbor HR'), chosen('Keystone Access'), chosen('PeopleTrack', 'C', true)];

describe('the bulk export dialog', () => {
  let http: HttpTestingController;
  const toasts: string[] = [];
  const saved: ExportedFile[] = [];

  beforeEach(() => {
    supportDialogs();
    toasts.length = 0;
    saved.length = 0;
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: CLOCK, useValue: () => new Date('2026-10-03T14:32:00Z') },
        // The tests answer each request themselves: a job under way isn't asked after again during a test.
        { provide: BULK_POLL_MS, useValue: 60_000 },
        { provide: AuthService, useValue: { user: signal<MeResponse | null>({ id: 'u-1', userName: 'mlee', displayName: 'Marcus Lee', email: null, roles: ['Reader'] }) } },
        { provide: ToastService, useValue: { show: (text: string) => toasts.push(text) } },
        { provide: Downloads, useValue: { save: (file: ExportedFile) => saved.push(file) } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  /** Opens the dialog for the selected systems, on the person's newest job (or none). */
  async function openChosen(systems: readonly ChosenSystem[] = THREE, job: BulkExport | null = null) {
    const fixture = TestBed.createComponent(BulkExportDialog);
    fixture.detectChanges();
    const opened = fixture.componentInstance.open(systems);
    http.expectOne('/api/v1/exports/bulk/latest').flush({ job });
    await opened;
    await fixture.whenStable();
    return { fixture, page: fixture.nativeElement as HTMLElement };
  }

  /** Opens "Export all systems" (Administrators), with 12 active systems and PeopleTrack archived. */
  async function openEvery(job: BulkExport | null = null) {
    const fixture = TestBed.createComponent(BulkExportDialog);
    fixture.detectChanges();
    const opened = fixture.componentInstance.open(null);
    http.expectOne((r) => r.url === '/api/v1/systems' && !r.params.has('archived')).flush({ items: [named('311 Request Hub'), named('Building Permits')], total: 12, page: 1, pageSize: 2 });
    http.expectOne((r) => r.url === '/api/v1/systems' && r.params.get('archived') === 'true').flush({ items: [named('PeopleTrack')], total: 1, page: 1, pageSize: 3 });
    http.expectOne('/api/v1/exports/bulk/latest').flush({ job });
    await opened;
    await fixture.whenStable();
    return { fixture, page: fixture.nativeElement as HTMLElement };
  }

  const lines = (page: HTMLElement) => [...page.querySelectorAll('.xline')].map((line) => words(line));
  const button = (page: HTMLElement, name: string) => [...page.querySelectorAll<HTMLButtonElement>('.modal__foot button, .notice__act button')].find((b) => words(b) === name);
  const adopt = (job: BulkExport) => TestBed.inject(BulkExports)['adopt'](job);

  it('opens for the selected systems, lists them, and says what the .zip will hold', async () => {
    const { fixture, page } = await openChosen();

    expect(page.querySelector('dialog')?.open).toBe(true);
    expect(words(page.querySelector('#bk-title'))).toBe('Export 3 systems');
    expect(words(page.querySelector('.chosen__strip'))).toBe('Your selection 3 systems');
    expect([...page.querySelectorAll('.chosen__list li')].map((li) => words(li))).toEqual(['A Harbor HR , class A', 'A Keystone Access , class A', 'C PeopleTrack Archived']);
    expect(page.querySelector('.chosen__scroll')?.hasAttribute('tabindex')).toBe(false);
    expect(page.querySelector('#bk-arch-n')).toBeNull();
    expect(document.activeElement).toBe(page.querySelector('input[name="bfmt"][value="html"]'));
    expect(lines(page)).toEqual([
      '3 system files Harbor-HR.html, Keystone-Access.html and PeopleTrack.html, each with its components and knowledge entries',
      'vitals-export.json These 3 systems in the vitals.export/v1 envelope, ready to import later',
      'README.txt The systems you selected, when it was made and by whom',
      'Archived systems PeopleTrack, marked “Archived” in its title block',
      'Attachments, sensitive fields , left out Left out of bulk exports',
    ]);

    page.querySelector<HTMLInputElement>('input[name="bfmt"][value="pdf"]')!.click();
    await fixture.whenStable();
    expect(lines(page)[0]).toBe('3 system files Harbor-HR.pdf, Keystone-Access.pdf and PeopleTrack.pdf, each with its components and knowledge entries');
    expect(words(button(page, 'Start export'))).toBe('Start export');
  });

  it('lets a long selection scroll, and reaches it from the keyboard', async () => {
    const many = Array.from({ length: 11 }, (_, i) => chosen(`System ${i + 1}`));
    const { page } = await openChosen(many);

    const list = page.querySelector('.chosen__scroll')!;
    expect([list.getAttribute('tabindex'), list.getAttribute('role'), list.getAttribute('aria-label')]).toEqual(['0', 'region', 'The 11 selected systems']);
    expect(lines(page)[0]).toBe('11 system files System-1.html, System-2.html and 9 more, each with its components and knowledge entries');
  });

  it('asks for them, then shows the export waiting its place in line, and can be closed', async () => {
    const { fixture, page } = await openChosen();
    page.querySelector<HTMLInputElement>('input[name="bfmt"][value="docx"]')!.click();

    button(page, 'Start export')!.click();
    const start = http.expectOne({ method: 'POST', url: '/api/v1/exports/bulk' });
    expect(start.request.body).toEqual({ format: 'docx', systemIds: ['id-Harbor HR', 'id-Keystone Access', 'id-PeopleTrack'] });
    start.flush(bulkJob(WAITING));
    await fixture.whenStable();

    expect(words(page.querySelector('.job__strip'))).toBe(`Bulk export · Word · 3 systems Asked for at ${formatTime(new Date('2026-10-03T14:32:00Z'))}`);
    expect(page.querySelector('.job__n')?.textContent).toBe('3rd in line');
    expect(words(page.querySelector('.job__count .job__now'))).toBe('Waiting for 2 exports ahead of yours');
    expect([...page.querySelectorAll('.queue li:not([aria-hidden])')].map((li) => words(li))).toEqual(['Running', 'Waiting', 'Yours']);
    const meter = page.querySelector('[role="progressbar"]')!;
    expect([meter.getAttribute('aria-valuenow'), meter.getAttribute('aria-valuemax'), meter.getAttribute('aria-valuetext')]).toEqual(['0', '3', 'Waiting, 3rd in line']);
    expect(meter.classList.contains('is-waiting')).toBe(true);
    expect(meter.querySelectorAll('i.on')).toHaveLength(0);
    expect(words(page.querySelector('.job__note'))).toBe('You can close this window. Your export keeps its place in line, and the Systems list shows when it’s ready.');
    expect(page.querySelector('button[type="submit"]')).toBeNull();
    expect(document.activeElement).toBe(button(page, 'Close'));

    adopt(bulkJob({ ...WAITING, state: 'running', placeInLine: null, total: 3, done: 1, current: 'Keystone Access' }));
    await fixture.whenStable();
    expect(words(page.querySelector('.job__count'))).toBe('1 of 3 Now: Keystone Access');
    expect(page.querySelector('[role="progressbar"]')!.getAttribute('aria-valuetext')).toBe('1 of 3 systems');

    button(page, 'Close')!.click();
    expect(page.querySelector('dialog')?.open).toBe(false);
  });

  it('draws the line with how many more wait when it is long, and “next” when nothing is ahead', async () => {
    const { fixture, page } = await openChosen();
    TestBed.inject(BulkExports)['adopt'](bulkJob({ ...WAITING, placeInLine: 7 }));
    fixture.componentInstance['following'].set(true);
    await fixture.whenStable();

    expect([...page.querySelectorAll('.queue li:not([aria-hidden])')].map((li) => words(li))).toEqual(['Running', 'Waiting', 'Waiting', 'Waiting', '+2 More waiting', 'Yours']);

    adopt(bulkJob({ ...WAITING, placeInLine: 1 }));
    await fixture.whenStable();
    expect(page.querySelector('.job__n')?.textContent).toBe('1st in line');
    expect(words(page.querySelector('.job__count .job__now'))).toBe('Waiting to start: it’s next');
    expect([...page.querySelectorAll('.queue li:not([aria-hidden])')].map((li) => words(li))).toEqual(['Yours']);
  });

  it('says so when the person already has one under way, and shows it', async () => {
    const { fixture, page } = await openChosen(THREE, bulkJob({ ...WAITING, state: 'running', placeInLine: null, chosenCount: 11, total: 11, done: 4, current: 'Keystone Access' }));

    expect(words(page.querySelector('.notice--new'))).toBe(
      'Running You already have a bulk export running. Your export of 11 systems is at 4 of 11. Each person has one bulk export at a time: export these 3 systems once it has finished. Show its progress',
    );
    expect(page.querySelector<HTMLFieldSetElement>('fieldset.fmtpick')!.disabled).toBe(true);
    expect(page.querySelector('button[type="submit"]')).toBeNull();
    expect(document.activeElement).toBe(button(page, 'Show its progress'));

    button(page, 'Show its progress')!.click();
    await fixture.whenStable();

    expect(words(page.querySelector('#bk-title'))).toBe('Export 11 systems');
    expect(words(page.querySelector('.job__count'))).toBe('4 of 11 Now: Keystone Access');
    expect(document.activeElement).toBe(button(page, 'Close'));
  });

  it('says so when theirs started in between, as the request is refused', async () => {
    const { fixture, page } = await openChosen();

    button(page, 'Start export')!.click();
    http.expectOne({ method: 'POST', url: '/api/v1/exports/bulk' }).flush({ title: 'You already have a bulk export waiting or running.' }, { status: 409, statusText: 'Conflict' });
    await vi.waitFor(() => http.expectOne('/api/v1/exports/bulk/latest').flush({ job: bulkJob({ ...WAITING, placeInLine: 2 }) }));
    await vi.waitFor(() => expect(page.querySelector('.notice--new')).not.toBeNull());
    await fixture.whenStable();

    expect(words(page.querySelector('.notice--new h3'))).toBe('You already have a bulk export waiting.');
    expect(words(page.querySelector('.notice--new p'))).toBe('Your export of 3 systems is waiting, 2nd in line. Each person has one bulk export at a time: export these 3 systems once it has finished.');
    expect(document.activeElement?.id).toBe('bk-n');
  });

  it('opens on every system for an Administrator, with the archived ones on or off', async () => {
    const { fixture, page } = await openEvery();

    expect(words(page.querySelector('#bk-title'))).toBe('Export all systems');
    expect(page.querySelector('.chosen')).toBeNull();
    expect(words(page.querySelector('#bk-arch-d'))).toBe('1 archived: PeopleTrack');
    expect(words(page.querySelector('.incl.is-fixed'))).toBe('Attachments and sensitive fields Always left out of a bulk export. Export a system on its own to include them.');
    expect(words(page.querySelector('.xlabel__file'))).toBe('zip vitals-export-2026-10-03.zip Kept for a day, or until it’s downloaded');
    expect(lines(page)).toEqual([
      '12 system files 311-Request-Hub.html, Building-Permits.html and the rest, each with its components and knowledge entries',
      'vitals-export.json Every record in the vitals.export/v1 envelope, ready to import later',
      'README.txt What’s inside, when it was made and by whom',
      'Archived systems , left out Left out (1)',
      'Attachments, sensitive fields , left out Left out of bulk exports',
    ]);

    page.querySelector<HTMLInputElement>('input[name="bfmt"][value="pdf"]')!.click();
    page.querySelector<HTMLButtonElement>('#bk-arch-n')!.previousElementSibling!.dispatchEvent(new Event('click'));
    await fixture.whenStable();
    expect(page.querySelector('[role="switch"]')?.getAttribute('aria-checked')).toBe('true');
    expect(lines(page)[0]).toBe('13 system files 311-Request-Hub.pdf, Building-Permits.pdf and the rest, each with its components and knowledge entries');
    expect(lines(page)[3]).toBe('Archived systems PeopleTrack, marked “Archived” in its title block');

    button(page, 'Start export')!.click();
    const start = http.expectOne({ method: 'POST', url: '/api/v1/exports/bulk' });
    expect(start.request.body).toEqual({ format: 'pdf', includeArchived: true });
    start.flush(bulkJob({ format: 'pdf', includeArchived: true, total: 13, done: 0, current: null }));
    await fixture.whenStable();
    expect(words(page.querySelector('.job__strip'))).toBe(`Bulk export · PDF · every system Started ${formatTime(new Date('2026-10-03T14:32:00Z'))}`);
    expect(words(page.querySelector('.jobmeter__k'))).toBe('Every system 13 in all');
  });

  it('opens an Administrator’s every-system dialog on their export when it is under way, a tick a system', async () => {
    const { page } = await openEvery(bulkJob());

    expect(words(page.querySelector('.job__count'))).toBe('7 of 12 Now: Keystone Access');
    const meter = page.querySelector('[role="progressbar"]')!;
    expect(meter.querySelectorAll('i')).toHaveLength(12);
    expect(meter.querySelectorAll('i.on')).toHaveLength(7);
    expect(meter.querySelectorAll('i.now')).toHaveLength(1);
    expect(document.activeElement).toBe(button(page, 'Close'));
  });

  it('shares the ticks out over a long list of systems', async () => {
    const { page } = await openEvery(bulkJob({ total: 300, done: 150 }));

    const meter = page.querySelector('[role="progressbar"]')!;
    expect(meter.querySelectorAll('i')).toHaveLength(48);
    expect(meter.querySelectorAll('i.on')).toHaveLength(24);
  });

  it('shows the finished file, and downloads it once', async () => {
    const fixture = TestBed.createComponent(BulkExportDialog);
    fixture.detectChanges();
    const opened = fixture.componentInstance.openJob();
    http.expectOne('/api/v1/exports/bulk/latest').flush({ job: bulkJob({ ...READY, chosenCount: 12, notExported: ['Grants Tracker'] }) });
    await opened;
    await fixture.whenStable();
    const page = fixture.nativeElement as HTMLElement;

    expect(words(page.querySelector('#bk-title'))).toBe('Export 12 systems');
    expect(words(page.querySelector('.notice--go'))).toBe(
      `Ready vitals-export-2026-10-03.zip is ready · 18.4 MB Kept until you download it, or until Oct 4 at ${formatTime(new Date('2026-10-04T14:35:00Z'))}, whichever comes first. Only you can download it. 1 system you chose was deleted from VITALS before it could be exported; the README names it.`,
    );
    expect(words(page.querySelector('.job__now'))).toBe(`Finished at ${formatTime(new Date('2026-10-03T14:35:00Z'))}, in 3 minutes`);
    expect(page.querySelector('.jobmeter')?.classList.contains('is-done')).toBe(true);
    expect([...page.querySelectorAll('.zip li')].map((li) => words(li))).toEqual(['html 12 system files HTML', 'json vitals-export.json 2.1 MB', 'txt README.txt 1 KB']);
    expect(document.activeElement).toBe(button(page, 'Download .zip'));

    button(page, 'Download .zip')!.click();
    http.expectOne('/api/v1/exports/bulk/job-1/file').flush(new Blob(['zip']), { headers: { 'Content-Disposition': "attachment; filename*=UTF-8''vitals-export-2026-10-03.zip" } });
    await vi.waitFor(() => http.expectOne('/api/v1/exports/bulk/latest').flush({ job: bulkJob({ ...READY, state: 'removed', removedBecause: 'downloaded' }) }));
    await vi.waitFor(() => expect(page.querySelector('dialog')?.open).toBe(false));
    await fixture.whenStable();

    expect(saved.map((f) => f.fileName)).toEqual(['vitals-export-2026-10-03.zip']);
    expect(toasts).toEqual(['Downloaded vitals-export-2026-10-03.zip. The file is removed from the server.']);
  });

  it('warns that a new export replaces a file still waiting to be downloaded', async () => {
    const { page } = await openChosen(THREE, bulkJob(READY));

    expect(words(page.querySelector('.xlabel__foot'))).toBe(
      'Bulk exports run one at a time, in turn. You can close this window while yours waits or runs. Starting this one removes your last one’s file, which you haven’t downloaded.',
    );
    expect(button(page, 'Start export')).toBeDefined();
  });

  it.each([
    [{ failedBecause: 'system', current: 'Grants Tracker' }, 'Your bulk export stopped at Grants Tracker.'],
    [{ failedBecause: 'storage', current: null }, 'Your bulk export stopped: its .zip couldn’t be written.'],
    [{ failedBecause: 'size', current: 'Keystone Access' }, 'Your bulk export stopped at Keystone Access: its .zip grew too large.'],
    [{ failedBecause: 'start', current: null }, 'Your bulk export stopped before its first system.'],
  ] as const)('says why it stopped (%j), moves the focus there, and offers to start again', async (failure, title) => {
    const { fixture, page } = await openChosen();
    button(page, 'Start export')!.click();
    http.expectOne({ method: 'POST', url: '/api/v1/exports/bulk' }).flush(bulkJob({ ...WAITING, state: 'running', placeInLine: null, total: 3, done: 1 }));
    await fixture.whenStable();

    adopt(bulkJob({ ...WAITING, state: 'failed', placeInLine: null, ...failure }));
    await fixture.whenStable();

    expect(words(page.querySelector('.notice--err h3'))).toBe(title);
    expect(document.activeElement?.id).toBe('bk-n');
    expect(page.querySelector('input[name="bfmt"]')).not.toBeNull();
    expect(button(page, 'Start again')).toBeDefined();
  });

  it('says the last one was removed a day after it was made', async () => {
    const { fixture, page } = await openEvery(bulkJob(READY));

    adopt(bulkJob({ ...READY, state: 'removed', removedBecause: 'expired' }));
    await fixture.whenStable();

    expect(words(page.querySelector('.notice--new'))).toBe(
      `Removed Your last bulk export is no longer available. It was made on Oct 3 at ${formatTime(new Date('2026-10-03T14:35:00Z'))} and removed a day later, as every bulk export is. Start a new one; it takes a few minutes.`,
    );
    expect(button(page, 'Start a new export')).toBeDefined();
  });

  it('opened on a job that stops meanwhile, says so without offering to start again', async () => {
    const fixture = TestBed.createComponent(BulkExportDialog);
    fixture.detectChanges();
    const opened = fixture.componentInstance.openJob();
    http.expectOne('/api/v1/exports/bulk/latest').flush({ job: bulkJob({ ...WAITING, state: 'running', placeInLine: null, total: 3, done: 2 }) });
    await opened;
    await fixture.whenStable();
    const page = fixture.nativeElement as HTMLElement;

    adopt(bulkJob({ ...WAITING, state: 'failed', placeInLine: null, failedBecause: 'storage' }));
    await fixture.whenStable();

    expect(words(page.querySelector('.notice--err h3'))).toBe('Your bulk export stopped: its .zip couldn’t be written.');
    expect(page.querySelector('.xgrid')).toBeNull();
    expect(page.querySelector('button[type="submit"]')).toBeNull();
  });

  it('leaves the focus where the person put it while the newest job is read', async () => {
    const fixture = TestBed.createComponent(BulkExportDialog);
    fixture.detectChanges();
    const opened = fixture.componentInstance.open(THREE);
    await fixture.whenStable();
    const page = fixture.nativeElement as HTMLElement;
    page.querySelector<HTMLInputElement>('input[name="bfmt"][value="json"]')!.focus();

    http.expectOne('/api/v1/exports/bulk/latest').flush({ job: null });
    await opened;
    await fixture.whenStable();

    expect(document.activeElement).toBe(page.querySelector('input[name="bfmt"][value="json"]'));
  });

  it.each([
    [{ title: 'Server error' }, 500, 'The server had a problem (error 500). Try again in a moment.'],
    [{ title: 'Too many bulk exports are waiting. Try again in a few minutes.' }, 503, 'Too many bulk exports are waiting. Try again in a few minutes.'],
    [
      { title: 'One or more validation errors occurred.', errors: { systemIds: ['1 of these isn’t a system in VITALS: deleted since it was chosen, or not a system. Choose the systems again.'] } },
      400,
      '1 of these isn’t a system in VITALS: deleted since it was chosen, or not a system. Choose the systems again.',
    ],
  ])('says when it didn’t start (%j, %i)', async (problem, status, detail) => {
    const { fixture, page } = await openChosen();

    button(page, 'Start export')!.click();
    http.expectOne({ method: 'POST', url: '/api/v1/exports/bulk' }).flush(problem, { status, statusText: 'Refused' });
    await vi.waitFor(() => expect(page.querySelector('.notice--err')).not.toBeNull());
    await fixture.whenStable();

    expect(words(page.querySelector('.notice--err'))).toBe(`Not done The bulk export didn’t start. ${detail}`);
    expect(document.activeElement?.id).toBe('bk-n');
  });
});
