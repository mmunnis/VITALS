import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import type { MeResponse } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { PreferencesService, SAVE_DELAY_MS } from './preferences.service';

const marcus: MeResponse = { id: 'u-1', userName: 'mlee', displayName: 'Marcus Lee', email: null, roles: ['Reader', 'Editor'] };
const dana: MeResponse = { id: 'u-2', userName: 'dwhitfield', displayName: 'Dana Whitfield', email: null, roles: ['Reader'] };

describe('PreferencesService', () => {
  const user = signal<MeResponse | null>(null);
  let preferences: PreferencesService;
  let http: HttpTestingController;
  const root = document.documentElement;

  beforeEach(() => {
    vi.useFakeTimers();
    user.set(null);
    root.removeAttribute('data-theme');
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), { provide: AuthService, useValue: { user } }],
    });
    preferences = TestBed.inject(PreferencesService);
    http = TestBed.inject(HttpTestingController);
    TestBed.tick();
  });

  afterEach(() => {
    http.verify();
    vi.useRealTimers();
    root.removeAttribute('data-theme');
  });

  /** Lets the answered request's promise settle, then runs the effects. */
  async function settle(): Promise<void> {
    for (let i = 0; i < 10; i++) {
      await Promise.resolve();
    }

    TestBed.tick();
  }

  /** Signs a user in and answers the preferences request. */
  async function signIn(who: MeResponse, stored: object): Promise<void> {
    user.set(who);
    TestBed.tick();
    http.expectOne({ method: 'GET', url: '/api/v1/me/preferences' }).flush(stored);
    await settle();
  }

  it('reads the preferences when someone signs in and applies the theme to the page', async () => {
    await signIn(marcus, { theme: 'dark', pageSizes: { systems: 50 } });

    expect(preferences.theme()).toBe('dark');
    expect(root.getAttribute('data-theme')).toBe('dark');
    expect(preferences.pageSize('systems')).toBe(50);
  });

  it('follows the system theme with no attribute, and uses 25 rows when nothing is remembered', async () => {
    await signIn(marcus, { theme: 'system', pageSizes: { knowledge: 0, systems: 'many' } });

    expect(root.hasAttribute('data-theme')).toBe(false);
    expect(preferences.pageSize('systems')).toBe(25);
    expect(preferences.pageSize('knowledge')).toBe(25);
  });

  it('remembers the dashboard’s Only mine, review threshold and each panel’s page size', async () => {
    await signIn(marcus, { 'dashboard.mine': true, 'dashboard.reviewThresholdDays': 180, pageSizes: { 'dashboard.review': 10 } });

    expect([preferences.dashboardMine(), preferences.reviewThresholdDays()]).toEqual([true, 180]);
    expect([preferences.pageSize('dashboard.review', 5), preferences.pageSize('dashboard.expiring', 5)]).toEqual([10, 5]);

    preferences.setDashboardMine(false);
    preferences.setReviewThresholdDays(0);
    preferences.setPageSize('dashboard.expiring', 25);
    vi.advanceTimersByTime(SAVE_DELAY_MS);
    const save = http.expectOne({ method: 'PUT', url: '/api/v1/me/preferences' });
    expect(save.request.body).toEqual({ 'dashboard.mine': false, 'dashboard.reviewThresholdDays': 0, pageSizes: { 'dashboard.review': 10, 'dashboard.expiring': 25 } });
    save.flush(save.request.body);
  });

  it('turns a review threshold it can’t use off, and Only mine that isn’t true', async () => {
    await signIn(marcus, { 'dashboard.mine': 'yes', 'dashboard.reviewThresholdDays': 3651 });
    expect([preferences.dashboardMine(), preferences.reviewThresholdDays()]).toEqual([false, 0]);
  });

  it('is ready once the preferences are read, or reading them failed, and not after signing out', async () => {
    expect(preferences.ready()).toBe(false);
    await signIn(marcus, {});
    expect(preferences.ready()).toBe(true);

    user.set(null);
    TestBed.tick();
    expect(preferences.ready()).toBe(false);

    user.set(dana);
    TestBed.tick();
    http.expectOne({ method: 'GET', url: '/api/v1/me/preferences' }).flush(null, { status: 500, statusText: 'Server Error' });
    await settle();
    expect(preferences.ready()).toBe(true);
  });

  it('applies a change at once and saves it a moment later, together with the other changes and keys it doesn’t know', async () => {
    await signIn(marcus, { theme: 'system', pageSizes: { knowledge: 10 }, laterClientKey: { x: 1 } });

    preferences.setTheme('light');
    preferences.setPageSize('systems', 100);
    TestBed.tick();
    expect(root.getAttribute('data-theme')).toBe('light');
    http.expectNone({ method: 'PUT' });

    vi.advanceTimersByTime(SAVE_DELAY_MS);
    const save = http.expectOne({ method: 'PUT', url: '/api/v1/me/preferences' });
    expect(save.request.body).toEqual({ theme: 'light', pageSizes: { knowledge: 10, systems: 100 }, laterClientKey: { x: 1 } });
    save.flush(save.request.body);
  });

  it('sends one save at a time, in order, so a late answer can’t bring back an earlier choice', async () => {
    await signIn(marcus, { theme: 'system' });

    preferences.setTheme('light');
    vi.advanceTimersByTime(SAVE_DELAY_MS);
    const first = http.expectOne({ method: 'PUT', url: '/api/v1/me/preferences' });
    preferences.setTheme('dark');
    vi.advanceTimersByTime(SAVE_DELAY_MS);
    await settle();

    // The second save waits for the first: nothing else is on its way.
    http.expectNone({ method: 'PUT' });
    first.flush(first.request.body);
    await settle();
    const second = http.expectOne({ method: 'PUT', url: '/api/v1/me/preferences' });
    expect(second.request.body).toEqual({ theme: 'dark' });
    second.flush(second.request.body);
    await settle();

    expect(preferences.theme()).toBe('dark');
    expect(root.getAttribute('data-theme')).toBe('dark');
  });

  it('sends a waiting change straight away when flushed, before signing out', async () => {
    await signIn(marcus, {});
    preferences.setTheme('dark');

    const flushed = preferences.flush();
    http.expectOne({ method: 'PUT', url: '/api/v1/me/preferences' }).flush({ theme: 'dark' });
    await flushed;

    vi.advanceTimersByTime(SAVE_DELAY_MS);
    http.expectNone({ method: 'PUT' });
  });

  it('forgets the preferences at sign-out, and drops a change that was waiting', async () => {
    await signIn(marcus, { theme: 'dark', pageSizes: { systems: 50 } });
    preferences.setPageSize('systems', 10);

    user.set(null);
    TestBed.tick();
    vi.advanceTimersByTime(SAVE_DELAY_MS);

    expect(preferences.theme()).toBe('system');
    expect(root.hasAttribute('data-theme')).toBe(false);
    expect(preferences.pageSize('systems')).toBe(25);
    http.expectNone({ method: 'PUT' });
  });

  it('reads the next user’s own preferences', async () => {
    await signIn(marcus, { theme: 'dark' });
    user.set(null);
    TestBed.tick();

    await signIn(dana, { theme: 'light' });

    expect(root.getAttribute('data-theme')).toBe('light');
  });

  it('keeps a change made while the preferences were loading', async () => {
    user.set(marcus);
    TestBed.tick();
    const loading = http.expectOne({ method: 'GET', url: '/api/v1/me/preferences' });

    preferences.setTheme('dark');
    loading.flush({ theme: 'light' });
    await settle();

    expect(preferences.theme()).toBe('dark');
    vi.advanceTimersByTime(SAVE_DELAY_MS);
    http.expectOne({ method: 'PUT' }).flush({});
  });

  it('never saves over preferences it couldn’t read: it reads them again first, and keeps the change over them', async () => {
    user.set(marcus);
    TestBed.tick();
    http.expectOne({ method: 'GET', url: '/api/v1/me/preferences' }).flush(null, { status: 503, statusText: 'Unavailable' });
    await settle();

    preferences.setTheme('dark');
    vi.advanceTimersByTime(SAVE_DELAY_MS);
    http.expectOne({ method: 'GET', url: '/api/v1/me/preferences' }).flush({ pageSizes: { knowledge: 10 }, laterClientKey: 1 });
    await settle();

    const save = http.expectOne({ method: 'PUT', url: '/api/v1/me/preferences' });
    expect(save.request.body).toEqual({ pageSizes: { knowledge: 10 }, laterClientKey: 1, theme: 'dark' });
    save.flush(save.request.body);
  });

  it('uses the defaults when the preferences can’t be read', async () => {
    user.set(marcus);
    TestBed.tick();
    http.expectOne({ method: 'GET', url: '/api/v1/me/preferences' }).flush({ title: 'Server error' }, { status: 500, statusText: 'Error' });
    await settle();

    expect(preferences.theme()).toBe('system');
    expect(preferences.pageSize('knowledge')).toBe(25);
  });
});
