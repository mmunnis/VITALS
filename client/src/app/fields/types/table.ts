import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { FIELD_TYPE_REGISTRY, type FieldShape, entryOf } from '../field-type';
import { FieldValue } from '../field-value';
import { asArray, asRecord, settingsOf, text } from '../values';

/** A table's columns, from its settings: each a field shape for its cells. */
export function columnsOf(table: FieldShape): FieldShape[] {
  return asArray(settingsOf(table)['columns'])
    .map((column) => asRecord(column))
    .filter((column) => column !== null && text(column['key']) !== null)
    .map((column) => ({
      key: text(column!['key'])!,
      label: text(column!['label']) ?? text(column!['key'])!,
      type: text(column!['type']) ?? 'unknown',
      settings: asRecord(column!['settings']),
    }));
}

/** A table: its columns from the field's settings, each cell shown by its column's type. */
@Component({
  selector: 'app-table-display',
  imports: [FieldValue],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="tbl-wrap">
      <table class="tbl tbl--stack">
        <thead>
          <tr>
            @for (column of columns(); track column.key) {
              <th scope="col">{{ column.label }}</th>
            }
          </tr>
        </thead>
        <tbody>
          @for (row of rows(); track $index) {
            <tr>
              @for (column of columns(); track column.key) {
                <td [attr.data-label]="column.label">
                  @if (empty(column, row[column.key])) {
                    <span class="muted">—</span>
                  } @else {
                    <app-field-value [field]="column" [value]="row[column.key]" />
                  }
                </td>
              }
            </tr>
          }
        </tbody>
      </table>
    </div>
  `,
})
export class TableDisplay {
  private readonly registry = inject(FIELD_TYPE_REGISTRY);

  readonly value = input<unknown>();
  readonly field = input.required<FieldShape>();

  protected readonly columns = computed(() => columnsOf(this.field()));
  protected readonly rows = computed(() =>
    asArray(this.value())
      .map((row) => asRecord(row))
      .filter((row): row is Readonly<Record<string, unknown>> => row !== null),
  );

  protected empty(column: FieldShape, value: unknown): boolean {
    return entryOf(this.registry, column.type).isEmpty(value, column);
  }
}
