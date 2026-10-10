import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { CopyButton } from '../shared/copy-button';
import { Icon } from '../shared/icon';
import { MicrosoftMark } from '../shared/microsoft-mark';
import type { Fact } from './save-detail-model';

/**
 * A few facts in a small plate grid (the samples' `.facts`): sign-in activity (the method, the account, the browser's
 * address and its type, with the user agent it was worked out from), an export, a CSV download, the daily clean-up.
 */
@Component({
  selector: 'app-save-facts',
  imports: [CopyButton, Icon, MicrosoftMark, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <dl class="facts">
      @for (fact of facts(); track fact.label) {
        <div [class.is-bad]="fact.bad" [class.span-2]="fact.span === 2" [class.span-3]="fact.span === 3">
          <dt class="label">{{ fact.label }}</dt>
          <dd>
            @if (fact.method === 'microsoft') {
              <span class="methodtag"><app-microsoft-mark size="xs" />Microsoft</span>
            } @else if (fact.method === 'password') {
              <span class="methodtag"><app-icon name="key" size="xs" />Password</span>
            } @else if (fact.link) {
              <a [routerLink]="fact.link">{{ text(fact) }}</a>
            } @else if (fact.typed) {
              <span class="typed">{{ text(fact) }}</span>
            } @else {
              @for (part of fact.value; track $index) {
                <span [class.mono]="part.mono">{{ part.text }}</span>
              }
            }
            @if (fact.copy) {
              <app-copy-button [value]="fact.copy" [label]="'the ' + fact.label.toLowerCase()" />
            }
            @if (fact.userAgent) {
              <small class="ua">{{ fact.userAgent }}</small>
            }
            @if (fact.small) {
              <small>{{ fact.small }}</small>
            }
          </dd>
        </div>
      }
    </dl>
  `,
  styles: `
    .facts { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: var(--line); margin: 0; background: var(--c-hairline); border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); overflow: hidden; }
    .facts > div { min-width: 0; padding: var(--s-2) var(--s-3); background: var(--c-raised); }
    dt { margin-bottom: var(--s-1); }
    dd { margin: 0; display: flex; flex-wrap: wrap; align-items: center; gap: var(--s-1) var(--s-2); font-weight: 600; font-size: var(--fs-md); min-width: 0; overflow-wrap: anywhere; }
    dd .mono { font: 500 var(--fs-mono)/1.4 var(--f-mono); overflow-wrap: anywhere; }
    dd small { flex-basis: 100%; font-size: var(--fs-xs); color: var(--c-steel); font-weight: 400; }
    dd small.ua { font: 400 var(--fs-mono-sm)/1.5 var(--f-mono); }
    .span-2 { grid-column: span 2; }
    .span-3 { grid-column: 1 / -1; }
    .is-bad dd { color: var(--c-red); }
    .methodtag { display: inline-flex; align-items: center; gap: var(--s-1); color: var(--c-ink); }
    .typed { font: 500 var(--fs-mono)/1.3 var(--f-mono); padding: 0 var(--s-1); border: var(--line) dashed var(--c-steel); border-radius: var(--r-1); background: var(--c-code-bg); }
    @media (max-width: 760px) { .facts { grid-template-columns: minmax(0, 1fr); } .span-2 { grid-column: auto; } }
  `,
})
export class SaveFacts {
  readonly facts = input.required<readonly Fact[]>();

  protected text(fact: Fact): string {
    return fact.value.map((p) => p.text).join('');
  }
}
