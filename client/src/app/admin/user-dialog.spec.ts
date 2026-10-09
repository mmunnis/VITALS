import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import type { UserSummary } from '../api/types';
import { ToastService } from '../shared/toast.service';
import { supportDialogs, words } from '../testing';
import { ACCOUNTS, account, danaDetail } from './testing';
import { UserDialog, suggestedUserName } from './user-dialog';

describe('suggestedUserName', () => {
  it('is the first initial and the surname, in plain small letters', () => {
    expect(suggestedUserName('Grace Liu')).toBe('gliu');
    expect(suggestedUserName('  Tomás   Reyes ')).toBe('treyes');
    expect(suggestedUserName('Mary Kate O’Neil')).toBe('moneil');
    expect(suggestedUserName('Cher')).toBe('cher');
    expect(suggestedUserName('')).toBe('');
  });
});

describe('UserDialog', () => {
  let http: HttpTestingController;
  const show = vi.fn();

  beforeEach(() => {
    supportDialogs();
    show.mockClear();
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([]), { provide: ToastService, useValue: { show } }] });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  async function settle(): Promise<void> {
    await new Promise((resolve) => setTimeout(resolve, 0));
    TestBed.tick();
  }

  async function open(inputs: { user?: UserSummary; self?: boolean; focus?: 'name' | 'email'; suggestion?: { lead: string; email: string; tail: string } } = {}) {
    const fixture = TestBed.createComponent(UserDialog);
    for (const [key, value] of Object.entries(inputs)) {
      fixture.componentRef.setInput(key, value);
    }

    const saved = vi.fn();
    const closed = vi.fn();
    fixture.componentInstance.saved.subscribe(saved);
    fixture.componentInstance.closed.subscribe(closed);
    await fixture.whenStable();
    await settle();
    const page = fixture.nativeElement as HTMLElement;
    return { fixture, page, saved, closed, dialog: page.querySelector('dialog')! };
  }

  function type(page: HTMLElement, id: string, value: string): void {
    const input = page.querySelector<HTMLInputElement>(`#${id}`)!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
  }

  function pick(page: HTMLElement, role: string): void {
    const radio = page.querySelector<HTMLInputElement>(`#u-role-${role}`)!;
    radio.checked = true;
    radio.dispatchEvent(new Event('change'));
  }

  const submit = (page: HTMLElement) => page.querySelector('form')!.dispatchEvent(new Event('submit'));
  const plates = (page: HTMLElement) => [...page.querySelectorAll('.rplate')].map((plate) => `${words(plate)}${plate.classList.contains('is-incl') ? ' [included]' : ''}${plate.querySelector('input')!.disabled ? ' [locked]' : ''}`);

  it('opens on the name, suggests a user name from it, and starts as a Reader', async () => {
    const { fixture, page, dialog } = await open();

    expect(dialog.open).toBe(true);
    expect(words(page.querySelector('h2'))).toBe('New user');
    expect(document.activeElement).toBe(page.querySelector('#u-name'));
    type(page, 'u-name', 'Grace Liu');
    await fixture.whenStable();
    expect(page.querySelector<HTMLInputElement>('#u-user')!.value).toBe('gliu');
    expect(plates(page)).toEqual([
      'R E A Reader Included Reads every record and knowledge entry, searches, and exports.',
      'R E A Editor Included Also adds and edits records and knowledge, marks reviews, and acknowledges reminders.',
      'R E A Administrator Also manages accounts, lookups, settings, templates and reminders.',
    ]);
    expect(page.querySelector<HTMLInputElement>('#u-role-Reader')!.checked).toBe(true);
    expect(words(page.querySelector('.modal__foot'))).toBe('VITALS makes a password for them and shows it to you once. Cancel Create account');
  });

  it('keeps a user name typed by hand, and marks the roles a higher one includes', async () => {
    const { fixture, page } = await open();

    type(page, 'u-user', 'grace');
    type(page, 'u-name', 'Grace Liu');
    pick(page, 'Administrator');
    await fixture.whenStable();

    expect(page.querySelector<HTMLInputElement>('#u-user')!.value).toBe('grace');
    expect(plates(page).map((plate) => plate.endsWith('[included]'))).toEqual([true, true, false]);
  });

  it('says what having no email costs once the email is left empty', async () => {
    const { fixture, page } = await open();

    type(page, 'u-name', 'Grace Liu');
    type(page, 'u-email', '');
    await fixture.whenStable();

    expect(words(page.querySelector('.fieldnote'))).toBe('Without an email, Only mine will be off for Grace. You can add one later.');
  });

  it('creates the account with its roles, and shows the password VITALS made once', async () => {
    const { fixture, page, saved, dialog } = await open();

    type(page, 'u-name', 'Grace Liu');
    type(page, 'u-email', ' grace.liu@riverton.example ');
    pick(page, 'Editor');
    submit(page);
    await fixture.whenStable();
    expect(words(page.querySelector('[type=submit]'))).toBe('Creating…');
    const request = http.expectOne({ method: 'POST', url: '/api/v1/users' });
    expect(request.request.body).toEqual({ userName: 'gliu', displayName: 'Grace Liu', email: 'grace.liu@riverton.example', roles: ['Reader', 'Editor'] });
    request.flush({ id: 'u-grace', userName: 'gliu', displayName: 'Grace Liu', email: 'grace.liu@riverton.example', roles: ['Reader', 'Editor'], isActive: true, lockedOutUntil: null, lastSignInAt: null, password: 'Tidal-ferry-cobalt-47' });
    await fixture.whenStable();
    await settle();

    expect(words(page.querySelector('h2'))).toBe('Account created');
    expect(words(page.querySelector('.done'))).toBe('Grace Liu can sign in now Grace signs in as gliu .');
    expect(words(page.querySelector('.once'))).toBe('Password Shown once Tidal-ferry-cobalt-47 Copy');
    expect(words(page.querySelector('.oncelist'))).toContain('Give it to Grace in person or read it out by phone.');
    expect(page.querySelector('.modal__foot a')!.getAttribute('href')).toBe('/admin/users/gliu');
    expect(words(page.querySelector('.modal__foot'))).toBe('Open Grace’s account Done');
    expect(document.activeElement).toBe(page.querySelector('.once .btn'));
    expect(saved).toHaveBeenCalledWith(expect.objectContaining({ id: 'u-grace', userName: 'gliu' }));
    expect(saved.mock.calls[0]![0]).not.toHaveProperty('password');
    const escape = new Event('cancel', { cancelable: true });
    dialog.dispatchEvent(escape);
    expect(escape.defaultPrevented).toBe(true);
    expect(words(page.querySelector('.once .btn'))).toBe('Copy');
    expect(page.querySelector('.once .btn')!.getAttribute('aria-describedby')).toBe('pw-k pw-v');

    page.querySelector<HTMLButtonElement>('.modal__foot .btn--primary')!.click();
    await fixture.whenStable();
    expect(dialog.open).toBe(false);
    expect(page.querySelector('.once')).toBeNull();
  });

  it('copies the password, and says where not to paste it', async () => {
    const writeText = vi.fn().mockResolvedValue(undefined);
    Object.defineProperty(navigator, 'clipboard', { value: { writeText }, configurable: true });
    const { fixture, page } = await open();
    type(page, 'u-name', 'Grace Liu');
    submit(page);
    http.expectOne('/api/v1/users').flush({ ...ACCOUNTS[2], password: 'Tidal-ferry-cobalt-47' });
    await fixture.whenStable();

    page.querySelector<HTMLButtonElement>('.once .btn')!.click();
    await settle();
    await fixture.whenStable();

    expect(writeText).toHaveBeenCalledWith('Tidal-ferry-cobalt-47');
    expect(show).toHaveBeenCalledWith('Password copied. Paste it somewhere private, not into an email.');
    expect(words(page.querySelector('.once .btn'))).toBe('Copied');
  });

  it('keeps a new account’s password on screen until Done, and says so when VITALS didn’t send one', async () => {
    const { fixture, page, saved, dialog } = await open();

    type(page, 'u-name', 'Grace Liu');
    submit(page);
    http.expectOne('/api/v1/users').flush({ ...ACCOUNTS[2]!, password: null });
    await settle();
    await fixture.whenStable();

    expect(saved).toHaveBeenCalled();
    expect(page.querySelector('.once')).toBeNull();
    expect(words(page.querySelector('.dlg-err'))).toBe('Grace Liu’s account was made, but VITALS didn’t send its password, so it can’t be shown. Reset the password from the account’s page.');
    expect(dialog.open).toBe(true);
  });

  it('checks the name, user name and email before asking the API', async () => {
    const { fixture, page } = await open();

    submit(page);
    await fixture.whenStable();
    await settle();
    expect(words(page.querySelector('#u-name-err'))).toBe('Enter a name.');
    expect(document.activeElement).toBe(page.querySelector('#u-name'));

    type(page, 'u-name', 'Grace Liu');
    type(page, 'u-email', 'grace at riverton');
    submit(page);
    await fixture.whenStable();
    await settle();
    expect(page.querySelector('#u-name-err')).toBeNull();
    expect(words(page.querySelector('#u-email-err'))).toBe('Enter an email address like name@example.org.');
    expect(page.querySelector('#u-email')!.getAttribute('aria-invalid')).toBe('true');
    expect(document.activeElement).toBe(page.querySelector('#u-email'));
  });

  it('puts an address another account uses on the email, and a user name taken on the user name', async () => {
    const { fixture, page, dialog } = await open();

    type(page, 'u-name', 'Lena Brooks');
    type(page, 'u-email', 'Lena.Brooks@Riverton.example');
    submit(page);
    const taken = 'Lena Brooks’s account already uses lena.brooks@riverton.example. Capitals don’t count: each account needs its own address.';
    http.expectOne('/api/v1/users').flush({ title: 'One or more validation errors occurred.', status: 400, errors: { email: [taken] } }, { status: 400, statusText: 'Bad Request' });
    await fixture.whenStable();
    await settle();
    expect(words(page.querySelector('#u-email-err'))).toBe(taken);
    expect(document.activeElement).toBe(page.querySelector('#u-email'));
    expect(dialog.open).toBe(true);

    type(page, 'u-email', '');
    submit(page);
    http.expectOne('/api/v1/users').flush({ title: 'A user named lbrooks already exists.', status: 409 }, { status: 409, statusText: 'Conflict' });
    await fixture.whenStable();
    await settle();
    expect(words(page.querySelector('#u-user-err'))).toBe('A user named lbrooks already exists.');
    expect(document.activeElement).toBe(page.querySelector('#u-user'));
  });

  it('edits an account: its user name is fixed, and the rest is saved as it is', async () => {
    const { fixture, page, saved, closed, dialog } = await open({ user: account() });

    expect(words(page.querySelector('h2'))).toBe('Edit Dana Whitfield');
    expect(words(page.querySelector('.fixed'))).toBe('dwhitfield');
    expect(page.querySelector('#u-user')).toBeNull();
    expect(page.querySelector<HTMLInputElement>('#u-name')!.value).toBe('Dana Whitfield');
    expect(page.querySelector<HTMLInputElement>('#u-email')!.value).toBe('dana.whitfield@riverton.example');
    expect(page.querySelector<HTMLInputElement>('#u-role-Editor')!.checked).toBe(true);
    expect(words(page.querySelector('.modal__foot'))).toBe('Cancel Save changes');

    type(page, 'u-name', 'Dana Whitfield-Ross');
    pick(page, 'Reader');
    submit(page);
    // Read again first: only what changed here is changed (another Administrator's new email for Dana stays).
    http.expectOne({ method: 'GET', url: '/api/v1/users/by-name/dwhitfield' }).flush(danaDetail({ user: account({ email: 'dana.w@riverton.example' }) }));
    await settle();
    const request = http.expectOne({ method: 'PUT', url: '/api/v1/users/u-dana' });
    expect(request.request.body).toEqual({ displayName: 'Dana Whitfield-Ross', email: 'dana.w@riverton.example', roles: ['Reader'], isActive: true });
    request.flush(account({ displayName: 'Dana Whitfield-Ross', roles: ['Reader'] }));
    await settle();
    await fixture.whenStable();

    expect(saved).toHaveBeenCalled();
    expect(show).toHaveBeenCalledWith('Saved Dana Whitfield-Ross’s account.');
    expect(dialog.open).toBe(false);
    expect(closed).toHaveBeenCalled();
  });

  it('locks your own Administrator role', async () => {
    const { page } = await open({ user: ACCOUNTS[3], self: true });

    expect(plates(page).map((plate) => [plate.endsWith('[included] [locked]'), plate.endsWith('[locked]')])).toEqual([
      [true, true],
      [true, true],
      [false, false],
    ]);
    expect(page.querySelector<HTMLInputElement>('#u-role-Administrator')!.checked).toBe(true);
    expect(words(page.querySelector('.selfnote'))).toBe('You can’t remove your own Administrator role. Another Administrator can.');
  });

  it('opens at the email with the address the records give, ready to use', async () => {
    const { fixture, page } = await open({ user: ACCOUNTS[4], focus: 'email', suggestion: { lead: 'Fleetwise Maintenance lists ', email: 'rob.tanaka@riverton.example', tail: ' for its owner, Rob Tanaka' } });

    expect(document.activeElement).toBe(page.querySelector('#u-email'));
    expect(words(page.querySelector('.fieldnote'))).toBe('Fleetwise Maintenance lists rob.tanaka@riverton.example for its owner, Rob Tanaka. Use this address');
    page.querySelector<HTMLButtonElement>('.fieldnote .linkbtn')!.click();
    await fixture.whenStable();
    await settle();

    expect(page.querySelector<HTMLInputElement>('#u-email')!.value).toBe('rob.tanaka@riverton.example');
    expect(page.querySelector('.fieldnote')).toBeNull();
  });

  it('shows a refusal it can’t put on a field above the form', async () => {
    const { fixture, page } = await open({ user: ACCOUNTS[3], self: true });

    submit(page);
    http.expectOne('/api/v1/users/by-name/mlee').flush(danaDetail({ user: ACCOUNTS[3]! }));
    await settle();
    http.expectOne('/api/v1/users/u-marcus').flush({ title: 'Someone else changed this user. Reload and try again.', status: 409 }, { status: 409, statusText: 'Conflict' });
    await settle();
    await fixture.whenStable();

    expect(words(page.querySelector('.dlg-err'))).toBe('Someone else changed this user. Reload and try again.');
  });
});
