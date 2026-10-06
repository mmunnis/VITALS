import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { templateCode } from '../shared/template-codes';

/** One end of a link as the samples show it: a system's class letter or a component's template code, then its name. */
export interface LinkEnd {
  readonly kind: 'system' | 'component';
  readonly name: string;
  readonly classCode: string | null;
  readonly templateId: string;
  readonly templateName: string;
  /** For a component: its system's name, shown after it ("· SQLCLUS01"). */
  readonly systemName: string | null;
}

/** A record's chip in a link: "A Harbor HR", "DB Payroll database · SQLCLUS01". */
@Component({
  selector: 'app-link-end',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @let e = end();
    @if (e.kind === 'system') {
      <span class="cls" aria-hidden="true">{{ e.classCode ?? '–' }}</span>
    } @else {
      <span class="ftype" aria-hidden="true">{{ code(e) }}</span>
    }
    <span>
      {{ e.name }}
      @if (e.kind === 'component' && e.systemName) {
        {{ ' ' }}<span class="sub">· {{ e.systemName }}</span>
      }
    </span>
  `,
  styles: `:host { display: contents; }`,
})
export class LinkEndChip {
  readonly end = input.required<LinkEnd>();

  protected code(end: LinkEnd): string {
    return templateCode(end.templateId, end.templateName);
  }
}
