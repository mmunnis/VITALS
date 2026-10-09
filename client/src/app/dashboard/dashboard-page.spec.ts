import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, type TestRequest, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import type { DashboardResponse, LookupValue, MeResponse } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { PreferencesService } from '../preferences/preferences.service';
import { CLOCK } from '../shared/dates';
import { LookupsService } from '../shared/lookups.service';
import { OrganizationService } from '../shared/organization.service';
import { ToastService } from '../shared/toast.service';
import { supportDialogs, words } from '../testing';
import { DashboardPage } from './dashboard-page';
import { CERT_ITEM, HARBOR, acknowledgedEvent, harborReminders, harborTls } from '../reminders/testing';
import { ERP, KEYSTONE, NOW, dashboard, emptyDashboard } from './testing';

const editor: MeResponse = { id: 'u-1', userName: 'mlee', displayName: 'Marcus Lee', email: null, roles: ['Reader', 'Editor'] };
const reader: MeResponse = { id: 'u-2', userName: 'pr', displayName: 'Priya Raman', email: null, roles: ['Reader'] };
const lookup = (code: string, reviewCycleDays: number): LookupValue => ({ code, label: code, sortOrder: 10, isActive: true, reviewCycleDays, inverseLabel: null });
const classes = [lookup('A', 90), lookup('B', 180), lookup('C', 365), lookup('D', 365)];

