import { computed, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { PreferencesService, type Theme } from './preferences.service';
import { ThemeSwitch } from './theme-switch';

describe('ThemeSwitch', () => {
  const theme = signal<Theme>('system');
  const setTheme = vi.fn((value: Theme) => theme.set(value));

  beforeEach(() => {
    theme.set('system');
    setTheme.mockClear();
    TestBed.configureTestingModule({
      providers: [{ provide: PreferencesService, useValue: { theme: computed(() => theme()), setTheme } }],
    });
  });

  it('offers System, Light and Dark as a group, with the current one pressed', async () => {
    const fixture = TestBed.createComponent(ThemeSwitch);
    await fixture.whenStable();
    const page = fixture.nativeElement as HTMLElement;
    const buttons = [...page.querySelectorAll('button')];

    expect(page.querySelector('[role="group"]')?.getAttribute('aria-labelledby')).toBe('theme-k');
    expect(page.querySelector('#theme-k')?.textContent).toBe('Theme');
    expect(buttons.map((b) => b.textContent?.trim())).toEqual(['System', 'Light', 'Dark']);
    expect(buttons.map((b) => b.getAttribute('aria-pressed'))).toEqual(['true', 'false', 'false']);
  });

  it('saves the theme chosen and shows it pressed', async () => {
    const fixture = TestBed.createComponent(ThemeSwitch);
    await fixture.whenStable();
    const dark = [...(fixture.nativeElement as HTMLElement).querySelectorAll('button')][2]!;

    dark.click();
    await fixture.whenStable();

    expect(setTheme).toHaveBeenCalledWith('dark');
    expect(dark.getAttribute('aria-pressed')).toBe('true');
  });
});
