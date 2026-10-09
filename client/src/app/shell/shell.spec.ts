import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router, withComponentInputBinding } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import type { MeResponse } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { PreferencesService, type Theme } from '../preferences/preferences.service';
import { UnsavedChanges } from '../shared/unsaved-changes';
import { Placeholder } from './placeholder';
import { Shell } from './shell';

describe('Shell', () => {
  const user = signal<MeResponse | null>({ id: '1', userName: 'mlee', displayName: 'Marcus Lee', email: null, roles: ['Reader', 'Editor'] });
  const signOut = vi.fn().mockResolvedValue(undefined);
  const flush = vi.fn().mockResolvedValue(undefined);

  beforeEach(async () => {
    signOut.mockClear();
    flush.mockClear();
    await TestBed.configureTestingModule({
      imports: [Shell],
      providers: [
        provideRouter([
          {
            path: '',
            component: Shell,
            children: [
              { path: 'systems', component: Placeholder, data: { heading: 'Systems' } },
              { path: 'knowledge', component: Placeholder, data: { heading: 'Knowledge' } },
              { path: 'search', component: Placeholder, data: { heading: 'Search' } },
              { path: 'settings/reminders', component: Placeholder, data: { heading: 'Reminder settings' } },
            ],
          },
        ], withComponentInputBinding()),
        { provide: AuthService, useValue: { user, signOut } },
        { provide: PreferencesService, useValue: { theme: signal<Theme>('system'), setTheme: vi.fn(), flush } },
      ],
    }).compileComponents();
  });

  it('shows who is signed in and the main screens', async () => {
    const fixture = TestBed.createComponent(Shell);
    await fixture.whenStable();
    const page = fixture.nativeElement as HTMLElement;

    expect(page.querySelector('.user__name')?.textContent).toBe('Marcus Lee');
    expect(page.querySelector('.user__role')?.textContent).toBe('Editor');
    expect(page.querySelector('.avatar')?.textContent).toBe('ML');
    expect([...page.querySelectorAll('.rail__link')].map((link) => link.textContent?.trim())).toEqual(['Dashboard', 'Systems', 'Knowledge', 'Search']);
  });

  it('asks about unsaved changes before signing out, and stays signed in when asked to', async () => {
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    const confirmLeave = vi.fn().mockResolvedValue(false);
    TestBed.inject(UnsavedChanges).register({ hasUnsavedChanges: () => true, confirmLeave });
    const fixture = TestBed.createComponent(Shell);
    await fixture.whenStable();

    (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('.topbar > .btn')!.click();
    await fixture.whenStable();

    expect(confirmLeave).toHaveBeenCalled();
    expect(signOut).not.toHaveBeenCalled();
    expect(navigate).not.toHaveBeenCalled();
    expect((fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('.topbar > .btn')!.disabled).toBe(false);
  });

  it('signs out and goes to the sign-in page, which says the user is signed out', async () => {
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    const fixture = TestBed.createComponent(Shell);
    await fixture.whenStable();

    (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('.topbar > .btn')!.click();
    await fixture.whenStable();

    expect(signOut).toHaveBeenCalled();
    expect(navigate).toHaveBeenCalledWith('/sign-in?reason=signed-out');
  });

  it('has the theme switch in the top bar', async () => {
    const fixture = TestBed.createComponent(Shell);
    await fixture.whenStable();

    expect((fixture.nativeElement as HTMLElement).querySelector('.topbar app-theme-switch [role="group"]')).not.toBeNull();
  });

  it('has the search box in the top bar, and says when the Search page is open', async () => {
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/systems');
    await harness.fixture.whenStable();
    const page = harness.fixture.nativeElement as HTMLElement;

    const box = page.querySelector<HTMLInputElement>('.topbar [role="combobox"]')!;
    expect(page.querySelector(`label[for="${box.id}"]`)?.textContent).toBe('Search VITALS');
    expect(box.getAttribute('aria-keyshortcuts')).toBe('/ Control+K');
    expect(page.querySelector('.app')!.classList).not.toContain('on-search-page');

    await harness.navigateByUrl('/search?q=payroll');
    await harness.fixture.whenStable();

    expect(page.querySelector('.app')!.classList).toContain('on-search-page');
  });

  it('has a polite region for toasts', async () => {
    const fixture = TestBed.createComponent(Shell);
    await fixture.whenStable();

    expect((fixture.nativeElement as HTMLElement).querySelector('.toasts[role="status"]')).not.toBeNull();
  });

  it('saves a waiting preference before signing out', async () => {
    vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    const order: string[] = [];
    flush.mockImplementationOnce(async () => order.push('flush'));
    signOut.mockImplementationOnce(async () => order.push('signOut'));
    const fixture = TestBed.createComponent(Shell);
    await fixture.whenStable();

    (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('.topbar > .btn')!.click();
    await fixture.whenStable();

    expect(order).toEqual(['flush', 'signOut']);
  });

  it('hides the visible name and role from screen readers, which hear them once in the “Signed in as” text', async () => {
    const fixture = TestBed.createComponent(Shell);
    await fixture.whenStable();
    const page = fixture.nativeElement as HTMLElement;

    expect(page.querySelector('.user__txt')?.getAttribute('aria-hidden')).toBe('true');
    expect(page.querySelector('.user .sr-only')?.textContent).toBe('Signed in as Marcus Lee, Editor');
  });

  it('starts with a link that skips the rail and moves focus to the screen', async () => {
    const fixture = TestBed.createComponent(Shell);
    await fixture.whenStable();
    const page = fixture.nativeElement as HTMLElement;
    const skip = page.querySelector<HTMLAnchorElement>('.skip-link')!;
    const url = TestBed.inject(Router).url;

    expect(page.querySelector('.app')!.firstElementChild).toBe(skip);
    expect(skip.textContent?.trim()).toBe('Skip to content');
    skip.click();
    await fixture.whenStable();

    expect(document.activeElement).toBe(page.querySelector('main'));
    expect(TestBed.inject(Router).url).toBe(url);
  });

  it('moves focus to the new screen’s heading after a navigation', async () => {
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/systems');
    await harness.navigateByUrl('/knowledge');
    await harness.fixture.whenStable();

    expect(document.activeElement?.tagName).toBe('H1');
    expect(document.activeElement?.textContent).toBe('Knowledge');
  });

  it('leaves focus where it is when only the fragment changes', async () => {
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/systems');
    await harness.navigateByUrl('/knowledge');
    await harness.fixture.whenStable();
    const skip = (harness.fixture.nativeElement as HTMLElement).querySelector<HTMLElement>('.skip-link')!;
    skip.focus();

    await harness.navigateByUrl('/knowledge#kb-0031');
    await harness.fixture.whenStable();

    expect(document.activeElement).toBe(skip);
  });

  it('signs out once, however often the button is pressed', async () => {
    let finish!: () => void;
    signOut.mockReturnValueOnce(new Promise<void>((resolve) => (finish = resolve)));
    vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    const fixture = TestBed.createComponent(Shell);
    await fixture.whenStable();
    const button = (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('.topbar > .btn')!;

    button.click();
    button.click();
    await fixture.whenStable();
    expect(button.disabled).toBe(true);
    finish();
    await fixture.whenStable();

    expect(signOut).toHaveBeenCalledTimes(1);
  });

  describe('for an Administrator', () => {
    beforeEach(() => user.set({ id: '1', userName: 'mlee', displayName: 'Marcus Lee', email: null, roles: ['Reader', 'Editor', 'Administrator'] }));
    afterEach(() => user.set({ id: '1', userName: 'mlee', displayName: 'Marcus Lee', email: null, roles: ['Reader', 'Editor'] }));

    async function shell() {
      const fixture = TestBed.createComponent(Shell);
      await fixture.whenStable();
      const page = fixture.nativeElement as HTMLElement;
      return { fixture, page, button: page.querySelector<HTMLButtonElement>('.user__btn')! };
    }

    it('makes the name an account menu instead of a Sign out button', async () => {
      const { page, button } = await shell();

      expect(button.getAttribute('aria-label')).toBe('Marcus Lee, Administrator, account menu');
      expect(button.getAttribute('aria-haspopup')).toBe('menu');
      expect(button.getAttribute('aria-expanded')).toBe('false');
      expect(page.querySelector('.topbar > .btn')).toBeNull();
      expect(page.querySelector('[role="menu"]')).toBeNull();
    });

    it('opens on the Administration pages and Sign out, with the first item focused', async () => {
      const { fixture, page, button } = await shell();

      button.click();
      await fixture.whenStable();

      const menu = page.querySelector('[role="menu"]')!;
      expect(button.getAttribute('aria-expanded')).toBe('true');
      expect(menu.getAttribute('aria-labelledby')).toBe('account-button');
      expect([...menu.querySelectorAll('[role="menuitem"]')].map((item) => item.textContent?.trim())).toEqual(['Export theme', 'Reminder settings', 'Reminders log', 'Sign out']);
      expect([...menu.querySelectorAll('a[role="menuitem"]')].map((item) => item.getAttribute('href'))).toEqual(['/settings/export-theme', '/settings/reminders', '/settings/reminders/log']);
      expect(menu.querySelector('[role="group"]')?.getAttribute('aria-label')).toBe('Administration');
      expect([...menu.children].every((child) => child.matches('[role="group"], [role="menuitem"], [role="separator"]'))).toBe(true);
      expect(document.activeElement?.textContent?.trim()).toBe('Export theme');
    });

    it('marks the page it is on', async () => {
      const harness = await RouterTestingHarness.create();
      await harness.navigateByUrl('/settings/reminders');
      await harness.fixture.whenStable();
      const page = harness.fixture.nativeElement as HTMLElement;
      page.querySelector<HTMLButtonElement>('.user__btn')!.click();
      await harness.fixture.whenStable();

      const items = [...page.querySelectorAll('a[role="menuitem"]')];
      expect(items.map((item) => item.getAttribute('aria-current'))).toEqual([null, 'page', null]);
    });

    it('moves through the items with the arrow keys and closes on Escape, back on the button', async () => {
      const { fixture, page, button } = await shell();
      button.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowUp', bubbles: true }));
      await fixture.whenStable();
      expect(document.activeElement?.textContent?.trim()).toBe('Sign out');

      const menu = page.querySelector('[role="menu"]')!;
      menu.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowDown', bubbles: true }));
      expect(document.activeElement?.textContent?.trim()).toBe('Export theme');
      menu.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
      await fixture.whenStable();

      expect(page.querySelector('[role="menu"]')).toBeNull();
      expect(document.activeElement).toBe(button);
    });

    it('closes when something else is clicked', async () => {
      const { fixture, page, button } = await shell();
      button.click();
      await fixture.whenStable();

      page.querySelector<HTMLElement>('main')!.click();
      await fixture.whenStable();

      expect(page.querySelector('[role="menu"]')).toBeNull();
    });

    it('signs out from the menu', async () => {
      const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
      const { fixture, page, button } = await shell();
      button.click();
      await fixture.whenStable();

      page.querySelector<HTMLButtonElement>('button[role="menuitem"]')!.click();
      await fixture.whenStable();

      expect(signOut).toHaveBeenCalled();
      expect(navigate).toHaveBeenCalledWith('/sign-in?reason=signed-out');
    });
  });
});
