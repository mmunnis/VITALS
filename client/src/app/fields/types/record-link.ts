import { ChangeDetectionStrategy, Component, computed, inject, input, resource } from '@angular/core';
import { RouterLink } from '@angular/router';
import { LookupsService } from '../../shared/lookups.service';
import { RecordNames } from '../../shared/record-names.service';
import type { FieldShape } from '../field-type';
import { member } from '../values';

/** A reference to another system or component: its link type's label, and its name as a link to its page. */
@Component({
  selector: 'app-record-link-display',
  imports: [RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (linkType(); as linkType) {
      <span class="label">{{ linkType }}</span>{{ ' ' }}
    }
    @if (target.hasValue() && target.value(); as record) {
      <a [routerLink]="['/', record.kind === 'system' ? 'systems' : 'components', record.id]">{{ record.name }}</a>
    } @else if (target.isLoading()) {
      <span class="muted">Loading…</span>
    } @else if (target.error()) {
      <span class="muted">Couldn’t load this link</span>
    } @else {
      <span class="muted">A record that no longer exists</span>
    }
  `,
})
export class RecordLinkDisplay {
  private readonly lookups = inject(LookupsService);
  private readonly names = inject(RecordNames);

  readonly value = input<unknown>();
  readonly field = input.required<FieldShape>();

  private readonly recordId = computed(() => member(this.value(), 'recordId'));

  protected readonly linkType = computed(() => {
    const code = member(this.value(), 'linkType');
    return code ? this.lookups.label('LinkType', code) : null;
  });

  protected readonly target = resource({
    params: () => this.recordId() ?? undefined,
    loader: ({ params }) => this.names.find(params),
  });
}
