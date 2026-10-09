import { ChangeDetectionStrategy, Component } from '@angular/core';
import { Icon } from '../../shared/icon';

/** What a new template starts with (TemplateService.BlankDefinition): the core sections, then Certificates and secrets. */
const STARTS = [
  { title: 'Overview', fields: 'Long description', core: true },
  { title: 'Environments', fields: 'Servers', core: true },
  { title: 'Support contacts', fields: 'Support contacts', core: true },
  { title: 'Certificates and secrets', fields: 'Certificates, Secrets', core: false },
] as const;

/** New template's "It starts with": four sections, the three core ones locked, and five fields. */
@Component({
  selector: 'app-template-starts',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="starts__strip"><span id="nt-starts-k">It starts with</span><span>4 sections · 5 fields</span></div>
    <ol aria-labelledby="nt-starts-k">
      @for (section of starts; track section.title; let i = $index) {
        <li>
          <span class="starts__no" aria-hidden="true">0{{ i + 1 }}</span>
          <span class="starts__sec"><strong>{{ section.title }}</strong><span>{{ section.fields }}</span></span>
          @if (section.core) {
            <span class="starts__lock"><app-icon name="lock" size="xs" />Core</span>
          } @else {
            <span class="starts__lock">Yours to change</span>
          }
        </li>
      }
    </ol>
  `,
  styles: `
    :host { display: block; border: var(--line-2) solid var(--c-plate-edge); border-radius: var(--r-2); overflow: hidden; background: var(--c-raised); }
    .starts__strip { display: flex; justify-content: space-between; gap: var(--s-3); flex-wrap: wrap; padding: var(--s-1) var(--s-3); background: var(--c-panel); border-bottom: var(--line) solid var(--c-hairline); font: 600 var(--fs-3xs)/1.6 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; color: var(--c-steel); }
    li { display: grid; grid-template-columns: var(--spine-w-sm) minmax(0, 1fr) auto; align-items: stretch; border-bottom: var(--line) solid var(--c-hairline); }
    li:last-child { border-bottom: 0; }
    .starts__no { display: grid; place-items: center; background: var(--c-panel); border-right: var(--line) solid var(--c-hairline); font: 500 var(--fs-mono-sm)/1 var(--f-mono); color: var(--c-steel); }
    .starts__sec { padding: var(--s-2) var(--s-3); min-width: 0; }
    .starts__sec strong { display: block; font: 700 var(--fs-md)/1.2 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; }
    .starts__sec span { display: block; font-size: var(--fs-sm); color: var(--c-steel); }
    .starts__lock { display: flex; align-items: center; gap: var(--s-1); padding: var(--s-2) var(--s-3); font-size: var(--fs-xs); color: var(--c-steel); white-space: nowrap; }
    @media (max-width: 520px) {
      li { grid-template-columns: var(--spine-w-sm) minmax(0, 1fr); }
      .starts__lock { grid-column: 2; padding-top: 0; }
    }
  `,
})
export class TemplateStarts {
  protected readonly starts = STARTS;
}
