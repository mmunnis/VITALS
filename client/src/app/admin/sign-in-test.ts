import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import type { SignInTest } from '../api/types';
import { CLOCK } from '../shared/dates';
import { Icon } from '../shared/icon';
import { actionFailure, validationErrors } from '../shared/problems';
import { AdminIcon } from './admin-icon';
import { SignInSettingsService } from './sign-in-settings.service';
import { testWords } from './sign-in-words';

/**
 * "Test the connection" (the admin sample's 04): asks Microsoft, from this server, for the tenant's sign-in details and
 * whether it knows the client ID, using what is on the page, saved or not. Nobody is signed in. The result says what
 * answered, from which server, and what Microsoft or the network said.
 */
@Component({
  selector: 'app-sign-in-test',
  imports: [AdminIcon, Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="field">
      <div class="actions">
        <button class="btn" type="button" aria-describedby="test-help" [attr.aria-disabled]="testing() ? 'true' : null" (click)="run()">
          @if (testing()) {
            <span class="spin" aria-hidden="true"><i></i><i></i><i></i></span>Testing…
          } @else {
            <app-admin-icon name="globe" />Test the connection
          }
        </button>
      </div>
      <p class="help" id="test-help">Asks Microsoft for the tenant’s sign-in details and checks it knows the client ID. It uses what’s on this page, saved or not, and doesn’t sign anyone in.</p>
    </div>
    <div role="status" aria-live="polite">
      @if (missing()) {
        <div class="testres is-fail">
          <app-icon name="alert" />
          <strong>Fill in the tenant ID and client ID first</strong>
          <p>The test asks Microsoft about both.</p>
        </div>
      } @else if (words(); as w) {
        <div class="testres" [class.is-ok]="w.ok" [class.is-fail]="!w.ok">
          <app-icon [name]="w.ok ? 'check' : 'alert'" />
          <strong>{{ w.title }}</strong>
          <p>{{ w.lead }}</p>
          @if (w.checks.length > 0) {
            <ul class="checks">
              @for (check of w.checks; track check.label) {
                <li [class.is-fail]="check.state === 'fail'" [class.is-skip]="check.state === 'skip'"><span><b>{{ check.label }}</b> · {{ check.text }}</span></li>
              }
            </ul>
          }
          @if (w.said) {
            <p class="said">{{ w.said }}</p>
          }
        </div>
      }
      @if (problem(); as problem) {
        <p class="ferror"><app-icon name="alert" size="xs" /><span>{{ problem }}</span></p>
      }
    </div>
  `,
  styles: `
    :host { display: flex; flex-direction: column; gap: var(--s-3); }
    .testres { display: grid; grid-template-columns: auto minmax(0, 1fr); gap: var(--s-1) var(--s-3); padding: var(--s-3) var(--s-4); border: var(--line) solid var(--c-hairline-strong); border-left-width: var(--s-1); border-radius: var(--r-1); font-size: var(--fs-sm); }
    .testres > :not(app-icon) { grid-column: 2; }
    .testres strong { font-size: var(--fs-md); }
    .testres.is-ok { border-color: var(--c-go); background: var(--c-go-soft); }
    .testres.is-ok app-icon { color: var(--c-go); }
    .testres.is-fail { border-color: var(--c-red); background: var(--c-red-soft); }
    .testres.is-fail app-icon { color: var(--c-red); }
    .checks { display: flex; flex-direction: column; gap: var(--s-1); margin-top: var(--s-2); }
    .checks li { display: grid; grid-template-columns: auto minmax(0, 1fr); gap: var(--s-2); align-items: baseline; }
    .checks li::before { content: ''; width: var(--s-2); height: var(--s-2); background: var(--c-go); border: var(--line) solid var(--c-go); }
    .checks li.is-fail::before { background: var(--c-red); border-color: var(--c-red); }
    .checks li.is-skip::before { background: transparent; border: var(--line) dashed var(--c-steel); }
    .checks b { font-weight: 600; }
    .said { font: 400 var(--fs-mono-sm)/1.5 var(--f-mono); color: var(--c-ink); background: var(--c-raised); border: var(--line) solid var(--c-hairline); border-radius: var(--r-1); padding: var(--s-1) var(--s-2); overflow-wrap: anywhere; }
    @media (forced-colors: active) { .checks li::before { forced-color-adjust: none; border-color: CanvasText; background: CanvasText; } .checks li.is-skip::before { background: Canvas; } }
  `,
})
export class SignInTestButton {
  private readonly settings = inject(SignInSettingsService);
  private readonly now = inject(CLOCK);

  /** The tenant and client IDs on the page. */
  readonly tenantId = input.required<string>();
  readonly clientId = input.required<string>();
  /** The tenant's name on the page, saved or not: the result names the tenant by it. */
  readonly tenantName = input('');

  protected readonly testing = signal(false);
  protected readonly missing = signal(false);
  private readonly result = signal<{ readonly test: SignInTest; readonly at: Date } | null>(null);
  protected readonly problem = signal<string | null>(null);

  protected readonly words = computed(() => {
    const result = this.result();
    return result ? testWords({ ...result.test, tenantName: this.tenantName().trim() || result.test.tenantName }, result.at) : null;
  });

  protected async run(): Promise<void> {
    if (this.testing()) {
      return;
    }

    this.result.set(null);
    this.problem.set(null);
    this.missing.set(!this.tenantId().trim() || !this.clientId().trim());
    if (this.missing()) {
      return;
    }

    this.testing.set(true);
    try {
      const test = await this.settings.test({ tenantId: this.tenantId().trim(), clientId: this.clientId().trim() });
      this.result.set({ test, at: this.now() });
    } catch (error) {
      const errors = validationErrors(error);
      this.problem.set(errors ? Object.values(errors).flat().join(' ') : actionFailure(error, 'test the connection'));
    } finally {
      this.testing.set(false);
    }
  }
}
