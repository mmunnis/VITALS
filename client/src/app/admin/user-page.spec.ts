import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Title } from '@angular/platform-browser';
import { Router, provideRouter } from '@angular/router';
import type { MeResponse, UserDetail } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { CLOCK } from '../shared/dates';
import { OrganizationService } from '../shared/organization.service';
import { ToastService } from '../shared/toast.service';
import { supportDialogs, words } from '../testing';
import { ACCOUNTS, MARCUS, NOW, account, at, danaActivity, danaDetail } from './testing';
import { UserPage } from './user-page';

describe('UserPage', () => {
  const user = signal<MeResponse | null>(MARCUS);
  let http: HttpTestingController;

  beforeEach(() => {
    supportDialogs();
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

  async function settle(): Promise<void> {
    await new Promise((resolve) => setTimeout(resolve, 0));
    TestBed.tick();
  }

  /** Opens an account's page and answers its requests: the account, then its activity and whatever else it asks. */
  async function open(userName: string, detail: UserDetail | null, more: Record<string, object> = {}, edit?: string) {
    const fixture = TestBed.createComponent(UserPage);
    fixture.componentRef.setInput('userName', userName);
    fixture.componentRef.setInput('edit', edit);
    TestBed.tick();
    const request = http.expectOne(`/api/v1/users/by-name/${userName}`);
    if (detail) {
      request.flush(detail);
      await settle();
      http.expectOne((r) => r.url === `/api/v1/users/${detail.user.id}/activity` && String(r.params.get('take')) === '20').flush(more['activity'] ?? danaActivity());
      for (const [url, answer] of Object.entries(more).filter(([key]) => key.startsWith('/'))) {
        // An answer with a `status` of 400 or more is a failure.
        const status = (answer as { status?: number }).status ?? 200;
        http.expectOne(url).flush(answer, status >= 400 ? { status, statusText: 'Error' } : undefined);
      }
    } else {
      request.flush({ title: 'This user does not exist.', status: 404 }, { status: 404, statusText: 'Not Found' });
    }

    await fixture.whenStable();
    return { fixture, page: fixture.nativeElement as HTMLElement };
  }

  const cells = (page: HTMLElement) => [...page.querySelectorAll('.plate__grid .cell')].map((cell) => words(cell));

  it('is a plate with the role in its class block, and the account’s facts', async () => {
    const { page } = await open('dwhitfield', danaDetail());

    expect(words(page.querySelector('.plate__strip'))).toBe('VITALS · Account Riverton County IT Created Jan 14, 2025 by you');
    expect(words(page.querySelector('.plate__class'))).toBe('Role E R E A Editor');
    expect(words(page.querySelector('h1'))).toBe('Dana Whitfield');
    expect(words(page.querySelector('.aliases'))).toBe('Signs in as dwhitfield . Role: Editor, also Reader.');
    expect(cells(page)).toEqual(['Email dana.whitfield@riverton.example Used by Only mine', 'Status Active', 'Last sign-in Yesterday, 09:14 Oct 2, 2026']);
    expect(page.querySelector('.notice, .arch')).toBeNull();
    expect(page.querySelector('app-microsoft-panel')).toBeNull();
    expect(TestBed.inject(Title).getTitle()).toBe('Dana Whitfield · Users · VITALS');
  });

  it('lists the recent activity under the reader’s days', async () => {
    const { page } = await open('dwhitfield', danaDetail());

    const panel = page.querySelector('app-account-activity')!;
    expect(words(panel.querySelector('.panel__head'))).toBe('Recent activity 6 Every change Dana has made, newest first');
    expect([...panel.querySelectorAll('.acts__day')].map((d) => words(d))).toEqual(['Yesterday', 'Thursday, October 1', 'Monday, September 14']);
    expect(words(panel.querySelector('.act'))).toBe('16:05 Changed System Harbor HR Identity and Long description');
    expect(panel.querySelector('.act a')!.getAttribute('href')).toBe('/systems/r-harbor');
    expect(words(panel.querySelector('.panel__foot'))).toMatch(/^The 20 most recent changes, in your own time \(.+\)\. Sign-ins and everything older are in the audit log\. See all in the audit log$/);
    expect(panel.querySelector('.seeall')!.getAttribute('href')).toBe('/admin/audit?person=dwhitfield&via=account');
  });

  it('says what a missing email costs, with the address the records suggest', async () => {
    const rob = { ...danaDetail(), user: ACCOUNTS[4]!, records: [] };
    const { page } = await open('rtanaka', rob, { '/api/v1/users/u-rob/suggested-email': { email: 'rob.tanaka@riverton.example', records: [{ id: 'r-1', kind: 'system', name: 'Fleetwise Maintenance', systemName: 'Fleetwise Maintenance', role: 'owner' }] }, activity: [] });

    expect(words(page.querySelector('.notice--warn h2'))).toBe('Only mine is off for Rob');
    expect(words(page.querySelector('.notice--warn p'))).toBe('Only mine finds a person’s records by their account’s email. Without one, Rob’s dashboard can’t tell which records are Rob’s. Fleetwise Maintenance lists rob.tanaka@riverton.example for its owner, Rob Tanaka.');
    expect(cells(page)[0]).toBe('Email No email Only mine is off');
    expect(words(page.querySelector('.pempty'))).toBe('0 No changes yet Rob hasn’t changed anything in VITALS.');
  });

  it('says when your own account is the one shown, and who else can change it', async () => {
    const mine = { ...danaDetail(), user: ACCOUNTS[3]!, password: { event: 'created' as const, at: null, byId: null, byName: null }, records: [] };
    const { page } = await open('mlee', mine, { '/api/v1/administrators': [{ id: 'u-marcus', displayName: 'Marcus Lee', email: null }, { id: 'u-sam', displayName: 'Sam Whitaker', email: null }], activity: [] });

    expect(words(page.querySelector('.notice--new'))).toBe('ML Your account This is your own account You can change your name and email here. You can’t deactivate your own account or remove your own Administrator role: Sam Whitaker, the other Administrator, can.');
    expect(words(page.querySelector('.aliases .youtag'))).toBe('You');
    expect(words(page.querySelector('.plate__strip'))).toContain('Created Jan 14, 2025, when VITALS was installed');
    expect(cells(page)[0]).toBe('Email marcus.lee@riverton.example Used by Only mine and test emails');
  });

  it('says only that another Administrator can, until it knows who they are', async () => {
    const mine = { ...danaDetail(), user: ACCOUNTS[3]!, records: [] };
    const { page } = await open('mlee', mine, { '/api/v1/administrators': { title: 'Server error', status: 500 }, activity: [] });

    expect(words(page.querySelector('.notice--new p'))).toBe('You can change your name and email here. You can’t deactivate your own account or remove your own Administrator role: another Administrator can.');
  });

  it('says a deactivated account can’t sign in and that nothing was deleted', async () => {
    const alan = { ...danaDetail(), user: ACCOUNTS[0]!, records: [] };
    const { page } = await open('apierce', alan, { activity: [] });

    expect(words(page.querySelector('.arch'))).toBe('Deactivated Alan can’t sign in. Deactivated on Aug 14, 2026 by you. Nothing was deleted: records, knowledge entries and history still show Alan’s name. Reactivate the account if Alan comes back. Reactivate');
    expect(page.querySelector('.plate')!.classList).toContain('is-off');
    expect(cells(page)[1]).toBe('Status Deactivated Since Aug 14, 2026');
  });

  it('says a locked out account is locked until when', async () => {
    const tomas = { ...danaDetail(), user: ACCOUNTS[5]!, records: [] };
    const { page } = await open('treyes', tomas, { activity: [] });

    expect(cells(page)[1]).toBe('Status Locked out until 14:47 After 5 wrong passwords. Resetting the password ends it now.');
  });

  it('says when there is no such account', async () => {
    const { page } = await open('nobody', null);

    expect(words(page.querySelector('h1'))).toBe('No account is called nobody');
    expect(page.querySelector('.regmsg a')!.getAttribute('href')).toBe('/admin/users');
  });

  it('lists an account with no records, never signed in, as never', async () => {
    const grace = { ...danaDetail(), user: account({ id: 'u-grace', lastSignInAt: null }), records: [] };
    const { page } = await open('gliu', grace, { activity: [] });

    expect(cells(page)[2]).toBe('Last sign-in Never');
  });

  const actions = (page: HTMLElement) => [...page.querySelectorAll('.plate__foot .actions .btn')].map((button) => words(button));
  const click = (page: HTMLElement, text: string) => [...page.querySelectorAll<HTMLButtonElement>('button')].find((button) => words(button) === text)!.click();

  it('offers Edit, Reset password and Deactivate on someone else’s account, each in its dialog', async () => {
    const { fixture, page } = await open('dwhitfield', danaDetail());

    expect(words(page.querySelector('.plate__foot .meta'))).toBe('Changes to this account go in the audit log.');
    expect(actions(page)).toEqual(['Edit', 'Reset password', 'Deactivate']);
    click(page, 'Edit');
    await fixture.whenStable();
    expect(words(page.querySelector('app-user-dialog h2'))).toBe('Edit Dana Whitfield');

    page.querySelector<HTMLButtonElement>('app-user-dialog .modal__foot .btn')!.click();
    await fixture.whenStable();
    expect(page.querySelector('app-user-dialog')).toBeNull();
    click(page, 'Reset password');
    await fixture.whenStable();
    expect(words(page.querySelector('app-account-dialogs h2'))).toBe('Reset Dana’s password?');
  });

  it('reads the account and its activity again after a change', async () => {
    const { fixture, page } = await open('dwhitfield', danaDetail());

    click(page, 'Deactivate');
    await fixture.whenStable();
    page.querySelector<HTMLButtonElement>('app-account-dialogs [data-go]')!.click();
    http.expectOne({ method: 'GET', url: '/api/v1/users/by-name/dwhitfield' }).flush(danaDetail());
    await settle();
    http.expectOne({ method: 'PUT', url: '/api/v1/users/u-dana' }).flush({ ...danaDetail().user, isActive: false });
    await settle();

    http.expectOne('/api/v1/users/by-name/dwhitfield').flush(danaDetail({ user: { ...danaDetail().user, isActive: false, deactivated: { at: NOW.toISOString(), byId: 'u-marcus', byName: 'Marcus Lee' } } }));
    http.expectOne((r) => r.url === '/api/v1/users/u-dana/activity').flush(danaActivity());
    await fixture.whenStable();
    expect(page.querySelector('app-account-dialogs')).toBeNull();
    expect(actions(page)).toEqual(['Edit', 'Reactivate']);
    expect(words(page.querySelector('.arch__act'))).toBe('Reactivate');
    // Deactivate went with the change, so the heading has the focus.
    await settle();
    expect(document.activeElement).toBe(page.querySelector('#page-title'));
  });

  it('offers Change your password and a locked Deactivate on your own account', async () => {
    const mine = { ...danaDetail(), user: ACCOUNTS[3]!, records: [] };
    const { fixture, page } = await open('mlee', mine, { '/api/v1/administrators': [], activity: [] });
    const show = vi.spyOn(TestBed.inject(ToastService), 'show');

    expect(words(page.querySelector('.selfnote'))).toBe('You can’t deactivate your own account.');
    expect(actions(page)).toEqual(['Edit', 'Change your password', 'Deactivate']);
    const locked = page.querySelector('.btn--locked')!;
    expect(locked.getAttribute('aria-disabled')).toBe('true');
    expect(locked.getAttribute('aria-describedby')).toBe('self-why');
    click(page, 'Deactivate');
    expect(show).toHaveBeenCalledWith('You can’t deactivate your own account. Another Administrator can.');
    expect(page.querySelector('app-account-dialogs')).toBeNull();

    click(page, 'Change your password');
    await fixture.whenStable();
    expect(words(page.querySelector('app-change-password-dialog h2'))).toBe('Change your password');
  });

  it('adds a missing email from the notice, at the address the records give', async () => {
    const rob = { ...danaDetail(), user: ACCOUNTS[4]!, records: [] };
    const { fixture, page } = await open('rtanaka', rob, { '/api/v1/users/u-rob/suggested-email': { email: 'rob.tanaka@riverton.example', records: [{ id: 'r-1', kind: 'system', name: 'Fleetwise Maintenance', systemName: 'Fleetwise Maintenance', role: 'owner' }] }, activity: [] });

    click(page, 'Add Rob’s email');
    await fixture.whenStable();
    expect(document.activeElement).toBe(page.querySelector('app-user-dialog #u-email'));
    expect(words(page.querySelector('app-user-dialog .fieldnote'))).toBe('Fleetwise Maintenance lists rob.tanaka@riverton.example for its owner, Rob Tanaka. Use this address');
  });

  it('opens Edit at the email from ?edit=email, then tidies the address', async () => {
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const rob = { ...danaDetail(), user: ACCOUNTS[4]!, records: [] };
    const { page } = await open('rtanaka', rob, { '/api/v1/users/u-rob/suggested-email': { email: null, records: [] }, activity: [] }, 'email');

    expect(document.activeElement).toBe(page.querySelector('app-user-dialog #u-email'));
    expect(navigate).toHaveBeenCalledWith([], { queryParams: { edit: null }, queryParamsHandling: 'merge', replaceUrl: true });
  });

  describe('Microsoft sign-in', () => {
    const plateCells = (page: HTMLElement) => [...page.querySelectorAll('.uplate .plate__grid .cell')].map((cell) => words(cell));
    const linked = { email: 'dana.whitfield@riverton.example', objectId: '8c1f0e5a-3d27-4b91-a6e4-0f2c7d9b51e8', linkedAt: at(9, 14, 9, 2) };

    function dana(overrides: Partial<UserDetail['microsoft']> = {}, user: Partial<UserDetail['user']> = {}): UserDetail {
      return danaDetail({
        user: account({ microsoft: linked, lastSignInAt: at(10, 2, 9, 14), lastSignInWith: 'microsoft', ...user }),
        microsoft: {
          mode: 'hybrid',
          tenantName: 'Riverton County',
          lastSignInAt: at(10, 2, 9, 14),
          history: [{ at: at(9, 14, 9, 2), kind: 'linked', byId: 'u-dana', byName: 'Dana Whitfield', email: linked.email, objectId: linked.objectId, reason: null, linkedObjectId: null }],
          ...overrides,
        },
      });
    }

    it('shows the link as two jacks and a cord, when it was made, and the link history', async () => {
      const { page } = await open('dwhitfield', dana());

      expect(words(page.querySelector('.aliases'))).toBe('Signs in as dwhitfield or with Microsoft . Role: Editor, also Reader.');
      expect(plateCells(page)).toEqual(['Email dana.whitfield@riverton.example Used by Only mine, and to link Microsoft', 'Status Active', 'Last sign-in Yesterday, 09:14 With Microsoft']);
      const panel = page.querySelector('app-microsoft-panel')!;
      expect(words(panel.querySelector('.panel__head'))).toBe('Microsoft sign-in Linked');
      expect(words(panel.querySelector('.mslink__lead'))).toBe('Linked to Microsoft as dana.whitfield@riverton.example on Sep 14, 2026. Later sign-ins match on the link, not the email, so a changed email doesn’t break it.');
      expect([...panel.querySelectorAll('.jack')].map((j) => words(j))).toEqual([
        'VITALS account Editor dwhitfield dana.whitfield@riverton.example',
        'Microsoft Riverton County dana.whitfield@riverton.example Object ID 8c1f0e5a-3d27-4b91-a6e4-0f2c7d9b51e8',
      ]);
      expect(words(panel.querySelector('.cord'))).toBe('Linked');
      expect([...panel.querySelectorAll('.mslink__facts .cell')].map((c) => words(c))).toEqual([
        'Linked Sep 14, 2026, 09:02 At the first Microsoft sign-in',
        'Last Microsoft sign-in Yesterday, 09:14',
        'Signs in with Microsoft or a password Sign-in is Hybrid · Sign-in settings',
      ]);
      expect([...panel.querySelectorAll('.lhist li')].map((li) => words(li))).toEqual(['Sep 14, 09:02 Linked At Dana’s first Microsoft sign-in, matched by email dana.whitfield@riverton.example · object ID 8c1f0e5a…']);
      expect(words(panel.querySelector('.panel__foot'))).toBe('Linking and unlinking go in the audit log. Unlinking doesn’t sign Dana out. Unlink');
    });

    it('says why an account without an email can’t link, and one with an email links at its first Microsoft sign-in', async () => {
      const rob = { ...dana({ history: [], lastSignInAt: null }), user: { ...ACCOUNTS[4]!, lastSignInWith: 'password' as const } };
      const { page: robs } = await open('rtanaka', rob, { '/api/v1/users/u-rob/suggested-email': { email: null, records: [] }, activity: [] });

      const panel = robs.querySelector('app-microsoft-panel')!;
      expect(words(panel.querySelector('.panel__head'))).toBe('Microsoft sign-in Can’t link');
      expect(words(panel.querySelector('.mslink__lead'))).toBe('Not linked, and can’t be yet. Rob signs in with a password while sign-in is Hybrid. In SSO only, Rob couldn’t sign in at all.');
      expect(words(panel.querySelectorAll('.jack')[1])).toBe('Microsoft Can’t link A Microsoft sign-in is matched to an account by email, and Rob’s account has none. Add Rob’s email');
      expect(words(panel.querySelector('.lhist'))).toBe('— Nothing yet With no email, there’s nothing for Microsoft to match.');
      expect(plateCells(robs)[0]).toBe('Email No email Only mine and Microsoft sign-in are off');
    });

    it('says when an account isn’t linked yet', async () => {
      const grace = { ...dana({ history: [], lastSignInAt: null }), user: account({ id: 'u-grace', userName: 'gliu', displayName: 'Grace Liu', email: 'grace.liu@riverton.example', lastSignInAt: null }) };
      const { page } = await open('gliu', grace, { activity: [] });

      const panel = page.querySelector('app-microsoft-panel')!;
      expect(words(panel.querySelector('.mslink__lead'))).toBe('Not linked yet. It links at Grace’s first Microsoft sign-in. Grace hasn’t signed in yet.');
      expect(words(panel.querySelectorAll('.jack')[1])).toBe('Microsoft Not linked yet Links at Grace’s first Microsoft sign-in whose email is grace.liu@riverton.example .');
      expect(panel.querySelector('.panel__foot button')).toBeNull();
    });

    it('warns when a different Microsoft account tried, and unlinks after saying what that does', async () => {
      const refused = { at: at(10, 3, 8, 55), kind: 'refused' as const, byId: null, byName: 'Microsoft sign-in', email: 'dana.whitfield@riverton.example', objectId: '2b9d6a1f-0000-4000-8000-000000000000', reason: 'linkedElsewhere' as const, linkedObjectId: linked.objectId };
      const detail = dana({ history: [refused, ...dana().microsoft.history] });
      const { fixture, page } = await open('dwhitfield', detail);
      const toast = vi.spyOn(TestBed.inject(ToastService), 'show');

      const notice = page.querySelector('app-microsoft-panel .notice')!;
      expect(words(notice.querySelector('h2'))).toBe('A different Microsoft account tried to sign in as Dana today');
      expect(words(notice.querySelector('p'))).toBe(
        'At 08:55, Microsoft signed someone in as dana.whitfield@riverton.example with a new object ID, and VITALS refused, because this account is linked to another one. If Dana’s Microsoft account was replaced, unlink the old one: the new one links at Dana’s next sign-in. If not, ask whoever runs Entra about the new account.',
      );
      expect(words(page.querySelectorAll('.lhist li')[0])).toBe('Today, 08:55 Refused A different Microsoft account tried to sign in as Dana. This account is linked to object ID 8c1f0e5a… dana.whitfield@riverton.example · object ID 2b9d6a1f…');

      [...notice.querySelectorAll<HTMLButtonElement>('button')].find((b) => words(b) === 'Unlink Dana')!.click();
      await fixture.whenStable();
      const dialog = page.querySelector('app-unlink-dialog dialog')!;
      expect(words(dialog.querySelector('h2'))).toBe('Unlink Dana from Microsoft?');
      expect(words(dialog.querySelector('.modal__lede'))).toBe('Dana Whitfield’s VITALS account stops being tied to the Microsoft account dana.whitfield@riverton.example .');
      expect([...dialog.querySelectorAll('.whatlist li')].map((li) => words(li))).toEqual([
        'Dana links again at the next Microsoft sign-in , to whichever Microsoft account has the email dana.whitfield@riverton.example. Use this when that account was replaced, or linked by mistake.',
        'Dana stays signed in. To shut Dana out, deactivate the account instead.',
        'Sign-in is Hybrid, so Dana can still use a VITALS password meanwhile.',
        'The unlink goes in the audit log under your name.',
      ]);

      [...dialog.querySelectorAll<HTMLButtonElement>('button')].find((b) => words(b) === 'Unlink Dana')!.click();
      http.expectOne({ method: 'DELETE', url: '/api/v1/users/u-dana/microsoft-link' }).flush(account({ microsoft: null }));
      await settle();
      http.expectOne('/api/v1/users/by-name/dwhitfield').flush(dana({}, { microsoft: null }));
      http.expectOne((r) => r.url === '/api/v1/users/u-dana/activity').flush(danaActivity());
      await fixture.whenStable();

      expect(toast).toHaveBeenCalledWith('Dana Whitfield is unlinked from Microsoft. The next Microsoft sign-in links again.');
      expect(page.querySelector('app-unlink-dialog')).toBeNull();
      expect(words(page.querySelector('app-microsoft-panel .panel__head'))).toBe('Microsoft sign-in Not linked');
    });
  });
});
