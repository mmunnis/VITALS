import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { Icon } from '../shared/icon';

/** What the audit log keeps, beside Settings (the admin-additions sample): changes for good, sign-in activity for the period. */
@Component({
  selector: 'app-audit-keeps',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="keeps" aria-labelledby="keeps-h">
      <div class="keeps__strip"><h2 id="keeps-h">What the audit log keeps</h2><span class="keeps__live" [class.is-dirty]="changed()">{{ changed() ? 'Not saved yet' : 'As saved' }}</span></div>
      <div class="scene">
        <b>Changes: kept forever</b>
        <ul><li>Records and everything under them: knowledge, attachments, links, reviews, secrets set, cleared and viewed, exports</li><li>Templates, lookups, settings, accounts and roles</li><li>Audit log downloads, and each night’s clean-up</li></ul>
      </div>
      <div class="scene">
        <b>Sign-in activity: {{ days().toLocaleString('en-US') }} days</b>
        <ul><li>Sign-ins with Microsoft or a password, and sign-outs</li><li>Wrong passwords, lockouts and refused Microsoft sign-ins, with the IP address and browser</li></ul>
      </div>
      <p class="keeps__foot"><app-icon name="info" size="xs" /><span>Sessions that end by timing out aren’t logged.</span></p>
    </section>
  `,
  styles: `
    .keeps { border: var(--line-2) solid var(--c-plate-edge); border-radius: var(--r-2); overflow: hidden; background: var(--c-raised); box-shadow: var(--sh-1); }
    .keeps__strip { display: flex; justify-content: space-between; align-items: center; gap: var(--s-2) var(--s-4); flex-wrap: wrap; padding: var(--s-2) var(--s-4); background: var(--c-panel); border-bottom: var(--line) solid var(--c-hairline); }
    .keeps__strip h2 { font: 700 var(--fs-lg)/1.1 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; }
    .keeps__live { display: inline-flex; align-items: center; gap: var(--s-1); font: 600 var(--fs-3xs)/1 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; color: var(--c-steel); }
    .keeps__live::before { content: ''; width: var(--lamp); height: var(--lamp); border-radius: var(--r-1); background: var(--c-go); }
    .keeps__live.is-dirty { color: var(--c-ink); }
    .keeps__live.is-dirty::before { background: var(--c-amber); }
    .scene { display: grid; gap: var(--s-2); padding: var(--s-4); border-bottom: var(--line) solid var(--c-hairline); }
    .scene b { font: 700 var(--fs-sm)/1.2 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; }
    ul { display: flex; flex-direction: column; gap: var(--s-2); font-size: var(--fs-sm); }
    li { display: grid; grid-template-columns: auto minmax(0, 1fr); gap: var(--s-2); align-items: baseline; }
    li::before { content: ''; width: var(--s-2); height: var(--s-2); border: var(--line) solid var(--c-steel); }
    .keeps__foot { display: flex; gap: var(--s-2); align-items: flex-start; padding: var(--s-2) var(--s-4); background: var(--c-panel); font-size: var(--fs-sm); color: var(--c-steel); }
    @media (forced-colors: active) { .keeps__live::before { forced-color-adjust: none; background: CanvasText; } }
  `,
})
export class AuditKeeps {
  /** The period shown: as typed when it is one, else as saved. */
  readonly days = input.required<number>();
  readonly changed = input(false);
}
