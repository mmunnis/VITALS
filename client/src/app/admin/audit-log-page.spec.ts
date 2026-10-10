import { HttpHeaders, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, type TestRequest, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import type { AuditRetention, AuditSaves } from '../api/types';
import { ACCOUNTS as AUDIT_ACCOUNTS, DANA, NOW, RECORDS, at, event, harborChange, save } from '../audit/testing';
import { CLOCK } from '../shared/dates';
import { LookupsService } from '../shared/lookups.service';
import { ToastService } from '../shared/toast.service';
import { words } from '../testing';
import { AuditLogPage } from './audit-log-page';
import { ACCOUNTS, userList } from './testing';

/** The Audit log's first page, as the sample tells it: a sign-in, then Harbor HR's six-field change. */
function saves(overrides: Partial<AuditSaves> = {}): AuditSaves {
  return {
    saves: [
      harborChange(),
      save(at(10, 10, 8, 12, 47), [event({ entityType: 'User', entityId: DANA, recordId: null, area: 'signIn', action: 'signIn', what: 'Dana Whitfield', changes: { with: 'microsoft', email: 'dana.whitfield@riverton.example', ip: '10.20.31.144' } })], DANA),
    ],
    matching: 48206,
    events: 159_080,
    total: 48206,
    firstAt: new Date(2025, 0, 14, 9, 0).toISOString(),
    next: at(10, 10, 8, 12, 47),
    records: RECORDS,
    accounts: AUDIT_ACCOUNTS,
    ...overrides,
  };
}

const RETENTION: AuditRetention = { days: 365, keptDays: 365, before: '2025-10-10T14:32:00Z', removes: 0, firstAt: new Date(2025, 0, 14, 9, 0).toISOString(), runsAt: '02:00:00' };

describe('the Audit log page', () => {
  let http: HttpTestingController;
  const show = vi.fn();

  beforeEach(() => {
    show.mockClear();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([{ path: 'admin/audit', component: AuditLogPage }]),
        { provide: CLOCK, useValue: () => NOW },
        { provide: LookupsService, useValue: { label: (_: string, code: string) => code } },
        { provide: ToastService, useValue: { show } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  async function step(ms = 0): Promise<void> {
    await new Promise((resolve) => setTimeout(resolve, ms));
    TestBed.tick();
  }

  function request(check: (r: TestRequest['request']) => boolean = () => true): TestRequest {
    return http.expectOne((r) => r.url === '/api/v1/audit/saves' && check(r));
  }

  async function open(query = '', answer: AuditSaves = saves()) {
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl(`/admin/audit${query}`);
    await step();
    request().flush(answer);
    http.expectOne((r) => r.url === '/api/v1/users').flush(userList(ACCOUNTS));
    http.expectOne('/api/v1/audit/retention').flush(RETENTION);
    await step();
    return { harness, page: harness.fixture.nativeElement as HTMLElement };
  }

  const entries = (page: HTMLElement) => [...page.querySelectorAll('app-save-entry .hent__sum')].map((e) => words(e));

  it('lists every save by day, newest first and the newest open, with how long sign-in activity is kept', async () => {
    const { page } = await open();

    expect(words(page.querySelector('.page-sub'))).toBe('Every change anyone made in VITALS, and every sign-in. Changes are kept for good; sign-in activity for 365 days, as Settings says.');
    expect(words(page.querySelector('.reg__strip'))).toBe('VITALS · Audit log Changes kept forever · sign-in activity 365 days 48,206 saves since Jan 14, 2025');
    expect(words(page.querySelector('.tlog__pos'))).toBe('Showing 2 of 48,206 saves');
    expect(entries(page)).toEqual(['Changed Long description, Servers and 4 more', 'Signed in with Microsoft']);
    expect(words(page.querySelector('app-save-entry .hdet__head'))).toBe('Saved at 14:05:12 · 6 fields in one save · Labels from Vended System v3 See it in Harbor HR’s history');
    expect([...page.querySelectorAll<HTMLOptionElement>('#al-person option')].slice(0, 3).map((o) => o.textContent?.trim())).toEqual(['Anyone', 'VITALS (automatic)', 'No account (unknown names)']);
    expect([...page.querySelectorAll<HTMLOptionElement>('#al-act option')].map((o) => o.value)).toContain('wrongpw');
    expect(words(page.querySelector('.reg__foot'))).toBe('The log goes back to Jan 14, 2025. Show more');
  });

  it('opens a sign-in to its method, address and browser', async () => {
    const { page } = await open();

    page.querySelectorAll<HTMLButtonElement>('app-save-entry .hent__sum')[1]!.click();
    await step();

    const facts = [...page.querySelectorAll('app-save-entry')[1]!.querySelectorAll('.facts > div')].map((f) => words(f));
    expect(facts).toEqual(['Method Microsoft', 'Account Dana Whitfield dwhitfield · Editor', 'Microsoft account dana.whitfield@riverton.example', 'IP address 10.20.31.144']);
  });

  it('keeps its filters in the address and asks the API for what they say', async () => {
    const { page } = await open('?area=signIn&action=wrongpw&person=none&from=2026-09-11&to=2026-10-10');

    expect(words(page.querySelector('.tlog__chips'))).toBe('Area: Sign-in Action: Wrong password Person: No account (unknown names) Dates: Sep 11 to Oct 10 Clear all');
    expect(words(page.querySelector('.tlog__pos'))).toBe('Showing 2 of 48,206 matching saves · about 159,080 CSV rows');
    expect(words(page.querySelector('.reg__foot'))).toBe('The CSV downloads exactly these saves. Show more');

    const select = page.querySelector<HTMLSelectElement>('#al-person')!;
    select.value = 'dwhitfield';
    select.dispatchEvent(new Event('change'));
    await step();
    const asked = request();
    expect([asked.request.params.get('area'), asked.request.params.getAll('action'), asked.request.params.get('userName'), asked.request.params.get('who'), asked.request.params.get('from')]).toEqual([
      'signIn',
      ['wrongPassword'],
      'dwhitfield',
      null,
      new Date(2026, 8, 11).toISOString(),
    ]);
    asked.flush(saves());
    await step();

    page.querySelector<HTMLButtonElement>('.tlog__chips .linkbtn')!.click();
    await step();
    expect(TestBed.inject(Router).url).toBe('/admin/audit');
    request().flush(saves());
  });

  it('filters by text once typing pauses', async () => {
    const { page } = await open();

    const q = page.querySelector<HTMLInputElement>('#al-q')!;
    q.value = 'harbor';
    q.dispatchEvent(new Event('input'));
    await step(300);
    await step();

    expect(TestBed.inject(Router).url).toBe('/admin/audit?q=harbor');
    expect(request().request.params.get('q')).toBe('harbor');
  });

  it('says when nothing matches', async () => {
    const { page } = await open('?q=payroll&area=users', saves({ saves: [], matching: 0, events: 0, next: null }));

    expect(words(page.querySelector('.regmsg'))).toBe(
      'Nothing matches these filters No saves match text “payroll”, area Users and roles. The text search looks at names of records, templates, accounts, lookups and settings, and at user names and emails in sign-in events. Clear all filters',
    );
  });

  it('shows more, older saves at the end', async () => {
    const { page } = await open();

    page.querySelector<HTMLButtonElement>('.reg__foot .btn')!.click();
    await step();
    request((r) => r.params.get('before') === at(10, 10, 8, 12, 47)).flush(
      saves({ saves: [save(at(10, 9, 17, 31, 12), [event({ entityType: 'AuditLog', entityId: 'csv', recordId: null, area: 'exports', action: 'export', what: 'The audit log' })])], next: null }),
    );
    await step();

    expect(entries(page).at(-1)).toBe('Downloaded the audit log as CSV');
    expect(page.querySelector('.reg__foot .btn')).toBeNull();
  });

  it('opened from an account’s See all, leads back to it', async () => {
    const { page } = await open('?person=dwhitfield&via=account');

    expect(words(page.querySelector('.backline'))).toBe('Dana Whitfield’s account Opened from “See all” on Dana Whitfield’s recent activity');
    expect(page.querySelector('.backline a')?.getAttribute('href')).toBe('/admin/users/dwhitfield');
  });

  it('downloads the CSV whole, and says so', async () => {
    const created = vi.fn(() => 'blob:csv');
    const revoked = vi.fn();
    Object.assign(URL, { createObjectURL: created, revokeObjectURL: revoked });
    const click = vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(() => undefined);
    const { page } = await open('?area=signIn');

    page.querySelector<HTMLButtonElement>('#csv')!.click();
    await step();
    expect(words(page.querySelector('.dl'))).toBe(
      'Preparing the CSV: area Sign-in 48,206 saves, about 159,080 rows: one per changed field, with when, who, area, action, what, field, old and new. Secrets stay redacted. It downloads by itself when it’s ready; you can keep using the log. Cancel',
    );
    const csv = http.expectOne((r) => r.url === '/api/v1/audit/export.csv' && r.params.get('area') === 'signIn');
    csv.flush(new Blob(['When,Who\r\na,b\r\nc,d\r\n']), { headers: new HttpHeaders({ 'Content-Disposition': 'attachment; filename="vitals-audit-2026-10-10.csv"' }) });
    await step(10);
    await step();

    expect(click).toHaveBeenCalled();
    expect(words(page.querySelector('.dl'))).toBe('Downloaded vitals-audit-2026-10-10.csv 2 rows from 48,206 saves (area Sign-in). The download is in this log too, under Exports, with these filters. Dismiss');
    expect(show).toHaveBeenCalledWith('Downloaded vitals-audit-2026-10-10.csv.');
    click.mockRestore();
  });

  it('throws away a download that broke off, and stops one when asked', async () => {
    const { page } = await open();

    page.querySelector<HTMLButtonElement>('#csv')!.click();
    await step();
    http.expectOne((r) => r.url === '/api/v1/audit/export.csv').error(new ProgressEvent('error'));
    await step();
    expect(words(page.querySelector('.dl strong'))).toBe('The CSV didn’t download');

    page.querySelectorAll<HTMLButtonElement>('.dl .btn')[0]!.click();
    await step();
    const again = http.expectOne((r) => r.url === '/api/v1/audit/export.csv');
    page.querySelector<HTMLButtonElement>('.dl .btn')!.click();
    await step();
    expect(again.cancelled).toBe(true);
    expect(page.querySelector('.dl')).toBeNull();
    expect(show).toHaveBeenCalledWith('Stopped. Nothing was downloaded.');
  });
});
