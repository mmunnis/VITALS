import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ToastService } from '../shared/toast.service';
import { supportDialogs, words } from '../testing';
import { ChangePasswordDialog } from './change-password-dialog';

describe('ChangePasswordDialog', () => {
  let http: HttpTestingController;
  const show = vi.fn();

  beforeEach(() => {
    supportDialogs();
    show.mockClear();
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), { provide: ToastService, useValue: { show } }] });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  async function open() {
    const fixture = TestBed.createComponent(ChangePasswordDialog);
    const closed = vi.fn();
    fixture.componentInstance.closed.subscribe(closed);
    await fixture.whenStable();
    const page = fixture.nativeElement as HTMLElement;
    return { fixture, page, closed, dialog: page.querySelector('dialog')! };
  }

  function type(page: HTMLElement, id: string, value: string): void {
    const input = page.querySelector<HTMLInputElement>(`#${id}`)!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
  }

  function fill(page: HTMLElement, current: string, next: string, again = next): void {
    type(page, 'cp-current', current);
    type(page, 'cp-new', next);
    type(page, 'cp-repeat', again);
    page.querySelector('form')!.dispatchEvent(new Event('submit'));
  }

  it('opens as a modal on the current password, which a password manager may fill', async () => {
    const { page, dialog } = await open();

    expect(dialog.open).toBe(true);
    expect(words(page.querySelector('h2'))).toBe('Change your password');
    expect(document.activeElement).toBe(page.querySelector('#cp-current'));
    expect([...page.querySelectorAll('input')].map((input) => [input.type, input.autocomplete])).toEqual([
      ['password', 'current-password'],
      ['password', 'new-password'],
      ['password', 'new-password'],
    ]);
  });

  it('changes it, says so and closes, leaving nothing typed behind', async () => {
    const { fixture, page, closed, dialog } = await open();

    fill(page, 'Old-Password-12', 'My-Own-Choice-77');
    const request = http.expectOne({ method: 'POST', url: '/api/v1/me/password' });
    expect(request.request.body).toEqual({ currentPassword: 'Old-Password-12', newPassword: 'My-Own-Choice-77' });
    request.flush(null, { status: 204, statusText: 'No Content' });
    await fixture.whenStable();

    expect(show).toHaveBeenCalledWith('Your password is changed. Any other sessions have ended.');
    expect(dialog.open).toBe(false);
    expect(closed).toHaveBeenCalled();
    expect([...page.querySelectorAll('input')].map((input) => input.value)).toEqual(['', '', '']);
  });

  it('says when the two new passwords differ, without asking the API', async () => {
    const { fixture, page } = await open();

    fill(page, 'Old-Password-12', 'My-Own-Choice-77', 'My-Own-Choice-78');
    await fixture.whenStable();

    expect(words(page.querySelector('#cp-repeat-err'))).toBe('The two new passwords differ. Type the new one again.');
    expect(page.querySelector('#cp-repeat')!.getAttribute('aria-invalid')).toBe('true');
    expect(document.activeElement).toBe(page.querySelector('#cp-repeat'));
  });

  it('puts the API’s reasons on their fields, and the focus on the first', async () => {
    const { fixture, page, dialog } = await open();

    fill(page, 'not-my-password', 'My-Own-Choice-77');
    http.expectOne('/api/v1/me/password').flush({ title: 'One or more validation errors occurred.', status: 400, errors: { currentPassword: ['That isn’t your current password.'] } }, { status: 400, statusText: 'Bad Request' });
    await fixture.whenStable();

    expect(words(page.querySelector('#cp-current-err'))).toBe('That isn’t your current password.');
    expect(document.activeElement).toBe(page.querySelector('#cp-current'));
    expect(dialog.open).toBe(true);
    type(page, 'cp-current', 'Old-Password-12');
    await fixture.whenStable();
    expect(page.querySelector('#cp-current-err')).toBeNull();
  });

  it('says what went wrong when the server can’t be reached', async () => {
    const { fixture, page } = await open();

    fill(page, 'Old-Password-12', 'My-Own-Choice-77');
    http.expectOne('/api/v1/me/password').error(new ProgressEvent('error'), { status: 0 });
    await fixture.whenStable();

    expect(words(page.querySelector('.note--err'))).toBe('VITALS couldn’t reach the server (network error). Check your connection, then try again.');
  });
});
