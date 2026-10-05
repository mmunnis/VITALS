import { NgComponentOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { FIELD_TYPE_REGISTRY, type FieldShape, entryOf } from './field-type';

/** Shows one value by its field's type, asking the registry which component to use (unknown types included). */
@Component({
  selector: 'app-field-value',
  imports: [NgComponentOutlet],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<ng-container *ngComponentOutlet="display(); inputs: inputs()" />`,
})
export class FieldValue {
  private readonly registry = inject(FIELD_TYPE_REGISTRY);

  readonly field = input.required<FieldShape>();
  readonly value = input<unknown>();

  protected readonly display = computed(() => entryOf(this.registry, this.field().type).display);
  protected readonly inputs = computed(() => ({ value: this.value(), field: this.field() }));
}
