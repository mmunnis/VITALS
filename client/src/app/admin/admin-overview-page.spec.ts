import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import type { MeResponse } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { CLOCK } from '../shared/dates';
import { OrganizationService } from '../shared/organization.service';
import { words } from '../testing';
import { AdminOverviewPage } from './admin-overview-page';
import { DANA, MARCUS, NOW, PRIYA, overview } from './testing';

describe('AdminOverviewPage', () => {
  const user = signal<MeResponse | null>(MARCUS);
  let http: HttpTestingController;

  beforeEach(() => {
    user.set(MARCUS);
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: CLOCK, useValue: () => NOW },
        { provide: AuthService, useValue: { user } },
        { provide: OrganizationService, useValue: { name: () => 'Riverton County IT' } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  /** The page, its first request answered. */
  async function render(answer: (http: HttpTestingController) => void) {
    const fixture = TestBed.createComponent(AdminOverviewPage);
    TestBed.tick();
    answer(http);
    await fixture.whenStable();
    return { fixture, page: fixture.nativeElement as HTMLElement };
  }

  function row(page: HTMLElement, title: string): HTMLElement {
    return [...page.querySelectorAll<HTMLElement>('.dir__row')].find((r) => words(r.querySelector('.dir__title')).startsWith(title))!;
  }

  it('is a directory of the nine admin pages in five groups, with what each holds and its last change', async () => {
    const { page } = await render((h) => h.expectOne({ method: 'GET', url: '/api/v1/admin/overview' }).flush(overview()));

    expect(words(page.querySelector('.eyebrow'))).toBe('Riverton County IT Administrators only');
    expect(words(page.querySelector('h1'))).toBe('Administration');
    expect(words(page.querySelector('.reg__strip'))).toBe('VITALS · Administration 2 Administrators: Marcus Lee and Sam Whitaker 9 pages');
    expect([...page.querySelectorAll('.dir__grp h2')].map((h) => words(h))).toEqual(['People', 'Records', 'Organization', 'Reminders', 'Audit']);
    expect([...page.querySelectorAll('.dir__title')].map((t) => words(t))).toEqual(['Users', 'Sign-in', 'Lookups', 'Templates', 'Settings', 'Export theme', 'Reminder settings', 'Reminders log', 'Audit log']);
    expect([...page.querySelectorAll('.dir__title a')].map((a) => a.getAttribute('href'))).toEqual(['/admin/users', '/admin/sign-in', '/admin/lookups', '/admin/templates', '/admin/settings', '/admin/export-theme', '/admin/reminders', '/admin/reminders/log', '/admin/audit']);

    const users = row(page, 'Users');
    expect(words(users.querySelector('.dir__changed'))).toBe('Last change Oct 1 by you: Grace Liu’s account was created');
    expect([...users.querySelectorAll('.dtag')].map((t) => words(t))).toEqual(['Accounts 12 11 active', 'Administrators 2', 'No email 1 Rob Tanaka']);
    expect(users.querySelector('.dtag--owarn')).not.toBeNull();
    const signIn = row(page, 'Sign-in');
    expect(words(signIn.querySelector('.dir__changed'))).toBe('Last change Sep 14 by you: Sign-in mode set to Hybrid');
    expect([...signIn.querySelectorAll('.dtag')].map((t) => words(t))).toEqual(['Mode Hybrid', 'Linked to Microsoft 7 of 11', 'Last Microsoft sign-in Today 08:12']);
    expect(signIn.querySelector('.dtag--on')).not.toBeNull();
    expect(words(row(page, 'Lookups').querySelector('.dir__changed'))).toBe('Last change Sep 28 by Sam Whitaker: System classes');
    expect([...row(page, 'Lookups').querySelectorAll('.dtag')].map((t) => words(t))).toEqual(['Lists 4', 'Values 14 1 not offered']);
    expect([...row(page, 'Templates').querySelectorAll('.dtag')].map((t) => words(t))).toEqual(['Templates 7', 'Records on an older version 2']);
    expect([...row(page, 'Settings').querySelectorAll('.dtag')].map((t) => words(t))).toEqual(['Organization Riverton County IT', 'Default review 365 days']);
    expect([...row(page, 'Export theme').querySelectorAll('.dtag')].map((t) => words(t))).toEqual(['Accent #111B27', 'Paper Letter']);
    expect(row(page, 'Export theme').querySelector<HTMLElement>('.swatch')!.style.background).toBe('rgb(17, 27, 39)');
    expect([...row(page, 'Reminder settings').querySelectorAll('.dtag')].map((t) => words(t))).toEqual(['Reminders On', 'Next run Tomorrow 07:00']);
    expect(words(row(page, 'Reminders log').querySelector('.dir__changed'))).toBe('Last run today at 07:00, on vitals-app-02');
    expect([...row(page, 'Reminders log').querySelectorAll('.dtag')].map((t) => words(t))).toEqual(['Not delivered 1 will retry', 'Last 30 days 38 digests']);
    expect(row(page, 'Reminders log').querySelector('.dtag--ocrit')).not.toBeNull();
    expect(words(row(page, 'Audit log').querySelector('.dir__changed'))).toBe('Newest today at 14:26: Sam Whitaker changed Grace Liu’s role to Editor');
    expect([...row(page, 'Audit log').querySelectorAll('.dtag')].map((t) => words(t))).toEqual(['Changes · 7 days 146', 'Sign-ins today 9', 'Failed · 7 days 4 1 lockout', 'Sign-ins kept 365 days']);
    expect(row(page, 'Audit log').querySelector('.dtag--owarn')).not.toBeNull();
    expect(words(page.querySelector('.reg__foot'))).toBe('Only Administrators see this area. Everyone else’s rail has no Admin item. Facts as of 14:32');
  });

  it('leaves out what isn’t there: no account without an email, reminders off, nothing waiting', async () => {
    const quiet = overview();
    const { page } = await render((h) =>
      h.expectOne('/api/v1/admin/overview').flush(
        overview({
          users: { ...quiet.users, withoutEmail: [] },
          reminders: { ...quiet.reminders, enabled: false, status: { ...quiet.reminders.status, nextRunAt: null, waiting: 0, lastRun: null } },
        }),
      ),
    );

    expect([...row(page, 'Users').querySelectorAll('.dtag')].map((t) => words(t))).toEqual(['Accounts 12 11 active', 'Administrators 2']);
    expect([...row(page, 'Reminder settings').querySelectorAll('.dtag')].map((t) => words(t))).toEqual(['Reminders Off']);
    expect(words(row(page, 'Reminders log').querySelector('.dir__changed'))).toBe('No run yet');
    expect(row(page, 'Reminders log').querySelector('.dtag--ocrit')).toBeNull();
  });

  it('says when the overview can’t be read, and tries again', async () => {
    const { fixture, page } = await render((h) => h.expectOne('/api/v1/admin/overview').flush(null, { status: 500, statusText: 'Error' }));

    expect(words(page.querySelector('.note--err'))).toBe('The server had a problem (error 500). Try again in a moment. Try again');
    page.querySelector<HTMLButtonElement>('.note--err button')!.click();
    TestBed.tick();
    http.expectOne('/api/v1/admin/overview').flush(overview());
    await fixture.whenStable();
    expect(page.querySelector('.note--err')).toBeNull();
  });

  it.each([
    [DANA, 'an', 'Editor'],
    [PRIYA, 'a', 'Reader'],
  ])('tells someone who isn’t an Administrator why, and whom to ask', async (who, article, role) => {
    user.set(who);
    const { page } = await render((h) => h.expectOne({ method: 'GET', url: '/api/v1/administrators' }).flush([{ id: 'u-sam', displayName: 'Sam Whitaker', email: 'sam.whitaker@riverton.example' }]));

    expect(page.querySelector('.adminbadge')).toBeNull();
    expect(page.querySelector('.dir__row')).toBeNull();
    expect(words(page.querySelector('#nogo-title'))).toBe('Administration is for Administrators');
    expect(words(page.querySelector('.nogo p'))).toBe(`Your account is ${article} ${role} , so these pages aren’t open to you, and your rail has no Admin item. If something needs changing, such as a new account or a value in one of the lists, ask an Administrator:`);
    expect(words(page.querySelector('.nogo li'))).toBe('SW Sam Whitaker sam.whitaker@riverton.example');
    expect(page.querySelector('.nogo a')!.getAttribute('href')).toBe('/dashboard');
  });
});
