import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import type { AuditRetention, Settings } from '../api/types';
import { CLOCK } from '../shared/dates';
import { LookupsService } from '../shared/lookups.service';
import { OrganizationService } from '../shared/organization.service';
import { ToastService } from '../shared/toast.service';
import { supportDialogs, words } from '../testing';
import { SettingsPage } from './settings-page';
import { NOW, overview } from './testing';

function settings(overrides: Partial<Settings> = {}): Settings {
  return { defaultReviewCycleDays: 365, expiryReminderWindows: [30, 14, 7], organizationName: 'Riverton County IT', publicAddress: 'https://vitals.riverton.example', publicAddressConfigured: false, signInRetentionDays: 365, version: 4, ...overrides };
}

const CLASSES = [
  { code: 'A', label: 'A', sortOrder: 10, isActive: true, reviewCycleDays: 90, inverseLabel: null },
  { code: 'B', label: 'B', sortOrder: 20, isActive: true, reviewCycleDays: 180, inverseLabel: null },
];

describe('SettingsPage', () => {
  let http: HttpTestingController;
  const show = vi.fn();
  const saved = vi.fn();

  beforeEach(() => {
    supportDialogs();
    show.mockClear();
    saved.mockClear();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: CLOCK, useValue: () => NOW },
        { provide: ToastService, useValue: { show } },
        { provide: OrganizationService, useValue: { saved } },
        { provide: LookupsService, useValue: { values: () => CLASSES } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  async function settle(): Promise<void> {
    await new Promise((resolve) => setTimeout(resolve, 0));
    TestBed.tick();
  }

  /** What `GET audit/retention` says: kept 365 days, the log back to Jan 14, 2025. */
  function retention(overrides: Partial<AuditRetention> = {}): AuditRetention {
    return { days: 365, keptDays: 365, before: '2025-10-03T14:32:00Z', removes: 0, firstAt: new Date(2025, 0, 14, 9, 0).toISOString(), runsAt: '02:00:00', ...overrides };
  }

  async function open(read: Settings = settings(), remindersOn = true) {
    const fixture = TestBed.createComponent(SettingsPage);
    TestBed.tick();
    http.expectOne('/api/v1/settings').flush(read);
    const o = overview();
    http.expectOne('/api/v1/admin/overview').flush({ ...o, reminders: { ...o.reminders, enabled: remindersOn } });
    await settle();
    http.expectOne('/api/v1/audit/retention').flush(retention());
    await fixture.whenStable();
    return { fixture, page: fixture.nativeElement as HTMLElement };
  }

  const input = (page: HTMLElement, id: string) => page.querySelector<HTMLInputElement>(`#${id}`)!;
  const type = (page: HTMLElement, id: string, value: string) => {
    input(page, id).value = value;
    input(page, id).dispatchEvent(new Event('input'));
  };
  const blur = (page: HTMLElement, id: string) => input(page, id).dispatchEvent(new Event('blur'));
  const submit = (page: HTMLElement) => page.querySelector('form')!.dispatchEvent(new Event('submit'));

  it('shows the settings as saved, with the classes’ own cycles and where the name appears', async () => {
    const { page } = await open();

    expect(input(page, 'org').value).toBe('Riverton County IT');
    expect(words(page.querySelector('label[for=org] .counter'))).toBe('18 / 80');
    expect(input(page, 'days').value).toBe('365');
    expect(words(page.querySelector('#days-help'))).toBe('For a record whose class has no review cycle of its own. Every class has one at the moment, so this applies to no records.');
    expect(words(page.querySelector('.cyclist'))).toBe('A Class A: 90 days B Class B: 180 Change them in Lookups');
    expect(page.querySelector('.cyclist a')!.getAttribute('href')).toBe('/admin/lookups/system-classes');
    expect(input(page, 'base').value).toBe('https://vitals.riverton.example');
    expect(words(page.querySelector('label[for=base]'))).toBe('Public address * Moved from Reminder settings');
    expect(words(page.querySelector('#base-help'))).toBe('The address people type to reach VITALS. Every link in a reminder email starts with it. Reminders are on, so it can’t be empty.');
    expect(words(page.querySelector('.linkpv__url'))).toBe('https://vitals.riverton.example /systems/0192a7c4-…/reminders');
    expect(words(page.querySelector('.where__live'))).toBe('As saved');
    expect([...page.querySelectorAll('.orgmark')].map((m) => words(m))).toEqual(['Riverton County IT', 'Riverton County IT', 'Riverton County IT']);
    expect(words(page.querySelector('.scenes .sc-dash .eyebrow'))).toBe('Saturday, October 3, 2026 · Riverton County IT');
    expect(words(page.querySelector('.savebar__status'))).toBe('No unsaved changes');
  });

  it('shows a new name where it appears as it is typed, and no name when it’s emptied', async () => {
    const { fixture, page } = await open();

    type(page, 'org', 'Riverton County Information Technology');
    await fixture.whenStable();
    expect(words(page.querySelector('.where__live'))).toBe('Not saved yet');
    expect(words(page.querySelector('.orgmark'))).toBe('Riverton County Information Technology');
    expect(words(page.querySelector('.where__foot'))).toBe('This is how it will read once you save. Everyone sees it straight away.');
    expect(words(page.querySelector('.savebar__status'))).toBe('Unsaved changes');
    expect(fixture.componentInstance.hasUnsavedChanges()).toBe(true);

    type(page, 'org', '');
    await fixture.whenStable();
    expect(page.querySelector('.orgmark')).toBeNull();
    expect(words(page.querySelector('.where__foot'))).toBe('With no name, these places show nothing in its place: the sign-in page keeps only “Sign in”.');
  });

  it('checks the cycle and the address when they are left, and counts what to fix', async () => {
    const { fixture, page } = await open();

    type(page, 'days', '0');
    blur(page, 'days');
    type(page, 'base', 'vitals.riverton.example/vitals');
    blur(page, 'base');
    await fixture.whenStable();

    expect(words(page.querySelector('#days-err'))).toBe('Use a whole number of days from 1 to 3650.');
    expect(words(page.querySelector('#base-err'))).toBe('Start with https:// so the address works as a link, for example https://vitals.example.org.');
    expect(input(page, 'base').getAttribute('aria-invalid')).toBe('true');
    expect(page.querySelector('.linkpv__url')!.classList).toContain('is-bad');
    expect(words(page.querySelector('.savebar__status'))).toBe('Unsaved changes 2 to fix before saving');

    submit(page);
    await fixture.whenStable();
    expect(document.activeElement).toBe(input(page, 'days'));

    type(page, 'base', 'http://vitals.riverton.example');
    await fixture.whenStable();
    expect(words(page.querySelector('#base-err'))).toBe('Links will use plain HTTP, so anyone on the network can read where they go. Use https:// if VITALS has a certificate.');
    expect(page.querySelector('#base-err')!.classList).toContain('fwarn');
  });

  it('saves every setting with the version read, and every screen shows the new name', async () => {
    const { fixture, page } = await open();

    type(page, 'org', '  Riverton County IT Services ');
    type(page, 'days', '180');
    submit(page);
    const request = http.expectOne({ method: 'PUT', url: '/api/v1/settings' });
    expect(request.request.body).toEqual({ defaultReviewCycleDays: 180, expiryReminderWindows: [30, 14, 7], organizationName: 'Riverton County IT Services', publicAddress: 'https://vitals.riverton.example', signInRetentionDays: 365, expectedVersion: 4 });
    request.flush(settings({ organizationName: 'Riverton County IT Services', defaultReviewCycleDays: 180, version: 5 }));
    await fixture.whenStable();

    expect(saved).toHaveBeenCalledWith('Riverton County IT Services');
    expect(show).toHaveBeenCalledWith('Settings saved.');
    expect(words(page.querySelector('.savebar__status'))).toBe('Saved today at 14:32');
    expect(input(page, 'org').value).toBe('Riverton County IT Services');
  });

  it('says there is nothing to save', async () => {
    const { page } = await open();

    submit(page);

    expect(show).toHaveBeenCalledWith('Nothing to save.');
  });

  it('says someone else saved first, and reloads theirs', async () => {
    const { fixture, page } = await open();

    type(page, 'days', '180');
    submit(page);
    http.expectOne('/api/v1/settings').flush({ title: 'Someone else changed the settings. Reload them and try again.', status: 409, currentVersion: 5 }, { status: 409, statusText: 'Conflict' });
    await fixture.whenStable();

    expect(words(page.querySelector('.snotice h2'))).toBe('Someone else changed the settings');
    expect(document.activeElement).toBe(page.querySelector('.snotice h2'));
    page.querySelector<HTMLButtonElement>('.snotice .btn')!.click();
    TestBed.tick();
    http.expectOne('/api/v1/settings').flush(settings({ defaultReviewCycleDays: 270, version: 5 }));
    await fixture.whenStable();

    expect(page.querySelector('.snotice')).toBeNull();
    expect(input(page, 'days').value).toBe('270');
    expect(show).toHaveBeenCalledWith('Reloaded the saved settings.');
  });

  it('says what a refusal that isn’t someone else’s save says', async () => {
    const { fixture, page } = await open();

    type(page, 'days', '180');
    submit(page);
    http.expectOne('/api/v1/settings').flush({ title: 'The settings are locked by the server.', status: 409 }, { status: 409, statusText: 'Conflict' });
    await fixture.whenStable();

    expect(words(page.querySelector('.snotice h2'))).toBe('The settings weren’t saved');
    expect(words(page.querySelector('.snotice p'))).toBe('The settings are locked by the server.');
  });

  it('puts the API’s reasons on their fields', async () => {
    const { fixture, page } = await open();

    type(page, 'base', '');
    type(page, 'org', 'Riverton');
    submit(page);
    await fixture.whenStable();
    expect(words(page.querySelector('#base-err'))).toBe('Enter the public address. Reminders are on, and every email link needs it.');

    type(page, 'base', 'https://vitals.riverton.example');
    submit(page);
    http.expectOne('/api/v1/settings').flush({ title: 'One or more validation errors occurred.', status: 400, errors: { organizationName: ['Use at most 80 characters.'] } }, { status: 400, statusText: 'Bad Request' });
    await fixture.whenStable();
    expect(words(page.querySelector('.snotice p'))).toBe('Use at most 80 characters.');
  });

  it('warns before a shorter period for sign-in activity, with what tonight’s clean-up removes, and saves it', async () => {
    const { page } = await open();

    type(page, 'keep', '90');
    await new Promise((resolve) => setTimeout(resolve, 350));
    TestBed.tick();
    http.expectOne((r) => r.url === '/api/v1/audit/retention' && r.params.get('days') === '90').flush(retention({ days: 90, removes: 1234 }));
    await settle();

    expect(words(page.querySelector('app-keep-activity .fieldnote'))).toBe(
      'When you save, tonight’s clean-up removes the sign-in activity from before Jul 5, 2026 : about 1,234 events. It can’t be brought back. Changes aren’t affected.',
    );
    expect([...page.querySelectorAll('.keep__v')].map((v) => words(v))).toEqual(['Kept forever Back to Jan 14, 2025', '90 days Back to Jul 5, 2026, once saved']);
    expect(words(page.querySelectorAll('app-audit-keeps .scene b')[1])).toBe('Sign-in activity: 90 days');
    submit(page);
    await settle();
    const request = http.expectOne((r) => r.method === 'PUT' && r.url === '/api/v1/settings');
    expect(request.request.body.signInRetentionDays).toBe(90);
    request.flush(settings({ signInRetentionDays: 90, version: 5 }));
    await settle();
    expect(show).toHaveBeenCalledWith('Settings saved. Sign-in activity is now kept for 90 days.');
  });

  it('says a longer period brings nothing back, and checks the period when it is left', async () => {
    const { page } = await open();

    type(page, 'keep', '730');
    await settle();
    expect(words(page.querySelector('app-keep-activity .fieldnote'))).toBe('Nothing already removed comes back: activity from before Oct 3, 2025 is gone. From now on, the clean-up keeps 730 days.');
    type(page, 'keep', '20');
    blur(page, 'keep');
    await settle();
    expect(words(page.querySelector('#keep-err'))).toBe('Use a whole number of days from 30 to 3,650.');
    type(page, 'keep', '');
    blur(page, 'keep');
    await settle();
    expect(words(page.querySelector('#keep-err'))).toBe('Enter how many days to keep sign-in activity, from 30 to 3,650.');
    expect(page.querySelector('app-keep-activity .fieldnote')).toBeNull();
  });

  it('lets the address be empty while reminders are off', async () => {
    const { page } = await open(settings({ publicAddress: null }), false);

    expect(words(page.querySelector('label[for=base]'))).toBe('Public address Moved from Reminder settings');
    expect(words(page.querySelector('#base-help'))).toContain('Reminders are off, so it can be empty for now.');
    expect(page.querySelector('.linkpv .help')).toBeNull();
  });

  it('shows an address the server’s configuration sets as read-only', async () => {
    const { page } = await open(settings({ publicAddressConfigured: true }));

    expect(input(page, 'base').readOnly).toBe(true);
    expect(words(page.querySelector('label[for=base]'))).toBe('Public address Config');
    expect(words(page.querySelector('#base-help'))).toContain('The server’s configuration sets it (PublicAddress), so it can’t be changed here.');
  });
});
