import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import type { UserDetail } from '../api/types';
import { Icon } from '../shared/icon';
import { MicrosoftMark } from '../shared/microsoft-mark';
import { AdminIcon } from './admin-icon';
import { firstName, roleOf } from './users-words';

/**
 * The link on an account's page (the SSO samples): two jacks and the cord between them. The VITALS account on the left,
 * the Microsoft identity on the right; unlinked, the cord hangs loose and the right jack is an empty slot (amber, with
 * "Add …’s email", when there is no email to match).
 */
@Component({
  selector: 'app-microsoft-patch',
  imports: [AdminIcon, Icon, MicrosoftMark],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="patch">
      <div class="jack">
        <div class="jack__k"><span>VITALS account</span><span>{{ role() ?? 'No role' }}</span></div>
        <div class="jack__v">{{ user().userName }}</div>
        <div class="jack__sub">{{ user().email ?? 'No email' }}</div>
      </div>
      <div class="cord" [class.cord--open]="!user().microsoft" [class.cord--warn]="!user().microsoft && !user().email" aria-hidden="true">
        <span class="cord__plug"><app-icon name="link" /></span><span class="cord__lbl">{{ user().microsoft ? 'Linked' : user().email ? 'Not linked' : 'Can’t link' }}</span>
      </div>
      @if (user().microsoft; as link) {
        <div class="jack">
          <div class="jack__k"><app-microsoft-mark size="xs" /><span>Microsoft</span><span>{{ detail().microsoft.tenantName ?? '' }}</span></div>
          <div class="jack__v">{{ link.email }}</div>
          <div class="jack__sub">Object ID <span class="mono">{{ link.objectId }}</span></div>
        </div>
      } @else if (!user().email) {
        <div class="jack jack--empty jack--warn">
          <div class="jack__k"><app-microsoft-mark size="xs" /><span>Microsoft</span></div>
          <div class="jack__v jack__v--big">Can’t link</div>
          <div class="jack__sub">A Microsoft sign-in is matched to an account by email, and {{ first() }}’s account has none.</div>
          <div class="actions"><button class="btn btn--sm" type="button" (click)="addEmail.emit()"><app-admin-icon name="at" size="xs" />Add {{ first() }}’s email</button></div>
        </div>
      } @else {
        <div class="jack jack--empty">
          <div class="jack__k"><app-microsoft-mark size="xs" /><span>Microsoft</span></div>
          <div class="jack__v jack__v--big">Not linked yet</div>
          <div class="jack__sub">Links at {{ first() }}’s first Microsoft sign-in whose email is <span class="mono">{{ user().email }}</span>.</div>
        </div>
      }
    </div>
  `,
  styles: `
    :host { --cord-w: 132px; display: block; }
    .patch { display: grid; grid-template-columns: minmax(0, 1fr) var(--cord-w) minmax(0, 1fr); align-items: stretch; padding: var(--s-4) var(--s-5) var(--s-5); }
    .jack { display: flex; flex-direction: column; min-width: 0; border: var(--line-2) solid var(--c-plate-edge); border-radius: var(--r-2); background: var(--c-raised); overflow: hidden; }
    .jack__k { display: flex; align-items: center; gap: var(--s-2); padding: var(--s-1) var(--s-3); background: var(--c-block); color: var(--c-on-block); font: 700 var(--fs-3xs)/1.6 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; }
    .jack__k span + span { margin-left: auto; color: var(--c-on-block-dim); }
    .jack__v { padding: var(--s-3) var(--s-3) var(--s-1); font: 500 var(--fs-mono)/1.45 var(--f-mono); color: var(--c-ink); overflow-wrap: anywhere; }
    .jack__v--big { font: 700 var(--fs-xl)/1.1 var(--f-label); }
    .jack__sub { padding: 0 var(--s-3) var(--s-3); font-size: var(--fs-xs); color: var(--c-steel); overflow-wrap: anywhere; }
    .jack--empty { border-style: dashed; border-color: var(--c-steel); background: transparent; }
    .jack--empty .jack__k { background: transparent; color: var(--c-steel); border-bottom: var(--line) dashed var(--c-steel); }
    .jack--empty .jack__v { color: var(--c-steel); }
    .jack--warn { border-color: var(--c-amber-line); background: var(--c-amber-soft); }
    .jack--warn .jack__k, .jack--warn .jack__v { color: var(--c-ink); }
    .jack .actions { padding: 0 var(--s-3) var(--s-3); }
    .cord { position: relative; display: grid; place-items: center; min-height: var(--spine-w); }
    .cord::before { content: ''; position: absolute; left: 0; right: 0; top: 50%; border-top: var(--line-3) solid var(--c-plate-edge); }
    .cord__plug { position: relative; z-index: 1; display: grid; place-items: center; width: var(--cls-md); height: var(--cls-md); background: var(--c-block); color: var(--c-on-block); border: var(--line-2) solid var(--c-plate-edge); border-radius: var(--r-1); }
    .cord__lbl { position: absolute; left: 0; right: 0; top: calc(50% + var(--cls-md) / 2 + var(--s-1)); text-align: center; font: 700 var(--fs-3xs)/1.3 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; color: var(--c-steel); }
    .cord--open::before { right: 50%; }
    .cord--open .cord__plug { background: var(--c-raised); color: var(--c-steel); border-style: dashed; border-color: var(--c-steel); }
    .cord--warn .cord__plug { background: var(--c-amber-soft); color: var(--c-ink); border-color: var(--c-amber-line); }
    @media (max-width: 760px) {
      .patch { grid-template-columns: minmax(0, 1fr); padding: var(--s-4); }
      .cord { min-height: calc(var(--spine-w) + var(--s-4)); justify-items: start; padding-left: var(--s-6); }
      .cord::before { left: calc(var(--s-6) + var(--cls-md) / 2); right: auto; top: 0; bottom: 0; border-top: 0; border-left: var(--line-3) solid var(--c-plate-edge); }
      .cord--open::before { bottom: 50%; }
      .cord__lbl { top: 50%; transform: translateY(-50%); left: calc(var(--s-6) + var(--cls-md) + var(--s-2)); text-align: left; }
    }
    @media (forced-colors: active) { .jack__k { border-right: var(--line) solid; } .cord::before { border-color: CanvasText; } }
  `,
})
export class MicrosoftPatch {
  readonly detail = input.required<UserDetail>();

  /** "Add …’s email". */
  readonly addEmail = output();

  protected readonly user = computed(() => this.detail().user);
  protected readonly first = computed(() => firstName(this.user().displayName));
  protected readonly role = computed(() => roleOf(this.user()));
}
