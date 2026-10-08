import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import type { ReminderSettings } from '../api/types';
import { clockTime } from '../reminders/reminder-view';
import { reminderSettings } from '../reminders/testing';
import { CLOCK } from '../shared/dates';
import { UnsavedChanges } from '../shared/unsaved-changes';
import { supportDialogs, words } from '../testing';
import { ReminderSettingsPage } from './reminder-settings-page';
import { statusMoment } from './reminder-status';

const URL = '/api/v1/settings/reminders';
const TEST = '/api/v1/settings/reminders/test';

describe('the Reminder settings page', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    supportDialogs();
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([]), { provide: CLOCK, useValue: () => new Date('2026-10-03T14:32:00Z') }],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  async function open(settings: ReminderSettings = reminderSettings()) {
    const fixture = TestBed.createComponent(ReminderSettingsPage);
    http.expectOne(URL).flush(settings);
    await fixture.whenStable();
    return { fixture, page: fixture.nativeElement as HTMLElement };
  }

  function type(page: HTMLElement, selector: string, value: string): void {
    const input = page.querySelector<HTMLInputElement>(selector)!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
  }

  function button(page: HTMLElement, name: string): HTMLButtonElement {
    return [...page.querySelectorAll<HTMLButtonElement>('button')].find((b) => words(b) === name)!;
  }

  it('shows the saved settings, the password only as set, and how reminders stand', async () => {
    const { page } = await open();

    expect(page.querySelector('#on-sw')!.getAttribute('aria-checked')).toBe('true');
    expect(page.querySelector<HTMLInputElement>('#host')!.value).toBe('smtp-relay.corp.riverton.example');
    expect(page.querySelector<HTMLInputElement>('#port')!.value).toBe('587');
    expect(page.querySelector<HTMLInputElement>('input[name="security"][value="startTls"]')!.checked).toBe(true);
    expect(page.querySelector<HTMLInputElement>('#user')!.value).toBe('svc-vitals-mail');
    expect(page.querySelector('#pw-new')).toBeNull();
    expect(words(page.querySelector('.pwset'))).toBe('Password set Change Remove');
    expect(page.querySelector<HTMLInputElement>('#runat')!.value).toBe('07:00');
    expect([...page.querySelectorAll('.wchip')].map(words)).toEqual(['90 days', '30 days', '7 days', 'On the day']);
    expect(page.querySelector<HTMLInputElement>('#rep')!.value).toBe('7');
    expect(words(page.querySelector('#runat-help'))).toContain('The server’s time (Central Standard Time).');
    expect(page.querySelector('#test-help')!.textContent!.replace(/\s+/g, ' ').trim()).toBe('Sends a short message to marcus.lee@riverton.example, your account’s address, through the relay above. It uses what’s on this page, saved or not.');

    const status = page.querySelector('app-reminder-status')!;
    expect(words(status.querySelector('h2'))).toBe('Reminders are on');
    expect([...status.querySelectorAll('dl > div')].map(words)).toEqual([
      `Last run ${statusMoment('2026-10-03T12:00:00Z', new Date('2026-10-03T14:32:00Z'))} On vitals-app-02 · nothing new was due · 1 delivery retried · 1 not delivered`,
      `Next run ${statusMoment('2026-10-04T12:00:00Z', new Date('2026-10-03T14:32:00Z'))}`,
      'Waiting 1 not delivered fleet@riverton.example, tried twice. See it in the log',
      'Last 30 days 38 digests to 11 people · 6 acknowledged',
    ]);
    expect(status.querySelector('dl a')!.getAttribute('href')).toBe('/settings/reminders/log?state=notDelivered');
    expect(words(page.querySelector('.savebar__status'))).toBe('No unsaved changes');
    expect(page.querySelector('.notice')).toBeNull();
  });

  it('says reminders are off and haven’t run yet', async () => {
    const { page } = await open(reminderSettings({ enabled: false, status: { lastRun: null, nextRunAt: null, waiting: 0, firstWaiting: null, firstWaitingAttempts: 0, digestsLast30Days: 0, peopleLast30Days: 0, acknowledgedLast30Days: 0 } }));

    expect(page.querySelector('#on-sw')!.getAttribute('aria-checked')).toBe('false');
    const status = page.querySelector('app-reminder-status')!;
    expect(words(status.querySelector('.splate__txt'))).toBe('Reminders are off No emails are sent. The dashboard and each record still show what’s due.');
    expect([...status.querySelectorAll('dl > div')].map(words)).toEqual(['Last run None yet', 'Next run When you turn them on and save']);
  });

  it('saves every setting with the version it read, the password left alone, and says so', async () => {
    const { fixture, page } = await open(reminderSettings({ enabled: false }));
    page.querySelector<HTMLButtonElement>('#on-sw')!.click();
    type(page, '#host', '  smtp2.riverton.example ');
    page.querySelector<HTMLInputElement>('input[name="security"][value="tls"]')!.click();
    type(page, '#port', '465');
    type(page, '#rep', '14');
    await fixture.whenStable();
    expect(words(page.querySelector('.savebar__status'))).toBe('Unsaved changes');

    page.querySelector<HTMLButtonElement>('button[type="submit"]')!.click();
    const request = http.expectOne({ method: 'PUT', url: URL });
    expect(request.request.body).toEqual({
      enabled: true,
      smtp: { host: 'smtp2.riverton.example', port: 465, security: 'tls', userName: 'svc-vitals-mail', password: null },
      senderName: 'VITALS',
      senderAddress: 'vitals@riverton.example',
      publicBaseUrl: 'https://vitals.riverton.example',
      runAt: '07:00',
      windows: [90, 30, 7],
      overdueRepeatDays: 14,
      expectedVersion: 3,
    });
    request.flush(reminderSettings({ smtp: { host: 'smtp2.riverton.example', port: 465, security: 'tls', userName: 'svc-vitals-mail', passwordSet: true }, overdueRepeatDays: 14, version: 4 }));
    await fixture.whenStable();

    expect(words(page.querySelector('.notice--go'))).toBe('Saved Reminder settings saved. The next run uses them.');
    expect(document.activeElement?.id).toBe('rn-saved');
    expect(words(page.querySelector('.savebar__status'))).toBe('No unsaved changes');
  });

  it('changes the password only when one is typed, and removes it on request', async () => {
    const { fixture, page } = await open();
    button(page, 'Change').click();
    await fixture.whenStable();
    expect(document.activeElement?.id).toBe('pw-new');
    expect(words(page.querySelector('.savebar__status'))).toBe('No unsaved changes');

    type(page, '#pw-new', 'n3w-relay-pass');
    await fixture.whenStable();
    expect(words(page.querySelector('.savebar__status'))).toBe('Unsaved changes');
    button(page, 'Keep the saved one').click();
    await fixture.whenStable();
    expect(page.querySelector('#pw-new')).toBeNull();
    expect(words(page.querySelector('.savebar__status'))).toBe('No unsaved changes');

    button(page, 'Remove').click();
    await fixture.whenStable();
    expect(words(page.querySelector('.pwset'))).toBe('Removed when you save Undo');
    page.querySelector<HTMLButtonElement>('button[type="submit"]')!.click();
    const removing = http.expectOne({ method: 'PUT', url: URL });
    expect(removing.request.body.smtp.password).toBe('');
    removing.flush(reminderSettings({ smtp: { host: 'smtp-relay.corp.riverton.example', port: 587, security: 'startTls', userName: null, passwordSet: false }, version: 4 }));
    await fixture.whenStable();

    expect(page.querySelector('#pw-new')).not.toBeNull();
    type(page, '#pw-new', 'n3w-relay-pass');
    page.querySelector<HTMLButtonElement>('button[type="submit"]')!.click();
    const setting = http.expectOne({ method: 'PUT', url: URL });
    expect(setting.request.body.smtp.password).toBe('n3w-relay-pass');
    setting.flush(reminderSettings({ version: 5 }));
    await fixture.whenStable();
    expect(page.querySelector<HTMLInputElement>('#pw-new')).toBeNull();
  });

  it('puts the API’s reasons by their fields', async () => {
    const { fixture, page } = await open();
    type(page, '#host', '');
    page.querySelector<HTMLButtonElement>('button[type="submit"]')!.click();
    http
      .expectOne({ method: 'PUT', url: URL })
      .flush({ title: 'One or more validation errors occurred.', errors: { 'smtp.host': ['Enter the mail relay’s host to turn reminders on.'], 'windows[1]': ['Use a number of days from 1 to 365.'] } }, { status: 400, statusText: 'Bad Request' });
    await fixture.whenStable();

    expect(page.querySelector('#host')!.getAttribute('aria-invalid')).toBe('true');
    expect(words(page.querySelector('#host-err'))).toBe('Enter the mail relay’s host to turn reminders on.');
    expect(words(page.querySelector('app-reminder-windows .ferror'))).toBe('Use a number of days from 1 to 365.');
    expect(words(page.querySelector('.notice--err h2'))).toBe('The settings weren’t saved.');
    expect(document.activeElement?.id).toBe('rn-unsaved');

    type(page, '#host', 'smtp.riverton.example');
    await fixture.whenStable();
    expect(page.querySelector('#host')!.getAttribute('aria-invalid')).toBeNull();
  });

  it('says when someone else saved first, and loads theirs on request', async () => {
    const { fixture, page } = await open();
    type(page, '#rep', '3');
    page.querySelector<HTMLButtonElement>('button[type="submit"]')!.click();
    http.expectOne({ method: 'PUT', url: URL }).flush({ title: 'Someone else changed the reminder settings. Reload them and try again.', currentVersion: 4 }, { status: 409, statusText: 'Conflict' });
    await fixture.whenStable();

    expect(words(page.querySelector('.notice--err'))).toBe('Not saved The settings weren’t saved. Someone else changed the reminder settings. Reload them and try again. Load the saved settings');
    page.querySelector<HTMLButtonElement>('.notice--err .btn')!.click();
    http.expectOne(URL).flush(reminderSettings({ overdueRepeatDays: 10, version: 4 }));
    await fixture.whenStable();
    expect(page.querySelector<HTMLInputElement>('#rep')!.value).toBe('10');
    expect(page.querySelector('.notice--err')).toBeNull();
  });

  it('shows what the server’s configuration sets as read-only, with its key', async () => {
    const { fixture, page } = await open(reminderSettings({ enabled: false, configured: ['enabled', 'smtp.host', 'smtp.password', 'windows'], configurationProblems: ['Reminders:Smtp:Port isn’t a port number, so the saved one is used.'] }));

    expect(words(page.querySelector('.notice--new h2'))).toBe('Some settings come from the server’s configuration');
    expect(words(page.querySelector('.notice--new'))).toContain('so the 4 marked below are read-only here.');
    expect(words(page.querySelector('.notice--new .ferror'))).toBe('Reminders:Smtp:Port isn’t a port number, so the saved one is used.');
    expect(page.querySelector<HTMLInputElement>('#host')!.readOnly).toBe(true);
    expect([...page.querySelectorAll('.cfgkey')].map(words)).toEqual(['Reminders:Enabled', 'Reminders:Smtp:Host']);
    expect(words(page.querySelector('.pwset'))).toBe('Password set');
    expect(page.querySelector('.wchip__x')).toBeNull();
    expect(page.querySelector('#win-add')).toBeNull();
    expect(page.querySelector<HTMLInputElement>('#port')!.readOnly).toBe(false);

    const toggle = page.querySelector<HTMLButtonElement>('#on-sw')!;
    expect(toggle.getAttribute('aria-disabled')).toBe('true');
    toggle.click();
    await fixture.whenStable();
    expect(toggle.getAttribute('aria-checked')).toBe('false');
    expect(words(page.querySelector('.savebar__status'))).toBe('No unsaved changes');
  });

  it('adds and removes windows, longest first, and says why it can’t', async () => {
    const { fixture, page } = await open();
    const add = (days: string) => {
      type(page, '#win-add', days);
      button(page, 'Add').click();
    };

    add('14');
    await fixture.whenStable();
    expect([...page.querySelectorAll('.wchip')].map(words)).toEqual(['90 days', '30 days', '14 days', '7 days', 'On the day']);
    expect(page.querySelector('app-reminder-windows .ladder')!.getAttribute('aria-label')).toBe('Reminders at 90 days, 30 days, 14 days, 7 days, and on the day.');
    expect(page.querySelector<HTMLInputElement>('#win-add')!.value).toBe('');

    add('30');
    await fixture.whenStable();
    expect(words(page.querySelector('app-reminder-windows [role="alert"]'))).toBe('There is a 30-day window already.');
    add('400');
    await fixture.whenStable();
    expect(words(page.querySelector('app-reminder-windows [role="alert"]'))).toBe('Use a number of days from 1 to 365.');

    for (const days of [90, 30, 14]) {
      page.querySelector<HTMLButtonElement>(`[aria-label="Remove the ${days}-day window"]`)!.click();
      await fixture.whenStable();
    }
    expect(page.querySelector('app-reminder-windows [role="alert"]')).toBeNull();
    page.querySelector<HTMLButtonElement>('[aria-label="Remove the 7-day window"]')!.click();
    await fixture.whenStable();
    expect(words(page.querySelector('app-reminder-windows [role="alert"]'))).toBe('Keep at least one window.');
    expect([...page.querySelectorAll('.wchip')].map(words)).toEqual(['7 days', 'On the day']);

    page.querySelector<HTMLButtonElement>('button[type="submit"]')!.click();
    const request = http.expectOne({ method: 'PUT', url: URL });
    expect(request.request.body.windows).toEqual([7]);
    request.flush(reminderSettings({ windows: [7], version: 4 }));
    await fixture.whenStable();
  });

  it('sends a test email through the relay on the page, saved or not, and shows what happened', async () => {
    const { fixture, page } = await open();
    type(page, '#host', 'smtp2.riverton.example');
    button(page, 'Send a test email').click();
    const sent = http.expectOne({ method: 'POST', url: TEST });
    fixture.detectChanges();
    expect(button(page, 'Sending…').getAttribute('aria-disabled')).toBe('true');
    expect(sent.request.body.smtp.host).toBe('smtp2.riverton.example');
    expect(sent.request.body.expectedVersion).toBeUndefined();
    sent.flush({ delivered: true, to: 'marcus.lee@riverton.example', problem: null });
    // Once for the request to settle, once for the render the result schedules.
    await fixture.whenStable();
    await fixture.whenStable();
    expect(words(page.querySelector('.testres.is-ok'))).toBe(
      `Test email sent to marcus.lee@riverton.example at ${clockTime('2026-10-03T14:32:00Z')} The relay accepted it. If it isn’t in your inbox in a few minutes, check your junk folder, then ask whoever runs the relay to look for it in its log.`,
    );
    expect(words(page.querySelector('.savebar__status'))).toBe('Unsaved changes');

    button(page, 'Send a test email').click();
    http.expectOne({ method: 'POST', url: TEST }).flush({
      delivered: false,
      to: 'marcus.lee@riverton.example',
      problem: { kind: 'signInRefused', title: 'The relay refused the sign-in', advice: 'Check the user name and password with whoever runs the relay.', technical: '535 5.7.8 Authentication credentials invalid' },
    });
    await fixture.whenStable();
    expect(page.querySelector('.testres.is-ok')).toBeNull();
    expect(words(page.querySelector('.testres.is-fail'))).toBe('The relay refused the sign-in Check the user name and password with whoever runs the relay. 535 5.7.8 Authentication credentials invalid');
  });

  it('can’t send a test without an address of the Administrator’s own', async () => {
    const { fixture, page } = await open(reminderSettings({ yourEmail: null }));
    const send = button(page, 'Send a test email');
    expect(send.getAttribute('aria-disabled')).toBe('true');
    expect(words(page.querySelector('#test-help'))).toBe('Your account has no email address, so there is nowhere to send a test. An Administrator can add one with the users API.');

    send.click();
    await fixture.whenStable();
    http.expectNone(TEST);
  });

  it('discards changes, and asks before leaving with unsaved ones', async () => {
    const { fixture, page } = await open();
    const unsaved = TestBed.inject(UnsavedChanges);
    type(page, '#faddr', 'it-vitals@riverton.example');
    type(page, '#runat', '06:30');
    await fixture.whenStable();

    const staying = unsaved.canLeave();
    await fixture.whenStable();
    const dialog = page.querySelector<HTMLDialogElement>('app-leave-dialog dialog')!;
    expect(dialog.open).toBe(true);
    expect(words(dialog.querySelector('#leave-text'))).toBe('You have 2 unsaved changes to the reminder settings. VITALS doesn’t keep drafts, so leaving throws them away.');
    expect([...dialog.querySelectorAll('.changes li')].map(words)).toEqual(['Sender and links Sender address', 'When Send each day at']);
    [...dialog.querySelectorAll('button')].find((b) => b.textContent?.trim() === 'Stay')!.click();
    expect(await staying).toBe(false);

    button(page, 'Discard changes').click();
    await fixture.whenStable();
    expect(page.querySelector<HTMLInputElement>('#faddr')!.value).toBe('vitals@riverton.example');
    expect(words(page.querySelector('.savebar__status'))).toBe('No unsaved changes');
    expect(await unsaved.canLeave()).toBe(true);
  });

  it('links to what a reminder email looks like', async () => {
    const { page } = await open();

    const link = page.querySelector('.sside a[href="/settings/reminders/preview"]')!;
    expect(words(link)).toBe('See what a reminder email looks like');
    expect(link.parentElement!.textContent!.trim()).toBe('See what a reminder email looks like, in HTML and plain text.');
  });

  it('says when the settings couldn’t be read, and tries again', async () => {
    const fixture = TestBed.createComponent(ReminderSettingsPage);
    http.expectOne(URL).flush(null, { status: 503, statusText: 'Service Unavailable' });
    await fixture.whenStable();
    const page = fixture.nativeElement as HTMLElement;

    expect(words(page.querySelector('.notice--err h2'))).toBe('The reminder settings couldn’t be read.');
    expect(page.querySelector('form')).toBeNull();
    button(page, 'Try again').click();
    http.expectOne(URL).flush(reminderSettings());
    await fixture.whenStable();
    expect(page.querySelector('.notice--err')).toBeNull();
    expect(page.querySelector('form')).not.toBeNull();
  });
});
