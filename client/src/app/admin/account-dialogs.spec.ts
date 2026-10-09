import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import type { UserDetail } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { CLOCK } from '../shared/dates';
import { ToastService } from '../shared/toast.service';
import { supportDialogs, words } from '../testing';
import { type AccountDialogKind, AccountDialogs } from './account-dialogs';
import { ACCOUNTS, MARCUS, NOW, danaDetail } from './testing';

describe('AccountDialogs', () => {
  let http: HttpTestingController;
  const show = vi.fn();

  beforeEach(() => {
    supportDialogs();
    show.mockClear();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: CLOCK, useValue: () => NOW },
        { provide: AuthService, useValue: { user: signal(MARCUS) } },
        { provide: ToastService, useValue: { show } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  async function settle(): Promise<void> {
    await new Promise((resolve) => setTimeout(resolve, 0));
    TestBed.tick();
  }

  async function open(kind: AccountDialogKind, account: UserDetail = danaDetail()) {
    const fixture = TestBed.createComponent(AccountDialogs);
    fixture.componentRef.setInput('kind', kind);
    fixture.componentRef.setInput('account', account);
    const changed = vi.fn();
    const closed = vi.fn();
    fixture.componentInstance.changed.subscribe(changed);
    fixture.componentInstance.closed.subscribe(closed);
    await fixture.whenStable();
    await settle();
    const page = fixture.nativeElement as HTMLElement;
    return { fixture, page, changed, closed, dialog: page.querySelector('dialog')! };
  }

  const go = (page: HTMLElement) => page.querySelector<HTMLButtonElement>('[data-go]')!.click();
  const items = (page: HTMLElement) => [...page.querySelectorAll('.whatlist li')].map((li) => words(li));
  const alan = (): UserDetail => danaDetail({ user: ACCOUNTS[0]!, records: [] });

  it('says what a reset does before it’s done', async () => {
    const { page, dialog } = await open('reset');

    expect(dialog.open).toBe(true);
    expect(words(page.querySelector('h2'))).toBe('Reset Dana’s password?');
    expect(words(page.querySelector('.modal__lede'))).toBe('Dana Whitfield gets a new password, and the old one stops working.');
    expect(items(page)).toEqual([
      'VITALS makes the new password and shows it to you once, to pass on.',
      'Dana is signed out everywhere, straight away.',
      'A lockout after wrong passwords ends too.',
      'The reset goes in the audit log under your name.',
    ]);
    expect(document.activeElement).toBe(page.querySelector('[data-go]'));
  });

  it('resets the password and shows the new one once, recorded under your name', async () => {
    const { fixture, page, changed, closed, dialog } = await open('reset');

    go(page);
    await fixture.whenStable();
    expect(words(page.querySelector('[data-go]'))).toBe('Resetting…');
    http.expectOne({ method: 'POST', url: '/api/v1/users/u-dana/reset-password' }).flush({ password: 'Maple-signal-quarry-82' });
    await fixture.whenStable();
    await settle();

    expect(words(page.querySelector('h2'))).toBe('New password for Dana');
    expect(words(page.querySelector('.done'))).toBe('Dana’s password is reset Dana was signed out everywhere, and signs in as dwhitfield .');
    expect(words(page.querySelector('.once'))).toBe('New password Shown once Maple-signal-quarry-82 Copy');
    expect(words(page.querySelector('.audited'))).toBe('Recorded in the audit log: today at 14:32, by Marcus Lee.');
    expect(words(page.querySelector('.modal__foot'))).toBe('Done');
    expect(document.activeElement).toBe(page.querySelector('.once .btn'));
    expect(changed).not.toHaveBeenCalled();
    const escape = new Event('cancel', { cancelable: true });
    dialog.dispatchEvent(escape);
    expect(escape.defaultPrevented).toBe(true);

    page.querySelector<HTMLButtonElement>('.modal__foot .btn')!.click();
    await fixture.whenStable();
    expect(dialog.open).toBe(false);
    expect(changed).toHaveBeenCalled();
    expect(closed).toHaveBeenCalled();
    expect(page.textContent).not.toContain('Maple-signal-quarry-82');
  });

  it('says so when VITALS didn’t send the password it made', async () => {
    const { fixture, page } = await open('reset');

    go(page);
    http.expectOne('/api/v1/users/u-dana/reset-password').flush({ password: null });
    await fixture.whenStable();

    expect(words(page.querySelector('.dlg-err'))).toBe('VITALS made a new password but didn’t send it, so it can’t be shown. Reset the password again.');
    expect(page.querySelector('.once')).toBeNull();
  });

  it('says why a reset failed, and stays open', async () => {
    const { fixture, page, dialog } = await open('reset');

    go(page);
    http.expectOne('/api/v1/users/u-dana/reset-password').flush({ title: 'This user does not exist.', status: 404 }, { status: 404, statusText: 'Not Found' });
    await fixture.whenStable();

    expect(words(page.querySelector('.dlg-err'))).toBe('This user does not exist.');
    expect(dialog.open).toBe(true);
  });

  it('says what deactivating does, starting on Cancel, with the records whose reminders still go to the account', async () => {
    const { page } = await open('deactivate');

    expect(words(page.querySelector('h2'))).toBe('Deactivate Dana Whitfield?');
    expect(items(page)).toEqual([
      'Dana can’t sign in , and is signed out everywhere straight away.',
      'Nothing is deleted. Records, knowledge entries and history keep Dana’s name.',
      'Dana owns Harbor HR . Its reminders still go to dana.whitfield@riverton.example until it gets a new owner.',
      'You can reactivate the account at any time.',
    ]);
    expect(page.querySelector('.is-warn a')!.getAttribute('href')).toBe('/systems/r-harbor');
    expect(document.activeElement).toBe(page.querySelector('[data-cancel]'));
    expect(words(page.querySelector('.modal__foot'))).toBe('Cancel Deactivate Dana');
  });

  it('names every record owned when there are several', async () => {
    const detail = danaDetail();
    const { page } = await open('deactivate', { ...detail, records: [...detail.records.map((r) => ({ ...r, roles: ['owner' as const] }))] });

    expect(words(page.querySelector('.is-warn'))).toBe('Dana owns Harbor HR , Payroll export feed and SAML sign-in connector . Their reminders still go to Dana’s address until they get a new owner.');
  });

  it('deactivates the account with the rest of it as it was', async () => {
    const { fixture, page, changed, dialog } = await open('deactivate');

    go(page);
    // Read again first: another Administrator's change since the page was read (here, Dana's role) is kept.
    http.expectOne({ method: 'GET', url: '/api/v1/users/by-name/dwhitfield' }).flush(danaDetail({ user: { ...danaDetail().user, roles: ['Reader'] } }));
    await settle();
    const request = http.expectOne({ method: 'PUT', url: '/api/v1/users/u-dana' });
    expect(request.request.body).toEqual({ displayName: 'Dana Whitfield', email: 'dana.whitfield@riverton.example', roles: ['Reader'], isActive: false });
    request.flush({ ...danaDetail().user, isActive: false });
    await settle();
    await fixture.whenStable();

    expect(show).toHaveBeenCalledWith('Dana Whitfield is deactivated and signed out everywhere.');
    expect(changed).toHaveBeenCalled();
    expect(dialog.open).toBe(false);
  });

  it('says so when deactivating would leave no active Administrator', async () => {
    const { fixture, page, changed, dialog } = await open('deactivate', danaDetail({ user: { ...ACCOUNTS[3]!, id: 'u-sam', displayName: 'Sam Whitaker' } }));

    go(page);
    http.expectOne('/api/v1/users/by-name/mlee').flush(danaDetail({ user: { ...ACCOUNTS[3]!, id: 'u-sam', displayName: 'Sam Whitaker' } }));
    await settle();
    http.expectOne('/api/v1/users/u-sam').flush({ title: 'VITALS needs at least one active administrator. Make another user an administrator first.', status: 409 }, { status: 409, statusText: 'Conflict' });
    await fixture.whenStable();
    await settle();

    expect(words(page.querySelector('h2'))).toBe('Sam Whitaker wasn’t deactivated');
    expect(words(page.querySelector('.dlg-err'))).toBe('VITALS needs at least one active Administrator Sam Whitaker is now the only one: another Administrator’s account changed after this page loaded. Nothing was changed, and Sam can still sign in.');
    expect(words(page.querySelector('.modal__foot'))).toBe('Close Reload the account');
    expect(document.activeElement).toBe(page.querySelector('[data-go]'));

    go(page);
    await fixture.whenStable();
    expect(changed).toHaveBeenCalled();
    expect(dialog.open).toBe(false);
  });

  it('says what reactivating does, with a new password too unless unticked', async () => {
    const { page } = await open('reactivate', alan());

    expect(words(page.querySelector('h2'))).toBe('Reactivate Alan Pierce?');
    expect(items(page)).toEqual(['Alan can sign in again, as an Editor , the role the account had.', 'The account was deactivated on Aug 14, 2026, so Alan may not remember the old password.']);
    expect(page.querySelector<HTMLInputElement>('.check input')!.checked).toBe(true);
    expect(words(page.querySelector('.check'))).toBe('Set a new password too VITALS shows it to you once, to pass on.');
  });

  it('reactivates and resets the password, showing it once', async () => {
    const { fixture, page, changed } = await open('reactivate', alan());

    go(page);
    http.expectOne('/api/v1/users/by-name/apierce').flush(alan());
    await settle();
    const request = http.expectOne({ method: 'PUT', url: '/api/v1/users/u-alan' });
    expect(request.request.body).toEqual({ displayName: 'Alan Pierce', email: 'alan.pierce@riverton.example', roles: ['Reader', 'Editor'], isActive: true });
    request.flush({ ...ACCOUNTS[0]!, isActive: true });
    await settle();
    http.expectOne({ method: 'POST', url: '/api/v1/users/u-alan/reset-password' }).flush({ password: 'Birch-lantern-ample-35' });
    await fixture.whenStable();
    await settle();

    expect(words(page.querySelector('h2'))).toBe('New password for Alan');
    expect(words(page.querySelector('.once__val'))).toBe('Birch-lantern-ample-35');
    expect(changed).not.toHaveBeenCalled();
  });

  it('reactivates alone when unticked', async () => {
    const { fixture, page, dialog } = await open('reactivate', alan());

    const box = page.querySelector<HTMLInputElement>('.check input')!;
    box.checked = false;
    box.dispatchEvent(new Event('change'));
    go(page);
    http.expectOne('/api/v1/users/by-name/apierce').flush(alan());
    await settle();
    http.expectOne('/api/v1/users/u-alan').flush({ ...ACCOUNTS[0]!, isActive: true });
    await settle();
    await fixture.whenStable();

    expect(show).toHaveBeenCalledWith('Alan Pierce can sign in again.');
    expect(dialog.open).toBe(false);
  });

  it('can’t be dismissed while it works', async () => {
    const { fixture, page, dialog } = await open('reset');

    go(page);
    const cancel = new Event('cancel', { cancelable: true });
    dialog.dispatchEvent(cancel);
    expect(cancel.defaultPrevented).toBe(true);
    http.expectOne('/api/v1/users/u-dana/reset-password').flush({ password: 'Maple-signal-quarry-82' });
    await fixture.whenStable();
  });
});
