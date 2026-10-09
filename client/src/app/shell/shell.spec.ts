import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router, withComponentInputBinding } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import type { MeResponse } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { PreferencesService, type Theme } from '../preferences/preferences.service';
import { UnsavedChanges } from '../shared/unsaved-changes';
import { supportDialogs } from '../testing';
import { Placeholder } from './placeholder';
import { Shell } from './shell';

describe('Shell', () => {
  const user = signal<MeResponse | null>({ id: '1', userName: 'mlee', displayName: 'Marcus Lee', email: null, roles: ['Reader', 'Editor'] });
  const signOut = vi.fn().mockResolvedValue(undefined);
  const flush = vi.fn().mockResolvedValue(undefined);

  beforeEach(async () => {
    supportDialogs();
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
              { path: 'admin/users', component: Placeholder, data: { heading: 'Users' } },
            ],
          },
        ], withComponentInputBinding()),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: AuthService, useValue: { user, signOut } },
        { provide: PreferencesService, useValue: { theme: signal<Theme>('system'), setTheme: vi.fn(), flush } },
      ],
    }).compileComponents();
  });

  /** The account menu, opened. */
  async function menu(fixture: ComponentFixture<Shell>): Promise<HTMLElement> {
    (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('.user__btn')!.click();
    await fixture.whenStable();
    return (fixture.nativeElement as HTMLElement).querySelector<HTMLElement>('[role="menu"]')!;
  }

  /** Signs out from the account menu. */
  async function signOutFromMenu(fixture: ComponentFixture<Shell>): Promise<void> {
    [...(await menu(fixture)).querySelectorAll<HTMLButtonElement>('[role="menuitem"]')].at(-1)!.click();
    await fixture.whenStable();
  }

  it('shows who is signed in and the main screens', async () => {
    const fixture = TestBed.createComponent(Shell);
    await fixture.whenStable();
    const page = fixture.nativeElement as HTMLElement;

    expect(page.querySelector('.user__name')?.textContent).toBe('Marcus Lee');
    expect(page.querySelector('.user__role')?.textContent).toBe('Editor');
    expect(page.querySelector('.avatar')?.textContent).toBe('ML');
    expect([...page.querySelectorAll('.rail__link')].map((link) => link.textContent?.trim())).toEqual(['Dashboard', 'Systems', 'Knowledge', 'Search']);
    expect(page.querySelector('.rail__sep')).toBeNull();
  });

  it('asks about unsaved changes before signing out, and stays signed in when asked to', async () => {
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    const confirmLeave = vi.fn().mockResolvedValue(false);
    TestBed.inject(UnsavedChanges).register({ hasUnsavedChanges: () => true, confirmLeave });
    const fixture = TestBed.createComponent(Shell);
    await fixture.whenStable();

    await signOutFromMenu(fixture);

    expect(confirmLeave).toHaveBeenCalled();
    expect(signOut).not.toHaveBeenCalled();
    expect(navigate).not.toHaveBeenCalled();
  });

  it('signs out and goes to the sign-in page, which says the user is signed out', async () => {
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    const fixture = TestBed.createComponent(Shell);
    await fixture.whenStable();

    await signOutFromMenu(fixture);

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

    await signOutFromMenu(fixture);

    expect(order).toEqual(['flush', 'signOut']);
  });

  it('names the person and their role on the account button, for a screen reader', async () => {
    const fixture = TestBed.createComponent(Shell);
    await fixture.whenStable();
    const button = (fixture.nativeElement as HTMLElement).querySelector('.user__btn')!;

    expect(button.getAttribute('aria-label')).toBe('Marcus Lee, Editor, account menu');
    expect(button.getAttribute('aria-haspopup')).toBe('menu');
    expect(button.getAttribute('aria-expanded')).toBe('false');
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

  it('signs out once, however often Sign out is pressed', async () => {
    let finish!: () => void;
    signOut.mockReturnValueOnce(new Promise<void>((resolve) => (finish = resolve)));
    vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    const fixture = TestBed.createComponent(Shell);
    await fixture.whenStable();

    await signOutFromMenu(fixture);
    await signOutFromMenu(fixture);
    finish();
    await fixture.whenStable();

    expect(signOut).toHaveBeenCalledTimes(1);
  });

  it('has an account menu for everyone: who they are, their role ladder, Change your password and Sign out', async () => {
    user.set({ id: '1', userName: 'mlee', displayName: 'Marcus Lee', email: 'marcus.lee@riverton.example', roles: ['Reader', 'Editor'] });
    const fixture = TestBed.createComponent(Shell);
    await fixture.whenStable();

    const opened = await menu(fixture);
    user.set({ id: '1', userName: 'mlee', displayName: 'Marcus Lee', email: null, roles: ['Reader', 'Editor'] });

    expect(opened.getAttribute('aria-labelledby')).toBe('account-button');
    expect(opened.querySelector('.umenu__me')?.getAttribute('aria-hidden')).toBe('true');
    expect([...opened.querySelectorAll('.umenu__name, .umenu__sub')].map((line) => line.textContent?.trim())).toEqual(['Marcus Lee', 'mlee', 'marcus.lee@riverton.example']);
    expect([...opened.querySelectorAll('.rl i')].map((cell) => `${cell.textContent}${cell.classList.contains('on') ? '+' : '-'}`)).toEqual(['R+', 'E+', 'A-']);
    expect(opened.querySelector('.umenu__role')?.textContent?.trim()).toBe('REAEditor');
    expect([...opened.querySelectorAll('[role="menuitem"]')].map((item) => item.textContent?.trim())).toEqual(['Change your password', 'Sign out']);
    expect([...opened.children].every((child) => child.matches('[role="menuitem"], [role="separator"], [aria-hidden="true"]'))).toBe(true);
    expect(document.activeElement?.textContent?.trim()).toBe('Change your password');
  });

  it('opens Change your password from the menu, and puts the focus back on the button when it closes', async () => {
    const fixture = TestBed.createComponent(Shell);
    await fixture.whenStable();
    const page = fixture.nativeElement as HTMLElement;

    (await menu(fixture)).querySelector<HTMLButtonElement>('[role="menuitem"]')!.click();
    await fixture.whenStable();
    await vi.waitFor(() => expect(page.querySelector('app-change-password-dialog dialog')).not.toBeNull());
    await fixture.whenStable();

    expect(page.querySelector('[role="menu"]')).toBeNull();
    const dialog = page.querySelector<HTMLDialogElement>('app-change-password-dialog dialog')!;
    expect(dialog.open).toBe(true);
    dialog.close();
    await fixture.whenStable();

    expect(page.querySelector('app-change-password-dialog')).toBeNull();
    expect(document.activeElement).toBe(page.querySelector('.user__btn'));
  });

  describe('for an Administrator', () => {
    beforeEach(() => user.set({ id: '1', userName: 'mlee', displayName: 'Marcus Lee', email: null, roles: ['Reader', 'Editor', 'Administrator'] }));
    afterEach(() => user.set({ id: '1', userName: 'mlee', displayName: 'Marcus Lee', email: null, roles: ['Reader', 'Editor'] }));

    it('adds Admin to the rail, set apart by a hairline, marked on every admin page', async () => {
      const harness = await RouterTestingHarness.create();
      await harness.navigateByUrl('/admin/users');
      await harness.fixture.whenStable();
      const page = harness.fixture.nativeElement as HTMLElement;

      const links = [...page.querySelectorAll('.rail__link')];
      expect(links.map((link) => link.textContent?.trim())).toEqual(['Dashboard', 'Systems', 'Knowledge', 'Search', 'Admin']);
      expect(links.at(-1)!.getAttribute('href')).toBe('/admin');
      expect(links.at(-1)!.getAttribute('aria-current')).toBe('page');
      expect(links.at(-1)!.previousElementSibling!.matches('.rail__sep[aria-hidden="true"]')).toBe(true);
    });

    it('keeps only the person’s own things in the account menu, the ladder full', async () => {
      const fixture = TestBed.createComponent(Shell);
      await fixture.whenStable();

      const opened = await menu(fixture);

      expect((fixture.nativeElement as HTMLElement).querySelector('.user__btn')!.getAttribute('aria-label')).toBe('Marcus Lee, Administrator, account menu');
      expect([...opened.querySelectorAll('.rl i.on')].length).toBe(3);
      expect([...opened.querySelectorAll('[role="menuitem"]')].map((item) => item.textContent?.trim())).toEqual(['Change your password', 'Sign out']);
    });

    it('moves through the items with the arrow keys and closes on Escape, back on the button', async () => {
      const fixture = TestBed.createComponent(Shell);
      await fixture.whenStable();
      const page = fixture.nativeElement as HTMLElement;
      const button = page.querySelector<HTMLButtonElement>('.user__btn')!;
      button.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowUp', bubbles: true }));
      await fixture.whenStable();
      expect(document.activeElement?.textContent?.trim()).toBe('Sign out');

      const opened = page.querySelector('[role="menu"]')!;
      opened.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowDown', bubbles: true }));
      expect(document.activeElement?.textContent?.trim()).toBe('Change your password');
      opened.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
      await fixture.whenStable();

      expect(page.querySelector('[role="menu"]')).toBeNull();
      expect(document.activeElement).toBe(button);
    });

    it('closes when something else is clicked', async () => {
      const fixture = TestBed.createComponent(Shell);
      await fixture.whenStable();
      const page = fixture.nativeElement as HTMLElement;
      await menu(fixture);

      page.querySelector<HTMLElement>('main')!.click();
      await fixture.whenStable();

      expect(page.querySelector('[role="menu"]')).toBeNull();
    });
  });
});
