import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { Icon, type IconName } from '../shared/icon';
import { PreferencesService, type Theme } from './preferences.service';

/**
 * System / Light / Dark, as a selector plate with a lamp on the chosen position (the 2a samples' top bar). The choice
 * is saved to the user's preferences, so it follows them to any browser.
 */
@Component({
  selector: 'app-theme-switch',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="theme" role="group" aria-labelledby="theme-k">
      <span class="theme__k" id="theme-k">Theme</span>
      @for (option of options; track option.theme) {
        <button type="button" [attr.aria-pressed]="preferences.theme() === option.theme" (click)="preferences.setTheme(option.theme)">
          <app-icon [name]="option.icon" size="xs" /><span class="theme__txt">{{ option.label }}</span>
        </button>
      }
    </div>
  `,
  styles: `
    .theme {
      display: inline-flex; align-items: stretch; height: var(--control-h-sm);
      border: var(--line) solid var(--c-steel); border-radius: var(--r-1);
      background: var(--c-raised); overflow: hidden;
    }
    .theme__k {
      display: flex; align-items: center; padding: 0 var(--s-2);
      background: var(--c-block); color: var(--c-on-block);
      font: 700 var(--fs-3xs)/1 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase;
    }
    button {
      display: inline-flex; align-items: center; gap: var(--s-1);
      padding: 0 var(--s-2); border: 0; background: transparent; color: var(--c-steel);
      font-size: var(--fs-sm); font-weight: 500; white-space: nowrap;
    }
    button + button { border-left: var(--line) solid var(--c-hairline); }
    button::before {
      content: ''; width: var(--lamp); height: var(--lamp); flex: none;
      border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); background: transparent;
    }
    button:hover { color: var(--c-ink); background: var(--c-row-hover); }
    button[aria-pressed='true'] { color: var(--c-ink); font-weight: 600; }
    button[aria-pressed='true']::before { background: var(--c-amber); border-color: var(--c-amber-line); }
    button:focus-visible { outline-offset: calc(-1 * var(--line-2)); }
    @media (max-width: 900px) {
      .theme__txt { position: absolute; width: 1px; height: 1px; overflow: hidden; clip: rect(0 0 0 0); }
    }
    @media (max-width: 520px) {
      .theme__k { display: none; }
    }
    @media (forced-colors: active) {
      button[aria-pressed='true'] { outline: var(--line-2) solid; outline-offset: calc(-1 * var(--line-2) - var(--s-0)); }
      button[aria-pressed='true']::before { forced-color-adjust: none; background: Highlight; border-color: Highlight; }
      .theme__k { border: var(--line) solid; }
    }
  `,
})
export class ThemeSwitch {
  protected readonly preferences = inject(PreferencesService);

  protected readonly options: readonly { theme: Theme; label: string; icon: IconName }[] = [
    { theme: 'system', label: 'System', icon: 'monitor' },
    { theme: 'light', label: 'Light', icon: 'sun' },
    { theme: 'dark', label: 'Dark', icon: 'moon' },
  ];
}
