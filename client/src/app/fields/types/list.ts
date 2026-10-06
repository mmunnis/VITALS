import { NgComponentOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { FIELD_TYPE_REGISTRY, type FieldShape, entryOf } from '../field-type';
import { FieldValue } from '../field-value';
import { asArray, asRecord, settingsOf, text } from '../values';

/** The shape of a list's items: its item type and item settings, under the list's own key and label. */
export function itemShape(list: FieldShape): FieldShape {
  const settings = settingsOf(list);
  return { key: list.key, label: list.label, type: text(settings['itemType']) ?? 'unknown', settings: asRecord(settings['itemSettings']) };
}

/**
 * A list. Items whose type brings its own table or plates (servers, contacts, certificates, secrets) are shown that way,
 * all together; host names wrap side by side on their tags; any other item type is a plain list of values, each shown
 * by its type.
 */
@Component({
  selector: 'app-list-display',
  imports: [FieldValue, NgComponentOutlet],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (block()) {
      <ng-container *ngComponentOutlet="itemEntry().display; inputs: { value: items(), field: item() }" />
    } @else if (item().type === 'hostName') {
      <span class="hosttags">
        @for (value of items(); track $index) {
          <app-field-value [field]="item()" [value]="value" />
        }
      </span>
    } @else {
      <ul class="vlist">
        @for (value of items(); track $index) {
          <li><app-field-value [field]="item()" [value]="value" /></li>
        }
      </ul>
    }
  `,
})
export class ListDisplay {
  private readonly registry = inject(FIELD_TYPE_REGISTRY);

  readonly value = input<unknown>();
  readonly field = input.required<FieldShape>();

  protected readonly item = computed(() => itemShape(this.field()));
  protected readonly itemEntry = computed(() => entryOf(this.registry, this.item().type));
  protected readonly block = computed(() => this.itemEntry().layout(this.item(), this.registry) === 'block');
  protected readonly items = computed(() => asArray(this.value()).filter((value) => !this.itemEntry().isEmpty(value, this.item())));
}
