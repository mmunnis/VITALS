import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import type { SignInSettings } from '../api/types';
import { CLOCK } from '../shared/dates';
import { listed } from './admin-words';
import { administrators, momentWords, refusalWords } from './sign-in-words';

/**
 * How sign-in stands (the admin sample's status plate), from what is saved: the mode, the tenant, one cell per active
 * account (solid when linked to Microsoft, a dashed slot when not yet, amber when it can't link: no email), the
 * Administrators linked, the last Microsoft sign-in, the refusals of the last 7 days, and in SSO only the last
 * password sign-in.
 */
@Component({
  selector: 'app-sign-in-status',
  imports: [RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="splate" aria-labelledby="ss-title">
      <div class="splate__head">
        <div class="splate__k" [class.is-on]="mode() !== 'local'" aria-hidden="true">
          <span class="splate__big">{{ mode() === 'sso' ? 'SSO' : mode() === 'hybrid' ? 'Hybrid' : 'Local' }}</span><span class="splate__small">{{ mode() === 'sso' ? 'Only' : 'Sign-in mode' }}</span>
        </div>
        <div class="splate__txt">
          @switch (mode()) {
            @case ('hybrid') { <h2 id="ss-title">Microsoft and passwords</h2><p>Anyone with a VITALS account can use either.</p> }
            @case ('sso') { <h2 id="ss-title">Microsoft only</h2><p>Administrators can still use a password, from a small link.</p> }
            @default { <h2 id="ss-title">Passwords only</h2><p>{{ notSetUp() ? 'Microsoft sign-in isn’t set up. Fill in Microsoft Entra ID, test it, then choose Hybrid.' : 'Microsoft sign-in is off.' }}</p> }
          }
        </div>
      </div>
      <dl>
        <div>
          <dt class="label">Microsoft</dt>
          <dd>
            @if (notSetUp()) {
              Not set up
            } @else {
              {{ settings().tenantName ?? 'Microsoft Entra ID' }}@if (settings().tenantId; as tenant) {<small class="mono">Tenant {{ tenant.slice(0, 8) }}…</small>}
            }
          </dd>
        </div>
        @if (notSetUp()) {
          <div>
            <dt class="label">Accounts</dt>
            <dd>{{ accounts().length }} active<small>They link to Microsoft one by one, at each person’s first Microsoft sign-in.</small></dd>
          </div>
        } @else {
          <div>
            <dt class="label">Linked</dt>
            <dd>
              {{ linked().length }} of {{ accounts().length }} active accounts
              <span class="lcells" aria-hidden="true">@for (account of accounts(); track account.id) {<i [class.on]="account.linked" [class.no]="!account.linked && !account.hasEmail">{{ account.role?.[0] ?? '–' }}</i>}</span>
              <span class="lcells__key" aria-hidden="true"><span>Linked</span><span class="k-off">Not yet</span><span class="k-no">Can’t link: no email</span></span>
              @if (notLinked().length > 0) {
                <span class="sr-only">Not linked yet: {{ listed(notLinked()) }}.</span>
                <small><a routerLink="/admin/users" [queryParams]="{ microsoft: 'notLinked' }">See who isn’t linked</a></small>
              }
            </dd>
          </div>
          <div>
            <dt class="label">Admin&shy;istrators</dt>
            <dd>{{ linkedAdmins().length }} of {{ admins().length }} linked<small>{{ adminsLine() }}</small></dd>
          </div>
          <div>
            <dt class="label">Last Microsoft sign-in</dt>
            <dd>
              @if (settings().status.lastMicrosoftSignIn; as last) {
                {{ moment(last.at) }}<small>{{ last.displayName }}</small>
              } @else {
                Never
              }
            </dd>
          </div>
          <div>
            <dt class="label">Refused, 7 days</dt>
            <dd>{{ refused().main }}@if (refused().small) {<small>{{ refused().small }}</small>}</dd>
          </div>
          @if (mode() === 'sso') {
            <div>
              <dt class="label">Password sign-in</dt>
              <dd>Administrators only<small>Last used: {{ lastPassword() }}</small></dd>
            </div>
          }
        }
      </dl>
      <div class="splate__foot"><span>Changes here go in the audit log. The secret is recorded only as changed.</span></div>
    </section>
  `,
  styles: `
    :host { --rl-cell-lg: 22px; display: block; }
    .splate { background: var(--c-raised); border: var(--line-2) solid var(--c-plate-edge); border-radius: var(--r-2); box-shadow: var(--sh-1); overflow: hidden; }
    .splate__head { display: grid; grid-template-columns: auto minmax(0, 1fr); border-bottom: var(--line-2) solid var(--c-plate-edge); }
    .splate__k { display: flex; flex-direction: column; align-items: center; justify-content: center; gap: var(--s-1); min-width: var(--plate-block); padding: var(--s-3) var(--s-4); background: var(--c-block); color: var(--c-on-block); border-right: var(--line-2) solid var(--c-plate-edge); }
    .splate__big { font: 700 var(--fs-2xl)/0.85 var(--f-label); }
    .splate__small { font: 700 var(--fs-3xs)/1.2 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; color: var(--c-on-block-dim); }
    .splate__k.is-on { background: var(--c-go); color: var(--c-on-go); }
    .splate__k.is-on .splate__small { color: var(--c-on-go); }
    .splate__txt { padding: var(--s-3) var(--s-4); display: flex; flex-direction: column; justify-content: center; gap: var(--s-1); font-size: var(--fs-sm); color: var(--c-steel); }
    .splate__txt h2 { font: 600 var(--fs-base)/1.35 var(--f-body); color: var(--c-ink); }
    dl { display: grid; margin: 0; }
    dl > div { display: grid; grid-template-columns: var(--splate-k) minmax(0, 1fr); gap: var(--s-3); padding: var(--s-2) var(--s-4); border-bottom: var(--line) solid var(--c-hairline); font-size: var(--fs-sm); }
    dl > div:last-child { border-bottom: 0; }
    dd { margin: 0; min-width: 0; }
    dd small { display: block; color: var(--c-steel); font-size: var(--fs-xs); }
    .lcells { display: flex; flex-wrap: wrap; gap: var(--s-0); margin-top: var(--s-1); }
    .lcells i { display: grid; place-items: center; width: var(--rl-cell-lg); height: var(--rl-cell-lg); border: var(--line) dashed var(--c-steel); border-radius: var(--r-1); font: 700 var(--fs-3xs)/1 var(--f-label); font-style: normal; color: var(--c-steel); }
    .lcells i.on { border-style: solid; border-color: var(--c-block); background: var(--c-block); color: var(--c-on-block); }
    .lcells i.no { border-color: var(--c-amber-line); background: var(--c-amber-soft); color: var(--c-ink); }
    .lcells__key { display: flex; flex-wrap: wrap; gap: var(--s-1) var(--s-3); margin-top: var(--s-1); font-size: var(--fs-xs); color: var(--c-steel); }
    .lcells__key span { display: inline-flex; align-items: center; gap: var(--s-1); }
    .lcells__key span::before { content: ''; width: var(--s-2); height: var(--s-2); border: var(--line) solid var(--c-block); background: var(--c-block); }
    .lcells__key .k-off::before { background: transparent; border: var(--line) dashed var(--c-steel); }
    .lcells__key .k-no::before { background: var(--c-amber-soft); border: var(--line) dashed var(--c-amber-line); }
    .splate__foot { padding: var(--s-2) var(--s-4); border-top: var(--line-2) solid var(--c-plate-edge); background: var(--c-panel); font-size: var(--fs-sm); color: var(--c-steel); }
    @media (forced-colors: active) {
      .lcells i, .lcells__key span::before { forced-color-adjust: none; border-color: GrayText; color: GrayText; background: Canvas; }
      .lcells i.on, .lcells__key span:not(.k-off):not(.k-no)::before { background: CanvasText; color: Canvas; border-color: CanvasText; }
    }
  `,
})
export class SignInStatusPlate {
  private readonly now = inject(CLOCK);

  /** The settings as saved, with how sign-in stands. */
  readonly settings = input.required<SignInSettings>();

  protected readonly listed = listed;
  protected readonly mode = computed(() => this.settings().mode);
  protected readonly notSetUp = computed(() => !this.settings().tenantId && !this.settings().clientId && !this.settings().clientSecret.set);
  protected readonly accounts = computed(() => this.settings().status.accounts);
  protected readonly linked = computed(() => this.accounts().filter((a) => a.linked));
  protected readonly notLinked = computed(() => this.accounts().filter((a) => !a.linked).map((a) => a.displayName));
  protected readonly admins = computed(() => administrators(this.accounts()));
  protected readonly linkedAdmins = computed(() => this.admins().filter((a) => a.linked));
  protected readonly refused = computed(() => refusalWords(this.settings().status));

  protected readonly adminsLine = computed(() => {
    const linked = this.linkedAdmins().map((a) => a.displayName);
    return linked.length === 0 ? 'SSO only needs at least one' : `${listed(linked)}${linked.length === 1 && this.admins().length > 1 ? ' only' : ''}`;
  });

  protected readonly lastPassword = computed(() => {
    const last = this.settings().status.lastPasswordSignIn;
    return last ? `${this.moment(last.at)}, by ${last.displayName}` : 'never';
  });

  protected moment(at: string): string {
    return momentWords(at, this.now());
  }
}
