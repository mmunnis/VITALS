import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { Icon, type IconName } from '../shared/icon';

/** An empty panel (the sample's `.pempty`): what it watched, as an empty slot (a number or an icon), and why it's empty. */
@Component({
  selector: 'app-panel-empty',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="pempty">
      <span class="pempty__slot" aria-hidden="true">
        @if (icon(); as name) {
          <app-icon [name]="name" size="md" />
        } @else {
          {{ slot() }}
        }
      </span>
      <div>
        <strong>{{ title() }}</strong>
        <p>{{ text() }}</p>
      </div>
    </div>
  `,
  styles: `
    .pempty { display: grid; grid-template-columns: auto minmax(0, 1fr); gap: var(--s-4); align-items: center; padding: var(--s-5) var(--s-4); }
    .pempty__slot {
      display: grid; place-items: center; width: var(--spine-w-sm); height: var(--spine-w-sm);
      border: var(--line-2) dashed var(--c-hairline-strong); border-radius: var(--r-1);
      font: 700 var(--fs-lg)/1 var(--f-label); color: var(--c-steel); font-variant-numeric: tabular-nums;
    }
    strong { display: block; font-size: var(--fs-md); }
    p { font-size: var(--fs-sm); color: var(--c-steel); }
  `,
})
export class PanelEmpty {
  readonly title = input.required<string>();
  readonly text = input.required<string>();
  readonly slot = input('');
  readonly icon = input<IconName | null>(null);
}
