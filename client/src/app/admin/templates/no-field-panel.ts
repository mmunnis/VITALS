import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { Icon } from '../../shared/icon';

/** The settings panel before a field is chosen: what opens there, and for a new template what to do first. */
@Component({
  selector: 'app-no-field-panel',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="plate__strip" aria-hidden="true"><span>Field settings</span><span>Nothing chosen</span></div>
    <div class="head">
      <span class="code" aria-hidden="true">?</span>
      <div><h2 id="fp-title" tabindex="-1">Choose a field</h2><p>Its label, key, help and its type’s own settings open here.</p></div>
    </div>
    <div class="body">
      <p class="coreline">
        <app-icon name="info" />
        @if (unpublished()) {
          <span><b>{{ name() }} starts with the core fields.</b> Add the sections and fields it needs. Each “Add field” button adds to its own section.</span>
        } @else {
          <span><b>Nothing chosen.</b> Choose a field to see its settings.</span>
        }
      </p>
    </div>
  `,
  styles: `
    :host { position: sticky; top: calc(var(--topbar-h) + var(--s-4)); display: flex; flex-direction: column; background: var(--c-raised); border: var(--line-2) solid var(--c-plate-edge); border-radius: var(--r-2); box-shadow: var(--sh-1); overflow: hidden; }
    .head { display: grid; grid-template-columns: auto minmax(0, 1fr); gap: var(--s-3); align-items: center; padding: var(--s-3) var(--s-4); border-bottom: var(--line-2) solid var(--c-plate-edge); }
    .code { display: grid; place-items: center; width: var(--spine-w); height: var(--spine-w-sm); background: var(--c-block); color: var(--c-on-block); border-radius: var(--r-1); font: 700 var(--fs-lg)/1 var(--f-label); }
    h2 { font: 700 var(--fs-xl)/1.1 var(--f-label); }
    h2:focus { outline: none; }
    .head p { font-size: var(--fs-xs); color: var(--c-steel); }
    .body { padding: var(--s-4); }
    .coreline { display: flex; gap: var(--s-2); align-items: flex-start; padding: var(--s-2) var(--s-3); border: var(--line) dashed var(--c-hairline-strong); border-radius: var(--r-1); background: var(--c-panel); font-size: var(--fs-sm); color: var(--c-steel); }
    .coreline b { color: var(--c-ink); font-weight: 600; }
    @media (forced-colors: active) { .code { border: var(--line) solid; } }
  `,
})
export class NoFieldPanel {
  readonly name = input.required<string>();
  readonly unpublished = input(false);
}
