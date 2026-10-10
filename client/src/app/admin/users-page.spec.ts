import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, type TestRequest, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import type { MeResponse, UserList } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { PreferencesService } from '../preferences/preferences.service';
import { CLOCK } from '../shared/dates';
import { ToastService } from '../shared/toast.service';
import { supportDialogs, words } from '../testing';
import { ACCOUNTS, MARCUS, NOW, account, at, userList } from './testing';
import { UsersPage } from './users-page';

const FLEETWISE = { id: 'r-1', kind: 'system' as const, name: 'Fleetwise Maintenance', systemName: 'Fleetwise Maintenance', role: 'owner' as const };

describe('UsersPage', () => {
  const user = signal<MeResponse | null>(MARCUS);
  const setPageSize = vi.fn();
  const show = vi.fn();
  let http: HttpTestingController;

  beforeEach(() => {
    supportDialogs();
    setPageSize.mockClear();
    show.mockClear();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: CLOCK, useValue: () => NOW },
        { provide: AuthService, useValue: { user } },
        { provide: PreferencesService, useValue: { pageSize: (_list: string, fallback: number) => fallback, setPageSize } },
        { provide: ToastService, useValue: { show } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  /** The register's request (not the notice's, which asks for the accounts without an email). */
  function listRequest(): TestRequest {
    return http.expectOne((r) => r.url === '/api/v1/users' && String(r.params.get('pageSize')) !== '2');
  }

  /** Lets answered requests reach their resources, and what depends on them ask in turn. */
  async function settle(): Promise<void> {
    await new Promise((resolve) => setTimeout(resolve, 0));
    TestBed.tick();
  }

  /** Answers the register, then the notice's two requests when there is an account without an email. */
  async function answer(fixture: { whenStable(): Promise<unknown> }, list: UserList = userList(), withoutEmail = [ACCOUNTS[4]!], suggestion: object = { email: 'rob.tanaka@riverton.example', records: [FLEETWISE] }) {
    TestBed.tick();
    listRequest().flush(list);
    await settle();
    if (list.counts.withoutEmail > 0) {
      http.expectOne((r) => r.url === '/api/v1/users' && r.params.get('email') === 'without' && r.params.get('status') === 'active' && String(r.params.get('pageSize')) === '2').flush(userList(withoutEmail, { total: withoutEmail.length }));
      await settle();
      if (withoutEmail.length === 1) {
        http.expectOne(`/api/v1/users/${withoutEmail[0]!.id}/suggested-email`).flush(suggestion);
      }
    }

    await fixture.whenStable();
  }

  async function render(list?: UserList) {
    const fixture = TestBed.createComponent(UsersPage);
    await answer(fixture, list);
    return { fixture, page: fixture.nativeElement as HTMLElement };
  }

  const rows = (page: HTMLElement) => [...page.querySelectorAll('tbody tr')].map((row) => words(row));

  it('lists the accounts by name, with their role ladder, email, status and last sign-in', async () => {
    const { page } = await render();

    expect(words(page.querySelector('h1'))).toBe('Users');
    expect(words(page.querySelector('.reg__strip'))).toBe('VITALS · Accounts register Each role includes the ones before it: R Reader › E Editor › A Administrator 11 active · 1 deactivated');
    expect(words(page.querySelector('.reg__status [role="status"]'))).toBe('6 accounts, sorted by name.');
    expect(rows(page)).toEqual([
      'E R E A Editor, also Reader Alan Pierce apierce · Editor alan.pierce@riverton.example Deactivated Aug 14 by you Jul 31, 2026 64 days ago',
      'E R E A Editor, also Reader Dana Whitfield dwhitfield · Editor dana.whitfield@riverton.example Active Yesterday, 09:14 Oct 2, 2026',
      'R R E A Reader Grace Liu gliu · Reader grace.liu@riverton.example Active Never Created Oct 1, 2026',
      'A R E A Administrator, also Editor and Reader Marcus Lee You mlee · Administrator marcus.lee@riverton.example Active Today, 08:12 Oct 3, 2026',
      'E R E A Editor, also Reader Rob Tanaka rtanaka · Editor No email Only mine is off for Rob Active Sep 18, 2026 15 days ago',
      'R R E A Reader Tomás Reyes treyes · Reader tomas.reyes@riverton.example Locked out Until 14:47, after 5 wrong passwords Sep 30, 2026 3 days ago',
    ]);
    const alan = page.querySelector('tbody tr')!;
    expect(alan.classList).toContain('is-off');
    expect(alan.querySelector('.spine')!.classList).toContain('hatch');
    expect([...alan.querySelectorAll('.rl i')].map((cell) => cell.classList.contains('on'))).toEqual([true, true, false]);
    expect(alan.querySelector('a')!.getAttribute('href')).toBe('/admin/users/apierce');
    expect([...page.querySelectorAll('.clsfilter button')].map((b) => [words(b), b.getAttribute('aria-label')])).toEqual([
      ['R 4', 'Readers, 4 accounts'],
      ['E 6', 'Editors, 6 accounts'],
      ['A 2', 'Administrators, 2 accounts'],
    ]);
    expect(words(page.querySelector('.reg__foot > .pager__pos'))).toBe('1–6 of 6');
    expect(words(page.querySelector('.pfoot__end .rpp'))).toBe('Show 10 25 50');
  });

  it('says what an account without an email costs, with the address its records suggest', async () => {
    const { page } = await render();

    const notice = page.querySelector('.notice--warn')!;
    expect(words(notice.querySelector('h2'))).toBe('Rob Tanaka’s account has no email address');
    expect(words(notice.querySelector('p'))).toBe('Only mine finds a person’s records by their account’s email, so it’s off for Rob. Fleetwise Maintenance lists rob.tanaka@riverton.example for its owner, Rob Tanaka: probably the address Rob’s account should have.');
    expect(notice.querySelector('a')!.getAttribute('href')).toBe('/admin/users/rtanaka?edit=email');
  });

  it('counts the accounts without an email when there are several, and shows them', async () => {
    const fixture = TestBed.createComponent(UsersPage);
    await answer(fixture, userList(ACCOUNTS, { counts: { ...userList().counts, withoutEmail: 3 } }), [ACCOUNTS[4]!, account({ id: 'u-x', email: null })]);
    const page = fixture.nativeElement as HTMLElement;

    expect(words(page.querySelector('.notice--warn h2'))).toBe('2 accounts have no email address');
    page.querySelector<HTMLButtonElement>('.notice--warn button')!.click();
    await settle();
    const filtered = listRequest();
    expect([filtered.request.params.get('status'), filtered.request.params.get('email')]).toEqual(['active', 'without']);
    filtered.flush(userList([ACCOUNTS[4]!]));
    await fixture.whenStable();
  });

  it('filters by text, roles, status and email, starting again at page 1, and clears them', async () => {
    const { fixture, page } = await render();

    const q = page.querySelector<HTMLInputElement>('#f-q')!;
    q.value = 'tana';
    q.dispatchEvent(new Event('input'));
    page.querySelector<HTMLButtonElement>('.clsfilter button[aria-label^="Editors"]')!.click();
    page.querySelector<HTMLButtonElement>('.clsfilter button[aria-label^="Readers"]')!.click();
    const status = page.querySelector<HTMLSelectElement>('#f-status')!;
    status.value = 'active';
    status.dispatchEvent(new Event('change'));
    const email = page.querySelector<HTMLSelectElement>('#f-email')!;
    email.value = 'without';
    email.dispatchEvent(new Event('change'));
    await new Promise((resolve) => setTimeout(resolve, 400));
    TestBed.tick();

    const requests = http.match((r) => r.url === '/api/v1/users' && String(r.params.get('pageSize')) !== '2');
    const last = requests.at(-1)!;
    expect(['q', 'status', 'email', 'page'].map((k) => String(last.request.params.get(k)))).toEqual(['tana', 'active', 'without', '1']);
    expect(last.request.params.getAll('role')).toEqual(['Reader', 'Editor']);
    for (const request of requests.filter((r) => !r.cancelled)) {
      request.flush(userList([ACCOUNTS[4]!]));
    }

    await settle();
    http.match((r) => String(r.params.get('pageSize')) === '2').forEach((r) => r.flush(userList([ACCOUNTS[4]!])));
    await settle();
    http.match((r) => r.url.endsWith('/suggested-email')).forEach((r) => r.flush({ email: null, records: [] }));
    await fixture.whenStable();

    expect(words(page.querySelector('.reg__status'))).toBe('1 account matches these filters. Clear filters');
    expect(words(page.querySelector('.fmore .count'))).toBe('4');
    page.querySelector<HTMLButtonElement>('.reg__status .clear')!.click();
    await new Promise((resolve) => setTimeout(resolve, 400));
    TestBed.tick();
    for (const request of http.match((r) => r.url === '/api/v1/users' && String(r.params.get('pageSize')) !== '2').filter((r) => !r.cancelled)) {
      request.flush(userList());
    }

    await fixture.whenStable();
    expect(document.activeElement).toBe(q);
  });

  it('says when nothing matches', async () => {
    const { page } = await render(userList([], { counts: { ...userList().counts, withoutEmail: 0 } }));

    expect(words(page.querySelector('.regmsg h3'))).toBe('No accounts match');
    expect(page.querySelector('table')).toBeNull();
  });

  it('remembers the page size, and says so', async () => {
    const { fixture, page } = await render();

    const size = page.querySelector<HTMLSelectElement>('select[aria-label="Accounts per page"]')!;
    size.value = '25';
    size.dispatchEvent(new Event('change'));
    TestBed.tick();
    const resized = listRequest();
    expect(String(resized.request.params.get('pageSize'))).toBe('25');
    resized.flush(userList());
    await fixture.whenStable();

    expect(setPageSize).toHaveBeenCalledWith('users', 25);
    expect(show).toHaveBeenCalledWith('Showing 25 accounts a page. VITALS remembers this for you.');
  });

  it('says when the accounts can’t be read, and tries again', async () => {
    const fixture = TestBed.createComponent(UsersPage);
    TestBed.tick();
    listRequest().flush(null, { status: 500, statusText: 'Error' });
    await fixture.whenStable();
    const page = fixture.nativeElement as HTMLElement;

    expect(words(page.querySelector('.regmsg'))).toBe('! The accounts couldn’t be read The server had a problem (error 500). Try again in a moment. Try again');
    page.querySelector<HTMLButtonElement>('.regmsg button')!.click();
    await answer(fixture);
    expect(rows(page)).toHaveLength(6);
  });

  it('opens New user, and lists the new account once it’s made', async () => {
    const { fixture, page } = await render();

    page.querySelector<HTMLButtonElement>('.page-head .btn--primary')!.click();
    await fixture.whenStable();
    expect(words(page.querySelector('app-user-dialog h2'))).toBe('New user');
    expect(document.activeElement).toBe(page.querySelector('#u-name'));

    const name = page.querySelector<HTMLInputElement>('#u-name')!;
    name.value = 'Grace Liu';
    name.dispatchEvent(new Event('input'));
    page.querySelector('app-user-dialog form')!.dispatchEvent(new Event('submit'));
    http.expectOne({ method: 'POST', url: '/api/v1/users' }).flush({ ...ACCOUNTS[2]!, password: 'Tidal-ferry-cobalt-47' });
    await settle();
    listRequest().flush(userList([...ACCOUNTS]));
    http.expectOne((r) => r.params.get('email') === 'without').flush(userList([ACCOUNTS[4]!], { total: 1 }));
    await settle();
    await fixture.whenStable();

    expect(words(page.querySelector('app-user-dialog h2'))).toBe('Account created');
    page.querySelector<HTMLButtonElement>('app-user-dialog .modal__foot .btn--primary')!.click();
    await fixture.whenStable();
    expect(page.querySelector('app-user-dialog')).toBeNull();
  });

  it('offers New user when nothing matches', async () => {
    const { page } = await render(userList([], { total: 0 }));

    expect(words(page.querySelector('.regmsg .actions'))).toBe('Clear filters New user');
  });

  describe('with Microsoft sign-in', () => {
    const LINKED: UserList['items'] = [
      ACCOUNTS[0]!,
      account({ microsoft: { email: 'dana.whitfield@riverton.example', objectId: '8c1f0e5a-3d27-4b91-a6e4-0f2c7d9b51e8', linkedAt: at(9, 14, 9, 2) }, lastSignInWith: 'microsoft' }),
      { ...ACCOUNTS[2]!, unlinked: { at: at(10, 3, 14, 36), byId: 'u-marcus', byName: 'Marcus Lee' } },
      { ...ACCOUNTS[3]!, lastSignInWith: 'password' },
      ACCOUNTS[4]!,
    ];

    function hybrid(items = LINKED): UserList {
      return userList(items, { signInMode: 'hybrid', counts: { ...userList().counts, linked: 7 } });
    }

    it('says who is linked to Microsoft, how each last signed in, and how people sign in now', async () => {
      const { page } = await render(hybrid());

      expect(words(page.querySelector('.page-sub'))).toBe('Everyone who can sign in to VITALS, what each person can do, and whose account is linked to Microsoft.');
      expect(page.querySelector('.page-head .actions a')!.getAttribute('href')).toBe('/admin/sign-in');
      expect(words(page.querySelector('.reg__strip'))).toBe('VITALS · Accounts register Sign-in: Hybrid, Microsoft or a password 7 of 11 active accounts linked to Microsoft');
      expect([...page.querySelectorAll('thead th')].map((th) => words(th))).toEqual(['Role', 'Name', 'Email', 'Microsoft', 'Status', 'Last sign-in']);
      expect([...page.querySelectorAll('tbody .col-ms')].map((td) => words(td))).toEqual([
        'Not linked Deactivated',
        'Linked Since Sep 14',
        'Not linked Unlinked today by you',
        'Not linked Links at first sign-in',
        'Can’t link No email to match',
      ]);
      expect(words(page.querySelectorAll('tbody tr')[1]!.querySelector('.col-seen'))).toBe('Yesterday, 09:14 With Microsoft');
      expect(words(page.querySelectorAll('tbody tr')[3]!.querySelector('.col-seen'))).toBe('Today, 08:12 With a password');
      expect(words(page.querySelectorAll('tbody tr')[4]!.querySelector('.col-email'))).toBe('No email Only mine and Microsoft sign-in are off for Rob');
    });

    it('filters by the Microsoft link, and starts filtered when the address asks', async () => {
      const { fixture, page } = await render(hybrid());

      const select = page.querySelector<HTMLSelectElement>('#f-ms')!;
      select.value = 'notLinked';
      select.dispatchEvent(new Event('change'));
      TestBed.tick();
      const filtered = listRequest();
      expect(filtered.request.params.get('microsoft')).toBe('notLinked');
      filtered.flush(hybrid([ACCOUNTS[2]!]));
      await settle();
      await fixture.whenStable();

      expect(words(page.querySelector('.reg__status [role="status"]'))).toBe('1 account matches these filters. Each links at its first Microsoft sign-in, if its email matches.');
      expect(words(page.querySelector('.fmore .count'))).toBe('1');

      const asked = TestBed.createComponent(UsersPage);
      asked.componentRef.setInput('microsoft', 'notLinked');
      TestBed.tick();
      const fromAddress = listRequest();
      expect(fromAddress.request.params.get('microsoft')).toBe('notLinked');
      fromAddress.flush(hybrid([ACCOUNTS[2]!]));
    });

    it('leaves the Microsoft column out while sign-in is local and nobody is linked', async () => {
      const { page } = await render();

      expect(page.querySelector('#f-ms')).toBeNull();
      expect([...page.querySelectorAll('thead th')].map((th) => words(th))).toEqual(['Role', 'Name', 'Email', 'Status', 'Last sign-in']);
    });
  });
});
