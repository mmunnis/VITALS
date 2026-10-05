import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import type { FieldShape } from '../field-type';
import { safeLink } from '../links';
import { member } from '../values';

/** An ID in another system (a ServiceNow CI): the ID in mono, a link when it has a web address, and its name below. */
@Component({
  selector: 'app-external-reference-display',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (link(); as link) {
      <a class="mono" [href]="link.href" target="_blank" rel="noopener noreferrer">{{ id() }}<span class="sr-only"> (opens in a new tab)</span></a>
    } @else {
      <span class="mono">{{ id() }}</span>
    }
    @if (name(); as name) {
      <span class="cell-sub">{{ name }}</span>
    }
  `,
})
export class ExternalReferenceDisplay {
  readonly value = input<unknown>();
  readonly field = input.required<FieldShape>();

  protected readonly id = computed(() => member(this.value(), 'externalId') ?? '');
  protected readonly name = computed(() => member(this.value(), 'name'));
  protected readonly link = computed(() => {
    const link = safeLink(member(this.value(), 'url'));
    return link?.external ? link : null;
  });
}
