import { ChangeDetectionStrategy, Component, computed, inject, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';
import type { AuthMode, SignInAccount } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { Icon } from '../shared/icon';
import { MicrosoftMark } from '../shared/microsoft-mark';
import { initials } from './admin-words';
import { MicrosoftTag } from './microsoft-tag';
import { MODE_NAMES, administrators, modeEffect } from './sign-in-words';

/**
 * Under the mode plates, once another mode is chosen (the admin sample): what saving it does, or, for SSO only while no
 * Administrator has signed in with Microsoft, why it can't be saved yet (the lock-out guard), with each Administrator
 * and "Sign out and sign in with Microsoft" (offered while Microsoft sign-in is on).
 */
@Component({
  selector: 'app-sign-in-effect',
  imports: [Icon, MicrosoftMark, MicrosoftTag, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (lockedOut()) {
      <section class="notice notice--err notice--stack" aria-labelledby="lock-t">
        <div class="notice__k"><span class="notice__big">0</span><span class="notice__small">Administrators<br />linked</span></div>
        <div class="notice__txt">
          <h2 id="lock-t" tabindex="-1">SSO only can’t be turned on yet</h2>
          <p>
            Before passwords stop for everyone else, an Administrator has to show that Microsoft sign-in works by signing in with it.
            {{ admins().length === 2 ? 'Neither Administrator has yet.' : 'No Administrator has yet.' }}
            @if (saved() === 'hybrid') {
              Sign out, sign in with Microsoft, then come back and choose SSO only.
            } @else {
              Save Hybrid first: Microsoft sign-in has to be on to sign in with it. Then sign out, sign in with Microsoft, and come back.
            }
          </p>
          <div class="whochips">
            @for (admin of admins(); track admin.id) {
              <span class="whochip">
                <span class="avatar" aria-hidden="true">{{ initials(admin.displayName) }}</span>
                <span><b>{{ admin.displayName }}{{ admin.id === me() ? ' (you)' : '' }}</b><app-ms-tag kind="off" label="Not linked" /></span>
              </span>
            }
          </div>
        </div>
        @if (saved() === 'hybrid') {
          <div class="notice__act"><button class="btn btn--sm" type="button" (click)="signInWithMicrosoft.emit()"><app-microsoft-mark size="xs" />Sign out and sign in with Microsoft</button></div>
        }
      </section>
    } @else if (saved() !== mode()) {
      <div class="whatnext">
        <p class="whatnext__k"><span class="label">When you save</span><span class="help">{{ names[saved()] }} to {{ names[mode()] }}</span></p>
        <ul class="whatlist">
          @for (item of items(); track $index) {
            <li [class.is-warn]="item.warn">
              @if (item.icon === 'microsoft') { <app-microsoft-mark /> } @else { <app-icon [name]="item.icon" /> }
              <span>@if (item.lead) {<b>{{ item.lead }}</b>}{{ item.text }}@if (item.link; as link) {{{ ' ' }}<a class="lnk" [routerLink]="['/admin/users', link.userName]">{{ link.label }}</a>}</span>
            </li>
          }
        </ul>
      </div>
    }
  `,
  styles: `
    :host { display: block; }
    :host:empty { display: none; }
    .whatnext { display: flex; flex-direction: column; gap: var(--s-2); }
    .whatnext__k { display: flex; align-items: center; gap: var(--s-2); }
    .whatlist { display: flex; flex-direction: column; border: var(--line) solid var(--c-hairline); border-radius: var(--r-1); }
    .whatlist li { display: grid; grid-template-columns: auto minmax(0, 1fr); gap: var(--s-3); align-items: start; padding: var(--s-2) var(--s-3); border-bottom: var(--line) solid var(--c-hairline); font-size: var(--fs-sm); }
    .whatlist li:last-child { border-bottom: 0; }
    .whatlist li > :first-child { color: var(--c-steel); }
    .whatlist li.is-warn { background: var(--c-amber-soft); }
    .whatlist li.is-warn > :first-child { color: var(--c-ink); }
    .whatlist b { font-weight: 600; }
    .lnk { white-space: nowrap; }
    .notice--stack { grid-template-columns: auto minmax(0, 1fr); }
    .notice--stack .notice__act { grid-column: 1 / -1; justify-content: flex-start; border-top: var(--line) solid var(--c-hairline); }
    .notice--stack .notice__k { min-width: var(--spine-w); padding: var(--s-3); }
    .whochips { display: flex; flex-wrap: wrap; gap: var(--s-2); margin-top: var(--s-2); }
    .whochip { display: inline-flex; align-items: center; gap: var(--s-2); padding: var(--s-1) var(--s-2) var(--s-1) var(--s-1); border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); background: var(--c-panel); font-size: var(--fs-sm); color: var(--c-ink); }
    .whochip .avatar { width: var(--avatar); height: var(--avatar); font-size: var(--fs-sm); }
    .whochip b { display: block; font-weight: 600; line-height: 1.3; }
    @media (max-width: 520px) { .notice--stack { grid-template-columns: minmax(0, 1fr); } .notice--stack .notice__act { grid-column: 1; } }
  `,
})
export class SignInEffect {
  private readonly auth = inject(AuthService);

  readonly mode = input.required<AuthMode>();
  readonly saved = input.required<AuthMode>();
  readonly accounts = input.required<readonly SignInAccount[]>();

  /** "Sign out and sign in with Microsoft". */
  readonly signInWithMicrosoft = output();

  protected readonly names = MODE_NAMES;
  protected readonly initials = initials;
  protected readonly me = computed(() => this.auth.user()?.id);
  protected readonly admins = computed(() => administrators(this.accounts()));

  /** SSO only, chosen, while no active Administrator is linked: the API would refuse it. */
  readonly lockedOut = computed(() => this.mode() === 'sso' && this.saved() !== 'sso' && !this.admins().some((a) => a.linked));

  protected readonly items = computed(() => modeEffect(this.saved(), this.mode(), this.accounts()));
}
