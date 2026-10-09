import { ChangeDetectionStrategy, Component, ElementRef, Injector, afterNextRender, computed, inject, input, output } from '@angular/core';
import { keyFor } from '../../records/edit/new-field';
import { Icon } from '../../shared/icon';
import { ToastService } from '../../shared/toast.service';
import type { PlacedProblem, Settings } from './draft-model';
import { COLUMN_KINDS, kindOf } from './field-kinds';
import { problemAt } from './settings-words';

/** A table's column as its settings hold it. */
interface Column {
  readonly key: string;
  readonly label: string;
  readonly type: string;
  readonly settings?: unknown;
}

/**
 * A table's columns (TableSettings): each with its label, its key (from the label, until a version with the column is
 * published), its type (one value each), its place, and Remove; Add column. A published column keeps its key and type
 * and stays: records hold values in it.
 */
@Component({
  selector: 'app-table-columns',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <fieldset class="colset">
      <legend class="flabel">Columns <span class="req" aria-hidden="true">*</span><span class="sr-only">(required)</span></legend>
      @if (columns().length > 0) {
        <div class="coled">
          <div class="coled__head" aria-hidden="true"><span class="label">Label and key</span><span class="label">Type</span><span></span></div>
          <ol>
            @for (c of columns(); track $index; let i = $index, isFirst = $first, isLast = $last) {
              @let error = columnProblem(i);
              <li [class.is-err]="!!error">
                <div>
                  <label class="sr-only" [for]="'p-col-' + i">Column {{ i + 1 }}, label</label>
                  <input class="input" [id]="'p-col-' + i" autocomplete="off" maxlength="100" [value]="c.label" (input)="label(i, $event)" [attr.aria-invalid]="error ? 'true' : null" [attr.aria-describedby]="error ? 'p-col-' + i + '-err' : null" />
                  <span class="coled__key" aria-hidden="true">{{ c.key || '…' }}</span>
                </div>
                @if (published().includes(c.key)) {
                  <span class="fixedtype" [title]="'Fixed: a published column keeps its type'"><app-icon name="lock" size="xs" />{{ typeName(c.type) }}</span>
                } @else {
                  <span class="select">
                    <select [id]="'p-colt-' + i" [attr.aria-label]="'Column ' + (i + 1) + ', type'" (change)="type(i, $event)">
                      @for (k of kinds; track k.key) {
                        <option [value]="k.key" [selected]="k.key === c.type">{{ k.name }}</option>
                      }
                    </select>
                    <app-icon name="down" size="xs" />
                  </span>
                }
                <span class="coled__act">
                  <button class="btn btn--sm btn--icon" type="button" [attr.data-cmv]="'-1:' + i" [attr.aria-label]="'Move column ' + (i + 1) + ' earlier'" [disabled]="isFirst" (click)="move(i, -1)"><app-icon name="up" size="xs" /></button>
                  <button class="btn btn--sm btn--icon" type="button" [attr.data-cmv]="'1:' + i" [attr.aria-label]="'Move column ' + (i + 1) + ' later'" [disabled]="isLast" (click)="move(i, 1)"><app-icon name="dn" size="xs" /></button>
                  @if (!published().includes(c.key)) {
                    <button class="btn btn--sm btn--icon" type="button" [attr.aria-label]="'Remove column ' + (i + 1)" (click)="remove(i)"><app-icon name="x" size="xs" /></button>
                  }
                </span>
                @if (error) {
                  <p class="ferror" [id]="'p-col-' + i + '-err'"><app-icon name="alert" size="xs" /><span>{{ error }}</span></p>
                }
              </li>
            }
          </ol>
        </div>
      }
      @if (problem(); as p) {
        <p class="ferror" id="p-addcol-err"><app-icon name="alert" size="xs" /><span>{{ p }}</span></p>
      }
      <div><button class="btn btn--sm" type="button" id="p-addcol" (click)="add()"><app-icon name="plus" size="xs" />Add column</button></div>
      <p class="help">Each column’s key comes from its label. Columns hold one value each: text, numbers, dates, checkboxes, links, IP addresses, host names or external references.</p>
    </fieldset>
  `,
  styleUrl: './table-columns.css',
})
export class TableColumns {
  private readonly toasts = inject(ToastService);
  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  readonly settings = input<Settings | null>(null);
  /** The keys of the columns a published version has: they keep their key and type, and stay. */
  readonly published = input<readonly string[]>([]);
  readonly problems = input<readonly PlacedProblem[]>([]);
  readonly changed = output<Settings | null>();

  protected readonly kinds = COLUMN_KINDS;
  protected readonly columns = computed<Column[]>(() => {
    const columns = this.settings()?.['columns'];
    return Array.isArray(columns) ? columns.filter((c): c is Column => !!c && typeof c === 'object') : [];
  });

  protected readonly problem = computed(() => problemAt(this.problems(), 'settings.columns'));

  protected columnProblem(index: number): string | null {
    return this.problems().find((p) => p.at.startsWith(`settings.columns[${index}]`))?.message ?? null;
  }

  protected typeName(type: string): string {
    return kindOf(type).name;
  }

  protected label(index: number, event: Event): void {
    const label = (event.target as HTMLInputElement).value;
    this.update(this.columns().map((c, i) => (i !== index ? c : this.published().includes(c.key) ? { ...c, label } : { ...c, label, key: this.keyFor(label, index) })));
  }

  protected type(index: number, event: Event): void {
    const type = (event.target as HTMLSelectElement).value;
    this.update(this.columns().map((c, i) => (i === index ? { key: c.key, label: c.label, type } : c)));
  }

  protected move(index: number, by: -1 | 1): void {
    const columns = [...this.columns()];
    columns.splice(index + by, 0, ...columns.splice(index, 1));
    this.update(columns);
    const to = index + by;
    this.refocus(`[data-cmv="${by}:${to}"]:not([disabled]), [data-cmv="${-by}:${to}"]`);
  }

  protected remove(index: number): void {
    const gone = this.columns()[index]!;
    const columns = this.columns().filter((_, i) => i !== index);
    this.update(columns);
    this.toasts.show(`Column ${gone.label || index + 1} removed.`);
    this.refocus(columns.length > 0 ? `#p-col-${Math.min(index, columns.length - 1)}` : '#p-addcol');
  }

  protected add(): void {
    this.update([...this.columns(), { key: '', label: '', type: 'text' }]);
    this.refocus(`#p-col-${this.columns().length}`);
  }

  /** A column's key from its label, unique among the table's columns ("id" is the rows' own). */
  private keyFor(label: string, index: number): string {
    return label.trim() ? keyFor(label, new Set(['id', ...this.columns().filter((_, i) => i !== index).map((c) => c.key)]), 'column') : '';
  }

  private update(columns: Column[]): void {
    this.changed.emit({ ...(this.settings() ?? {}), columns });
  }

  private refocus(selector: string): void {
    afterNextRender(() => this.host.nativeElement.querySelector<HTMLElement>(selector)?.focus(), { injector: this.injector });
  }
}