describe('DashboardPage', () => {
  const user = signal<MeResponse | null>(editor);
  const ready = signal(true);
  const mine = signal(false);
  const threshold = signal(0);
  const sizes = signal<Record<string, number>>({});
  const setDashboardMine = vi.fn();
  const setReviewThresholdDays = vi.fn();
  const setPageSize = vi.fn();
  const show = vi.fn();
  const organization = signal<string | null>(null);
  let http: HttpTestingController;

  beforeEach(() => {
    supportDialogs();
    user.set(editor);
    ready.set(true);
    mine.set(false);
    threshold.set(0);
    sizes.set({});
    organization.set(null);
    for (const spy of [setDashboardMine, setReviewThresholdDays, setPageSize, show]) {
      spy.mockClear();
    }

    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: CLOCK, useValue: () => NOW },
        { provide: AuthService, useValue: { user } },
        {
          provide: PreferencesService,
          useValue: {
            ready,
            dashboardMine: mine,
            reviewThresholdDays: threshold,
            pageSize: (key: string, fallback: number) => sizes()[key] ?? fallback,
            setDashboardMine,
            setReviewThresholdDays,
            setPageSize,
          },
        },
        { provide: LookupsService, useValue: { values: (category: string) => (category === 'SystemClass' ? classes : []) } },
        { provide: ToastService, useValue: { show } },
        { provide: OrganizationService, useValue: { name: organization } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  function request(): TestRequest {
    return http.expectOne((r) => r.url === '/api/v1/dashboard');
  }

  /** What a request asked for, as "name=value" pairs. */
  function asked(r: TestRequest): Record<string, string> {
    return Object.fromEntries(r.request.params.keys().map((key) => [key, r.request.params.get(key)!]));
  }

  async function render(answer: DashboardResponse = dashboard()) {
    const fixture = TestBed.createComponent(DashboardPage);
    TestBed.tick();
    request().flush(answer);
    await fixture.whenStable();
    return { fixture, page: fixture.nativeElement as HTMLElement };
  }

  const panel = (page: HTMLElement, title: string) => [...page.querySelectorAll<HTMLElement>('section.panel')].find((p) => words(p.querySelector('.panel__title')) === title)!;
  const rows = (section: HTMLElement) => [...section.querySelectorAll('tbody tr, .ilist > li, .recent > li')].map((row) => words(row));

  it('waits for the person’s preferences, then asks for the dashboard with them', async () => {
    ready.set(false);
    mine.set(true);
    threshold.set(180);
    sizes.set({ 'dashboard.expiring': 10, 'dashboard.recent': 500 });
    const fixture = TestBed.createComponent(DashboardPage);
    TestBed.tick();
    http.expectNone((r) => r.url === '/api/v1/dashboard');

    ready.set(true);
    TestBed.tick();
    const first = request();
    expect(asked(first)).toEqual({
      mine: 'true',
      reviewThresholdDays: '180',
      expiringPage: '1',
      expiringPageSize: '10',
      reviewPage: '1',
      reviewPageSize: '5',
      incompletePage: '1',
      incompletePageSize: '5',
      recentPage: '1',
      recentPageSize: '100',
    });
    first.flush(dashboard({ mine: true }));
    await fixture.whenStable();
  });

  it('names the organization on the date line, as the sample does', async () => {
    organization.set('Riverton County IT');
    const { page } = await render();

    expect(words(page.querySelector('.eyebrow'))).toBe('Saturday, October 3, 2026 · Riverton County IT');
  });

  it('is the sample’s work queue: the day, what needs attention, and the four panels', async () => {
    const { page } = await render();

    expect(words(page.querySelector('.eyebrow'))).toBe('Saturday, October 3, 2026');
    expect(words(page.querySelector('h1'))).toBe('Work queue');
    expect(words(page.querySelector('.page-sub'))).toBe('What needs attention across 7 systems, most urgent first.');
    expect([...page.querySelectorAll('.panel__title')].map((t) => words(t))).toEqual(['Expiring soon', 'Needs review', 'Incomplete', 'Recently updated by you']);

    const expiring = panel(page, 'Expiring soon');
    expect(words(expiring.querySelector('.count'))).toBe('3');
    expect(rows(expiring)).toEqual([
      'Critical 6 d , 6 days left Certificate keystone-mgmt.corp.riverton.example Keystone Access › Management console Oct 9, 2026 Ana Okafor Acknowledge keystone-mgmt.corp.riverton.example',
      'Warning 12 d , 12 days left Certificate harbor.riverton.example (TLS) Harbor HR Oct 15, 2026 Dana Whitfield HRIS Team Acknowledge harbor.riverton.example (TLS)',
      'Warning 28 d , 28 days left Secret svc_harbor_sftp Harbor HR › Payroll export feed Oct 31, 2026 Dana Whitfield HRIS Team Acknowledge svc_harbor_sftp',
    ]);
    expect(expiring.querySelector('.q-where a')?.getAttribute('href')).toBe(`/systems/${KEYSTONE}`);
    expect(words(expiring.querySelector('.pfoot'))).toContain('3 items');

    const review = panel(page, 'Needs review');
    expect(words(review.querySelector('.panel__meta'))).toBe('Review cycle by class: A 90 days · B 180 · C and D 365');
    expect(rows(review)).toEqual([
      'Overdue 122 d , 122 days overdue A Permit Portal 122 days overdue Jordan Castillo Mar 5, 2026 212 days · cycle 90 Acknowledge Permit Portal’s review',
      'Age 262 d , not reviewed in 262 days C Riverton ERP Due Jan 14, 2027 · in 103 days No owner Never · added Jan 14, 2026 262 days · cycle 365',
    ]);
    expect(review.querySelector('.gauge__over')).not.toBeNull();

    const incomplete = panel(page, 'Incomplete');
    expect(rows(incomplete)[0]).toBe(
      'C Riverton ERP 3 gaps Required “Support contacts” is empty. Add support contacts Owner email No owner email, so its owner gets no reminders. Add an owner Knowledge No knowledge entries. Add the first entry',
    );
    expect([...incomplete.querySelectorAll('.gap a')].map((a) => a.getAttribute('href'))).toEqual([
      `/systems/${ERP}/edit`,
      `/systems/${ERP}/edit`,
      `/systems/${ERP}#sec-panel-knowledge`,
      `/systems/${KEYSTONE}#sec-panel-knowledge`,
    ]);

    const recent = panel(page, 'Recently updated by you');
    expect(rows(recent)).toEqual(['A Harbor HR Changed Certificates and secrets 3 days ago', 'Payroll export feed Harbor HR › Changed Transfer settings 5 days ago']);
  });

  it('turns Only mine on, remembers it and asks again, saying whose records those are', async () => {
    const { fixture, page } = await render();
    const sw = page.querySelector<HTMLButtonElement>('#mine-sw')!;
    expect([sw.getAttribute('role'), sw.getAttribute('aria-checked')]).toEqual(['switch', 'false']);

    sw.click();
    TestBed.tick();
    const again = request();
    expect(asked(again)['mine']).toBe('true');
    expect(setDashboardMine).toHaveBeenCalledWith(true);
    again.flush(dashboard({ mine: true, systems: 2 }));
    await fixture.whenStable();

    expect(sw.getAttribute('aria-checked')).toBe('true');
    expect(words(page.querySelector('#mine-who'))).toBe('Records where marcus.lee@riverton.example is the owner or an internal contact');
    expect(words(page.querySelector('.page-sub'))).toBe('What needs attention on the 2 systems you own or support, most urgent first.');
    expect(words(page.querySelector('.panel__meta'))).toBe('Yours: certificates, secrets and watched dates, next 90 days');
  });

  it('turns Only mine off, with a note, for an account without an email', async () => {
    mine.set(true);
    const { page } = await render(dashboard({ email: null, mine: false }));
    const sw = page.querySelector<HTMLButtonElement>('#mine-sw')!;

    expect([sw.getAttribute('aria-checked'), sw.getAttribute('aria-disabled')]).toEqual(['false', 'true']);
    expect(page.querySelector('.mine')?.classList.contains('is-off')).toBe(true);
    expect(words(page.querySelector('#mine-who'))).toBe('Your account has no email address, so VITALS can’t tell which records are yours. An Administrator can add one.');

    sw.click();
    TestBed.tick();
    expect(show).toHaveBeenCalledWith('Only mine needs an email address on your account.');
    expect(setDashboardMine).not.toHaveBeenCalled();
  });

  it('adds records not reviewed in a number of days, remembered, from Needs review’s first page', async () => {
    const { fixture, page } = await render();
    const select = page.querySelector<HTMLSelectElement>('#thr')!;
    expect([...select.options].map((o) => o.text)).toEqual(['Off', '30+ days', '60+ days', '90+ days', '180+ days', '365+ days']);

    select.value = '180';
    select.dispatchEvent(new Event('change'));
    TestBed.tick();
    const again = request();
    expect([asked(again)['reviewThresholdDays'], asked(again)['reviewPage']]).toEqual(['180', '1']);
    expect(setReviewThresholdDays).toHaveBeenCalledWith(180);
    again.flush(dashboard());
    await fixture.whenStable();
    expect(words(page.querySelector('#thr-saved'))).toBe('Saved');
  });

  it('pages each panel on its own, and remembers its page size', async () => {
    const { fixture, page } = await render(dashboard({ expiring: { ...dashboard().expiring, total: 12 } }));

    panel(page, 'Expiring soon').querySelector<HTMLButtonElement>('[aria-label="Page 2"]')!.click();
    TestBed.tick();
    const next = request();
    expect([asked(next)['expiringPage'], asked(next)['reviewPage']]).toEqual(['2', '1']);
    next.flush(dashboard({ expiring: { ...dashboard().expiring, total: 12, page: 2 } }));
    await fixture.whenStable();

    const size = panel(page, 'Incomplete').querySelector<HTMLSelectElement>('select')!;
    size.value = '25';
    size.dispatchEvent(new Event('change'));
    TestBed.tick();
    const bigger = request();
    expect([asked(bigger)['incompletePageSize'], asked(bigger)['expiringPage']]).toEqual(['25', '2']);
    expect(setPageSize).toHaveBeenCalledWith('dashboard.incomplete', 25);
    expect(show).toHaveBeenCalledWith('Rows per page saved for you.');
    bigger.flush(dashboard());
    await fixture.whenStable();
  });

  it('goes to a panel’s last page when its rows went while the person paged', async () => {
    const { fixture, page } = await render(dashboard({ recent: { ...dashboard().recent, total: 12 } }));

    panel(page, 'Recently updated by you').querySelector<HTMLButtonElement>('[aria-label="Page 3"]')!.click();
    TestBed.tick();
    request().flush(dashboard({ recent: { items: [], total: 6, page: 3, pageSize: 5 } }));
    // The answer lands and the page moves back; the next request starts before the page is stable.
    for (let i = 0; i < 10; i++) {
      await Promise.resolve();
    }

    TestBed.tick();
    const back = request();
    expect(asked(back)['recentPage']).toBe('2');
    back.flush(dashboard({ recent: { ...dashboard().recent, total: 6, page: 2 } }));
    await fixture.whenStable();

    expect(words(panel(page, 'Recently updated by you').querySelector('.pfoot__pos'))).toBe('6–6 of 6 changes');
    expect(panel(page, 'Recently updated by you').querySelector<HTMLButtonElement>('[aria-label="Next page"]')!.disabled).toBe(true);
  });

  it('says why a panel is empty', async () => {
    threshold.set(180);
    const { page } = await render(emptyDashboard());

    expect(words(page.querySelector('.page-sub'))).toBe('Nothing needs attention right now.');
    expect([...page.querySelectorAll('.pempty')].map((e) => words(e))).toEqual([
      '90 Nothing expires in the next 90 days. Certificates, secrets and watched dates such as contract renewals appear here 90 days ahead, and stay until they’re renewed.',
      'Every record is inside its review cycle. Records not reviewed in 180+ days would also appear here, as you asked.',
      'Nothing is missing. Every record has its required fields, an owner email and, for systems, at least one knowledge entry.',
      'You haven’t changed anything yet. Records you create or edit appear here, newest first.',
    ]);
    expect(page.querySelector('.pfoot')).toBeNull();
  });

  it('gives a Reader no New system and no ways to fill a gap', async () => {
    user.set(reader);
    const { page } = await render();

    expect([...page.querySelectorAll('button')].some((b) => words(b) === 'New system')).toBe(false);
    expect(page.querySelectorAll('.gap a')).toHaveLength(0);
  });

  it('says when the dashboard didn’t load, and tries again', async () => {
    const fixture = TestBed.createComponent(DashboardPage);
    TestBed.tick();
    request().flush({ title: 'Boom' }, { status: 500, statusText: 'Server Error' });
    await fixture.whenStable();
    const page = fixture.nativeElement as HTMLElement;

    expect(words(page.querySelector('[role="alert"]'))).toBe('Not loaded The dashboard didn’t load The server had a problem (error 500). Try again in a moment. Try again');
    expect(page.querySelector('section.panel')).toBeNull();
    page.querySelector<HTMLButtonElement>('[role="alert"] button')!.click();
    TestBed.tick();
    request().flush(dashboard());
    await fixture.whenStable();
    expect(page.querySelector('[role="alert"]')).toBeNull();
    expect(page.querySelectorAll('section.panel tbody tr').length).toBeGreaterThan(0);
  });

  it('gives Editors Acknowledge on expiring items and overdue reviews, and shows an acknowledged item’s note to everyone', async () => {
    const acknowledged = { id: 'r-1', acknowledgement: { by: 'Ana Okafor', at: '2026-10-02T21:40:00Z', note: 'New certificate requested from the internal CA.', quietUntil: '2026-10-09' } };
    const answer = dashboard();
    const items = [{ ...answer.expiring.items[0], reminder: acknowledged }, ...answer.expiring.items.slice(1)];
    const { page } = await render(dashboard({ expiring: { ...answer.expiring, items } }));

    const expiring = panel(page, 'Expiring soon');
    expect([...expiring.querySelectorAll('.col-act button')].map((b) => words(b))).toEqual(['Acknowledge harbor.riverton.example (TLS)', 'Acknowledge svc_harbor_sftp']);
    expect(words(expiring.querySelector('.ackrow'))).toBe(
      `Acknowledged Ana Okafor , ${new Intl.DateTimeFormat('en-US', { month: 'short', day: 'numeric' }).format(new Date('2026-10-02T21:40:00Z'))} at ${new Intl.DateTimeFormat('en-US', { hour: '2-digit', minute: '2-digit', hourCycle: 'h23' }).format(new Date('2026-10-02T21:40:00Z'))} · Quiet until it expires on Oct 9 New certificate requested from the internal CA.`,
    );
    expect(expiring.querySelector('tr.has-ack')).not.toBeNull();
    expect([...panel(page, 'Needs review').querySelectorAll('.col-act button')].map((b) => words(b))).toEqual(['Acknowledge Permit Portal’s review']);
  });

  it('gives Readers no Acknowledge', async () => {
    user.set(reader);
    const { page } = await render();

    expect(page.querySelectorAll('.col-act')).toHaveLength(0);
  });

  it('opens the Acknowledge dialog on the item, and asks again once it is acknowledged', async () => {
    const { fixture, page } = await render();
    panel(page, 'Expiring soon').querySelectorAll<HTMLButtonElement>('.col-act button')[1].click();
    await fixture.whenStable();

    const reminders = http.expectOne(`/api/v1/records/${HARBOR}/reminders`);
    reminders.flush(harborReminders());
    await fixture.whenStable();
    fixture.detectChanges();
    const dialog = page.querySelector('app-acknowledge-dialog dialog')!;
    expect(dialog.hasAttribute('open')).toBe(true);
    expect(words(dialog.querySelector('.ackitem'))).toBe('Certificate harbor.riverton.example (TLS) Harbor HR · Expires Oct 15, 2026 Warning 12 d');

    const note = dialog.querySelector<HTMLTextAreaElement>('#ack-note')!;
    note.value = 'Renewal requested through the PKI form.';
    note.dispatchEvent(new Event('input'));
    dialog.querySelector('form')!.dispatchEvent(new Event('submit'));
    const post = http.expectOne({ method: 'POST', url: '/api/v1/reminders/acknowledge' });
    expect(post.request.body).toEqual({ recordId: HARBOR, subject: 'expiry', fieldKey: 'certificates', itemId: CERT_ITEM, dueOn: '2026-10-15', note: 'Renewal requested through the PKI form.' });
    post.flush(harborTls({ state: 'acknowledged', events: [acknowledgedEvent('2026-10-03T14:31:00Z', 'Marcus Lee', 'Renewal requested through the PKI form.', '2026-10-08', 30)] }));
    await new Promise((done) => setTimeout(done));
    TestBed.tick();
    request().flush(dashboard());
    await fixture.whenStable();

    expect(dialog.hasAttribute('open')).toBe(false);
    expect(show).toHaveBeenCalledWith('Acknowledged. Quiet until the 7-day reminder on Oct 8.');
  });
});
