import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import type { SignInSettings } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { CLOCK } from '../shared/dates';
import { ToastService } from '../shared/toast.service';
import { supportDialogs, words } from '../testing';
import { SignInPage } from './sign-in-page';
import { MARCUS, NOW, SIGN_IN_ACCOUNTS, signInSettings } from './testing';

const URL = '/api/v1/settings/sign-in';
const TEST = '/api/v1/settings/sign-in/test';

describe('the Sign-in page', () => {
  let http: HttpTestingController;
  const signOut = vi.fn();
  const startMicrosoft = vi.fn();

  beforeEach(() => {
    supportDialogs();
    signOut.mockReset().mockResolvedValue(undefined);
    startMicrosoft.mockReset();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: CLOCK, useValue: () => NOW },
        { provide: AuthService, useValue: { user: signal(MARCUS), signOut, startMicrosoft } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  async function open(settings: SignInSettings = signInSettings()) {
    const fixture = TestBed.createComponent(SignInPage);
    http.expectOne(URL).flush(settings);
    await fixture.whenStable();
    const toast = vi.spyOn(TestBed.inject(ToastService), 'show');
    return { fixture, page: fixture.nativeElement as HTMLElement, toast };
  }

  function type(page: HTMLElement, selector: string, value: string, change = false): void {
    const input = page.querySelector<HTMLInputElement>(selector)!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
    if (change) {
      input.dispatchEvent(new Event('change'));
    }
  }

  function button(page: HTMLElement, name: string): HTMLButtonElement {
    return [...page.querySelectorAll<HTMLButtonElement>('button')].find((b) => words(b) === name)!;
  }

  function mode(page: HTMLElement, value: string): HTMLInputElement {
    return page.querySelector<HTMLInputElement>(`input[name="mode"][value="${value}"]`)!;
  }

  it('shows the mode in use, the Entra app with its secret only as set, the groups and how sign-in stands', async () => {
    const { page } = await open();

    expect(words(page.querySelector('h1'))).toBe('Sign-in');
    expect([...page.querySelectorAll('.page-head .actions a')].map((a) => [words(a), a.getAttribute('href')])).toEqual([
      ['Sign-in activity', '/admin/audit?area=signIn'],
      ['Users', '/admin/users'],
    ]);
    expect(mode(page, 'hybrid').checked).toBe(true);
    expect([...page.querySelectorAll('.mplate b')].map(words)).toEqual(['Local', 'Hybrid In use', 'SSO only']);
    expect(page.querySelector('.mplate__need')).toBeNull();
    expect(page.querySelector<HTMLInputElement>('#tenant')!.value).toBe('4d1c7a2e-9b3f-4e8a-a6d2-71f0c5b38e94');
    expect(page.querySelector<HTMLInputElement>('#tenant-name')!.value).toBe('Riverton County');
    expect(page.querySelector<HTMLInputElement>('#client')!.value).toBe('5b7e2c91-0d4a-4f6b-8e13-c2a9f7d6041b');
    expect(page.querySelector('#secret-new')).toBeNull();
    expect(words(page.querySelector('.pwset'))).toBe('Secret set Added Sep 30, 2026 by you Replace');
    expect(page.querySelector<HTMLInputElement>('#redirect')!.value).toBe('https://vitals.riverton.example/signin-oidc');
    expect([...page.querySelectorAll<HTMLInputElement>('app-allowed-groups input')].map((i) => i.value)).toEqual(['3f2a9c1e-7b44-4d0e-9a51-8c6e2f17b3d0', 'IT staff (all)', 'e8b1d4a7-2c90-4f3e-b6a8-15d73e9c0f42', 'IT contractors']);
    expect(page.querySelector('app-sign-in-effect .whatnext')).toBeNull();
    expect(words(page.querySelector('.savebar__status'))).toBe('No unsaved changes');

    const status = page.querySelector('app-sign-in-status')!;
    expect(words(status.querySelector('.splate__head'))).toBe('Hybrid Sign-in mode Microsoft and passwords Anyone with a VITALS account can use either.');
    expect([...status.querySelectorAll('dl > div')].map(words)).toEqual([
      'Microsoft Riverton County Tenant 4d1c7a2e…',
      'Linked 7 of 11 active accounts E E R R E A E R E A R Linked Not yet Can’t link: no email Not linked yet: Grace Liu, Jordan Castillo, Rob Tanaka and Tomás Reyes. See who isn’t linked',
      'Admin\u00adistrators 2 of 2 linked Marcus Lee and Sam Whitaker',
      'Last Microsoft sign-in Today, 08:12 Marcus Lee',
      'Refused, 7 days 2 No VITALS account: 1 · Not in an allowed group: 1. Each is logged with the Microsoft account it named.',
    ]);
    expect(status.querySelectorAll('.lcells i.on')).toHaveLength(7);
    expect(status.querySelectorAll('.lcells i.no')).toHaveLength(1);
    expect(status.querySelector('dl a')!.getAttribute('href')).toBe('/admin/users?microsoft=notLinked');
  });

  it('says what saving SSO only does, and saves it with the version read and the secret kept', async () => {
    const { page, fixture, toast } = await open();

    mode(page, 'sso').click();
    await fixture.whenStable();

    expect(words(page.querySelector('.whatnext__k'))).toBe('When you save Hybrid to SSO only');
    expect([...page.querySelectorAll('.whatlist li')].map((li) => li.textContent!.replace(/\s+/g, ' ').trim())).toEqual([
      'Passwords stop working for everyone except Administrators. Marcus Lee and Sam Whitaker keep theirs, behind a small “Sign in with a VITALS password” link, and every use is audited.',
      '7 of 11 active accounts are linked. The others link at their first Microsoft sign-in, matched by email: Grace Liu, Jordan Castillo and Tomás Reyes.',
      'Rob Tanaka has no email, so their Microsoft account can’t be matched to their VITALS account. They can’t sign in at all until their account has one. Open Rob’s account',
      'Nobody is signed out. People already signed in keep their session until it ends.',
    ]);
    expect(page.querySelector('.whatlist a')!.getAttribute('href')).toBe('/admin/users/rtanaka');
    expect(words(page.querySelector('.savebar__status'))).toBe('Unsaved changes Sign-in mode');

    page.querySelector('form')!.dispatchEvent(new Event('submit'));
    const put = http.expectOne({ method: 'PUT', url: URL });
    expect(put.request.body).toEqual({
      mode: 'sso',
      tenantId: '4d1c7a2e-9b3f-4e8a-a6d2-71f0c5b38e94',
      tenantName: 'Riverton County',
      clientId: '5b7e2c91-0d4a-4f6b-8e13-c2a9f7d6041b',
      clientSecret: null,
      allowedGroups: [
        { id: '3f2a9c1e-7b44-4d0e-9a51-8c6e2f17b3d0', name: 'IT staff (all)' },
        { id: 'e8b1d4a7-2c90-4f3e-b6a8-15d73e9c0f42', name: 'IT contractors' },
      ],
      expectedVersion: 4,
    });
    put.flush(signInSettings({ mode: 'sso', version: 5 }));
    await fixture.whenStable();

    expect(toast).toHaveBeenCalledWith('Saved. Sign-in is now SSO only, on every server, from the next sign-in.');
    expect(words(page.querySelector('.savebar__status'))).toBe('No unsaved changes');
    expect([...page.querySelectorAll('.mplate b')].map(words)).toEqual(['Local', 'Hybrid', 'SSO only In use']);
  });

  it('refuses SSO only until an Administrator has signed in with Microsoft, and offers to do it', async () => {
    const unlinked = SIGN_IN_ACCOUNTS.map((a) => ({ ...a, linked: a.role === 'Administrator' ? false : a.linked }));
    const { page, fixture, toast } = await open(signInSettings({ status: { ...signInSettings().status, accounts: unlinked } }));

    mode(page, 'sso').click();
    await fixture.whenStable();

    const lock = page.querySelector('app-sign-in-effect .notice')!;
    expect(words(lock.querySelector('h2'))).toBe('SSO only can’t be turned on yet');
    expect(words(lock.querySelector('.notice__txt p'))).toBe(
      'Before passwords stop for everyone else, an Administrator has to show that Microsoft sign-in works by signing in with it. Neither Administrator has yet. Sign out, sign in with Microsoft, then come back and choose SSO only.',
    );
    expect([...lock.querySelectorAll('.whochip')].map(words)).toEqual(['ML Marcus Lee (you) Not linked', 'SW Sam Whitaker Not linked']);
    expect(words(page.querySelector('.savebar__status'))).toBe('Unsaved changes Sign-in mode SSO only can’t be saved yet');

    page.querySelector('form')!.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    expect(toast).toHaveBeenCalledWith('Not saved. SSO only needs an Administrator who has signed in with Microsoft.');
    http.expectNone({ method: 'PUT', url: URL });

    button(page, 'Sign out and sign in with Microsoft').click();
    await vi.waitFor(() => expect(startMicrosoft).toHaveBeenCalledWith('/admin/sign-in'));
    expect(signOut).toHaveBeenCalled();
  });

  it('replaces the secret only when a new one is pasted', async () => {
    const { page, fixture } = await open();

    button(page, 'Replace').click();
    await fixture.whenStable();
    expect(document.activeElement).toBe(page.querySelector('#secret-new'));
    expect(words(page.querySelector('#secret-hint'))).toBe('Entra shows a new secret’s Value once, beside its Secret ID. Paste the Value.');
    type(page, '#secret-new', 'abc8Q~new-secret');
    await fixture.whenStable();
    expect(words(page.querySelector('.savebar__status'))).toBe('Unsaved changes Client secret');

    page.querySelector('form')!.dispatchEvent(new Event('submit'));
    const put = http.expectOne({ method: 'PUT', url: URL });
    expect(put.request.body.clientSecret).toBe('abc8Q~new-secret');
    put.flush(signInSettings({ version: 5 }));
    await fixture.whenStable();

    expect(page.querySelector('#secret-new')).toBeNull();
  });

  it('checks each group as it is left, and adds and removes groups', async () => {
    const { page, fixture, toast } = await open();

    button(page, 'Add a group').click();
    await fixture.whenStable();
    const added = page.querySelectorAll<HTMLInputElement>('app-allowed-groups input[data-g]')[2]!;
    expect(document.activeElement).toBe(added);
    type(page, 'app-allowed-groups input[data-g="2"]', 'IT Operations on-call', true);
    await fixture.whenStable();

    expect(words(page.querySelector('#g-err-2'))).toBe('That looks like a name. Use the group’s Object ID from Entra: 36 letters, numbers and dashes.');
    expect(page.querySelector('app-allowed-groups input[data-g="2"]')!.getAttribute('aria-invalid')).toBe('true');

    page.querySelector('form')!.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    http.expectNone({ method: 'PUT', url: URL });

    page.querySelector<HTMLButtonElement>('app-allowed-groups button[aria-label="Remove IT staff (all)"]')!.click();
    await fixture.whenStable();
    expect(toast).toHaveBeenCalledWith('Removed IT staff (all). It leaves the list when you save.');
    expect(page.querySelectorAll('app-allowed-groups tbody tr')).toHaveLength(2);
  });

  it('tests the connection with the IDs on the page, saved or not', async () => {
    const { page, fixture } = await open();
    type(page, '#client', '5b7e2c91-0d4a-4f6b-8e13-c2a9f7d6041c');
    await fixture.whenStable();

    button(page, 'Test the connection').click();
    const test = http.expectOne({ method: 'POST', url: TEST });
    expect(test.request.body).toEqual({ tenantId: '4d1c7a2e-9b3f-4e8a-a6d2-71f0c5b38e94', clientId: '5b7e2c91-0d4a-4f6b-8e13-c2a9f7d6041c' });
    test.flush({
      outcome: 'clientNotFound',
      server: 'vitals-app-01',
      at: NOW.toISOString(),
      authority: 'login.microsoftonline.com',
      tenantId: '4d1c7a2e-9b3f-4e8a-a6d2-71f0c5b38e94',
      tenantName: 'Riverton County',
      address: 'https://login.microsoftonline.com/4d1c7a2e-9b3f-4e8a-a6d2-71f0c5b38e94/v2.0/.well-known/openid-configuration',
      said: 'AADSTS700016: Application with identifier was not found.',
    });
    await fixture.whenStable();

    expect(words(page.querySelector('.testres'))).toBe(
      'Microsoft doesn’t know this client ID in Riverton County The tenant is right: its sign-in details loaded. Check the client ID against “Application (client) ID” on the app registration’s Overview page, and that the app is in this tenant. Tenant · Riverton County Client ID · not found AADSTS700016: Application with identifier was not found.',
    );

    type(page, '#tenant', '');
    await fixture.whenStable();
    button(page, 'Test the connection').click();
    await fixture.whenStable();
    expect(words(page.querySelector('.testres'))).toBe('Fill in the tenant ID and client ID first The test asks Microsoft about both.');
  });

  it('puts the API’s refusals on their fields, and offers the saved settings after a conflict', async () => {
    const { page, fixture } = await open();
    type(page, '#tenant-name', 'Riverton');

    page.querySelector('form')!.dispatchEvent(new Event('submit'));
    http.expectOne({ method: 'PUT', url: URL }).flush(
      { title: 'One or more validation errors occurred.', status: 400, errors: { clientSecret: ['The tenant or client ID changed, so paste the client secret again.'], 'allowedGroups[1].id': ['This group is already in the list.'] } },
      { status: 400, statusText: 'Bad Request' },
    );
    await fixture.whenStable();

    expect(words(page.querySelector('#secret-err'))).toBe('The tenant or client ID changed, so paste the client secret again.');
    expect(words(page.querySelector('#g-err-1'))).toBe('This group is already in the list.');
    expect(document.activeElement).toBe(page.querySelector('#sn-unsaved'));

    page.querySelector('form')!.dispatchEvent(new Event('submit'));
    http.expectOne({ method: 'PUT', url: URL }).flush({ title: 'Someone else changed the sign-in settings. Reload them and try again.', status: 409, currentVersion: 5 }, { status: 409, statusText: 'Conflict' });
    await fixture.whenStable();

    button(page, 'Load the saved settings').click();
    http.expectOne(URL).flush(signInSettings({ version: 5 }));
    await fixture.whenStable();
    expect(page.querySelector<HTMLInputElement>('#tenant-name')!.value).toBe('Riverton County');
  });

  it('waits for Microsoft Entra ID before Hybrid or SSO only can be chosen', async () => {
    const { page } = await open(
      signInSettings({ mode: 'local', tenantId: null, tenantName: null, clientId: null, clientSecret: { set: false, changedAt: null, changedById: null, changedByName: null }, allowedGroups: [], microsoftReady: false }),
    );

    expect(mode(page, 'hybrid').disabled).toBe(true);
    expect(mode(page, 'sso').disabled).toBe(true);
    expect([...page.querySelectorAll('.mplate__need')].map(words)).toEqual(['Fill in Microsoft Entra ID (02) first.', 'Fill in Microsoft Entra ID (02) first.']);
    expect(page.querySelector('#secret-new')).not.toBeNull();
    expect(words(page.querySelector('app-allowed-groups .gempty'))).toBe('No groups. Anyone with an active VITALS account can sign in with Microsoft. Add a group');
    const status = page.querySelector('app-sign-in-status')!;
    expect(words(status.querySelector('.splate__txt'))).toBe('Passwords only Microsoft sign-in isn’t set up. Fill in Microsoft Entra ID, test it, then choose Hybrid.');
    expect([...status.querySelectorAll('dl > div')].map(words)).toEqual(['Microsoft Not set up', 'Accounts 11 active They link to Microsoft one by one, at each person’s first Microsoft sign-in.']);
  });

  it('shows what the configuration sets as read-only, and saves nothing when it sets everything', async () => {
    const { page } = await open(signInSettings({ configured: ['mode', 'tenantId', 'tenantName', 'clientId', 'clientSecret', 'allowedGroups'] }));

    expect(words(page.querySelector('#sn-config'))).toBe('Sign-in comes from the server’s configuration');
    expect(mode(page, 'local').disabled).toBe(true);
    expect(page.querySelector<HTMLInputElement>('#tenant')!.readOnly).toBe(true);
    expect([...page.querySelectorAll('.cfgkey')].map(words)).toEqual(['Auth:Mode', 'Auth:Entra:TenantId', 'Auth:Entra:ClientId', 'Auth:Entra:ClientSecret', 'Auth:Entra:AllowedGroups']);
    expect(words(page.querySelector('.pwset'))).toBe('Secret set In the server’s configuration');
    expect(page.querySelector('.savebar')).toBeNull();
    expect(page.querySelector('app-allowed-groups button')).toBeNull();
    expect(button(page, 'Test the connection')).toBeDefined();
  });
});
