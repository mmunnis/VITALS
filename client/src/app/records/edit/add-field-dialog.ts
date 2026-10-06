import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, ElementRef, Injector, PendingTasks, afterNextRender, computed, inject, input, output, signal, viewChild } from '@angular/core';
import { type FieldTree, FormField, applyEach, form, required } from '@angular/forms/signals';
import { firstValueFrom } from 'rxjs';
import { apiBase, type FieldTypeSummary } from '../../api/types';
import { FieldErrorsView, messagesOf } from '../../fields/editors/editor-base';
import { FIELD_TYPE_REGISTRY, isKnownType } from '../../fields/field-type';
import { Icon } from '../../shared/icon';
import type { EditSection, FieldDefinition, SectionDefinition } from './edit-model';
import { type NewField, newFieldDefinition } from './new-field';

/** The order and codes of the type tiles (Direction A's dialog); a type added later goes last, with its first letters. */
const TILES: readonly (readonly [string, string])[] = [
  ['text', 'TXT'], ['richText', 'RTF'], ['number', 'NUM'], ['date', 'DATE'], ['checkbox', 'Y/N'], ['url', 'URL'],
  ['ipAddress', 'IP'], ['hostName', 'HOST'], ['contact', 'CON'], ['server', 'SRV'], ['secret', 'SEC'], ['certificate', 'CERT'],
  ['attachment', 'FILE'], ['list', 'LIST'], ['table', 'TBL'], ['recordLink', 'LINK'], ['externalReference', 'REF'],
];

interface AddDraft {
  type: string;
  label: string;
  help: string;
  section: string;
  sectionTitle: string;
  itemType: string;
  columns: { label: string; type: string }[];
}

const BLANK: AddDraft = { type: '', label: '', help: '', section: '', sectionTitle: '', itemType: '', columns: [] };

/** What the dialog adds to the record's draft: the field, and the section it asked for. */
export interface AddedField {
  readonly field: FieldDefinition;
  readonly section: SectionDefinition | null;
}

/**
 * "Add field to this record" (spec 2, section 3; the approved dialog of Direction A's edit screen): first the type, as
 * tiles, then its label, section (one of the record's, or a new one), help text, and what a list holds or a table's
 * columns. The field is added to this record only; it is saved with the record.
 */
@Component({
  selector: 'app-add-field-dialog',
  imports: [FieldErrorsView, FormField, Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <dialog class="modal modal--lg" #dialog aria-labelledby="af-title" (close)="closed()">
      <form novalidate (submit)="add($event)">
        <div class="modal__head">
          <h2 id="af-title">Add field to this record</h2>
          <button class="btn btn--sm btn--icon btn--quiet" type="button" aria-label="Close" (click)="close()"><app-icon name="x" /></button>
        </div>
        <div class="modal__body">
          @if (!chosen()) {
            <p class="help" id="af-lede">The field is added to {{ name() }} only. To add it to every {{ templateName() }}, edit the template instead.</p>
            @if (failed()) {
              <p class="dlg-err" role="alert"><app-icon name="alert" /><span>The field types didn’t load. <button class="linkbtn" type="button" (click)="retry()">Try again</button></span></p>
            }
            <div class="types">
              @for (tile of tiles(); track tile.key) {
                <button class="type" type="button" (click)="choose(tile.key)">
                  <span class="type__code" aria-hidden="true">{{ tile.code }}</span>
                  <span><span class="type__name">{{ tile.name }}</span><span class="type__desc">{{ tile.description }}</span></span>
                </button>
              }
            </div>
          } @else {
            @let type = chosen()!;
            <div class="chosen-type">
              <span class="type__code" aria-hidden="true">{{ type.code }}</span>
              <p><strong>{{ type.name }}</strong> · added to {{ name() }} only</p>
            </div>
            <div class="fgrid">
              <div class="field">
                <label class="flabel" for="af-label">Label <span class="req" aria-hidden="true">*</span><span class="sr-only">(required)</span></label>
                <input class="input" id="af-label" [formField]="form.label" autocomplete="off" [attr.aria-invalid]="shown(form.label).length > 0 || null" [attr.aria-describedby]="shown(form.label).length > 0 ? 'af-label-err' : null" />
                <app-field-errors for="af-label-err" [errors]="shown(form.label)" />
              </div>
              <div class="field">
                <label class="flabel" for="af-section">Section</label>
                <span class="select select--block select--lg">
                  <select id="af-section" [formField]="form.section">
                    @for (section of sections(); track section.key) {
                      <option [value]="section.key">{{ section.title }}</option>
                    }
                    <option value="">A new section…</option>
                  </select>
                  <app-icon name="down" size="xs" />
                </span>
              </div>
              @if (model().section === '') {
                <div class="field span-2">
                  <label class="flabel" for="af-section-title">New section’s title <span class="req" aria-hidden="true">*</span><span class="sr-only">(required)</span></label>
                  <input class="input" id="af-section-title" [formField]="form.sectionTitle" autocomplete="off" [attr.aria-invalid]="shown(form.sectionTitle).length > 0 || null" [attr.aria-describedby]="shown(form.sectionTitle).length > 0 ? 'af-section-title-err' : null" />
                  <app-field-errors for="af-section-title-err" [errors]="shown(form.sectionTitle)" />
                </div>
              }
              @if (type.key === 'list') {
                <div class="field span-2">
                  <label class="flabel" for="af-item">Each item is <span class="req" aria-hidden="true">*</span><span class="sr-only">(required)</span></label>
                  <span class="select select--block select--lg">
                    <select id="af-item" [formField]="form.itemType" [attr.aria-invalid]="shown(form.itemType).length > 0 || null" [attr.aria-describedby]="shown(form.itemType).length > 0 ? 'af-item-err' : null">
                      <option value="">Choose a type</option>
                      @for (item of itemTypes(); track item.key) {
                        <option [value]="item.key">{{ item.displayName }}</option>
                      }
                    </select>
                    <app-icon name="down" size="xs" />
                  </span>
                  <app-field-errors for="af-item-err" [errors]="shown(form.itemType)" />
                </div>
              }
              @if (type.key === 'table') {
                <fieldset class="field span-2">
                  <legend class="flabel">Columns <span class="req" aria-hidden="true">*</span><span class="sr-only">(required)</span></legend>
                  <ol class="cols">
                    @for (column of model().columns; track $index; let i = $index) {
                      <li>
                        <div class="field">
                          <input class="input" [formField]="form.columns[i]!.label" [attr.aria-label]="'Column ' + (i + 1) + ', label'" autocomplete="off" [attr.aria-invalid]="shown(form.columns[i]!.label).length > 0 || null" />
                          <app-field-errors [for]="'af-col-' + i + '-err'" [errors]="shown(form.columns[i]!.label)" />
                        </div>
                        <span class="select select--block select--lg">
                          <select [formField]="form.columns[i]!.type" [attr.aria-label]="'Column ' + (i + 1) + ', type'">
                            @for (scalar of columnTypes(); track scalar.key) {
                              <option [value]="scalar.key">{{ scalar.displayName }}</option>
                            }
                          </select>
                          <app-icon name="down" size="xs" />
                        </span>
                        <button class="btn btn--icon btn--quiet" type="button" [attr.aria-label]="'Remove column ' + (i + 1)" (click)="removeColumn(i)"><app-icon name="x" /></button>
                      </li>
                    }
                  </ol>
                  @if (attempted() && model().columns.length === 0) {
                    <p class="ferror"><app-icon name="alert" size="xs" /><span>Add at least one column.</span></p>
                  }
                  <div><button class="btn btn--sm" type="button" (click)="addColumn()"><app-icon name="plus" size="xs" />Add column</button></div>
                </fieldset>
              }
              <div class="field span-2">
                <label class="flabel" for="af-help">Help text<small>Optional</small></label>
                <input class="input" id="af-help" [formField]="form.help" autocomplete="off" aria-describedby="af-help-help" />
                <p class="help" id="af-help-help">Shown under the field, on the edit page.</p>
              </div>
            </div>
          }
        </div>
        <div class="modal__foot">
          @if (chosen()) {
            <button class="btn" type="button" (click)="back()"><app-icon name="chevl" />Other type</button>
          }
          <button class="btn" type="button" (click)="close()">Cancel</button>
          @if (chosen()) {
            <button class="btn btn--primary" type="submit"><app-icon name="plus" />Add field</button>
          }
        </div>
      </form>
    </dialog>
  `,
})
export class AddFieldDialog {
  private readonly http = inject(HttpClient);
  private readonly registry = inject(FIELD_TYPE_REGISTRY);
  private readonly injector = inject(Injector);
  private readonly pending = inject(PendingTasks);
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');

  /** The record's name and template, for the dialog's words. */
  readonly name = input.required<string>();
  readonly templateName = input.required<string>();

  /** The record's sections now, and every field and section key it has (a new key must differ from them all). */
  readonly sections = input.required<readonly EditSection[]>();
  readonly fieldKeys = input.required<ReadonlySet<string>>();
  readonly sectionKeys = input.required<ReadonlySet<string>>();

  readonly added = output<AddedField>();

  private readonly types = signal<readonly FieldTypeSummary[]>([]);
  protected readonly failed = signal(false);
  protected readonly attempted = signal(false);
  protected readonly model = signal<AddDraft>({ ...BLANK });

  protected readonly form = form(this.model, (draft) => {
    required(draft.label, { message: 'Enter a label.' });
    required(draft.sectionTitle, { message: 'Enter a title for the new section.', when: ({ valueOf }) => valueOf(draft.section) === '' });
    required(draft.itemType, { message: 'Choose what each item is.', when: ({ valueOf }) => valueOf(draft.type) === 'list' });
    applyEach(draft.columns, (column) => required(column.label, { message: 'Enter a column label.' }));
  });

  /** The types this version can edit, as tiles in Direction A's order. */
  protected readonly tiles = computed(() =>
    this.types()
      .filter((type) => isKnownType(this.registry, type.key))
      .map((type) => {
        const tile = TILES.findIndex(([key]) => key === type.key);
        return { key: type.key, name: type.displayName, description: type.description, code: tile >= 0 ? TILES[tile]![1] : type.key.slice(0, 4).toUpperCase(), rank: tile >= 0 ? tile : TILES.length };
      })
      .sort((a, b) => a.rank - b.rank),
  );

  protected readonly chosen = computed(() => this.tiles().find((tile) => tile.key === this.model().type));
  protected readonly itemTypes = computed(() => this.types().filter((t) => isKnownType(this.registry, t.key) && t.key !== 'list' && t.key !== 'table'));
  protected readonly columnTypes = computed(() => this.types().filter((t) => isKnownType(this.registry, t.key) && t.isScalar));

  open(): void {
    this.model.set({ ...BLANK, section: this.sections().at(-1)?.key ?? '' });
    this.attempted.set(false);
    this.dialog().nativeElement.showModal();
    if (this.types().length === 0) {
      this.retry();
    } else {
      this.focusLater('.type');
    }
  }

  protected retry(): void {
    void this.pending.run(async () => {
      this.failed.set(false);
      try {
        this.types.set(await firstValueFrom(this.http.get<FieldTypeSummary[]>(`${apiBase}/field-types`)));
        this.focusLater('.type');
      } catch {
        this.failed.set(true);
      }
    });
  }

  protected choose(type: string): void {
    this.model.update((draft) => ({ ...draft, type, columns: type === 'table' ? [{ label: '', type: 'text' }] : [] }));
    this.focusLater('#af-label');
  }

  protected back(): void {
    this.model.update((draft) => ({ ...draft, type: '' }));
    this.attempted.set(false);
    this.focusLater('.type');
  }

  protected addColumn(): void {
    this.model.update((draft) => ({ ...draft, columns: [...draft.columns, { label: '', type: 'text' }] }));
    this.focusLater('.cols li:last-child input');
  }

  protected removeColumn(index: number): void {
    this.model.update((draft) => ({ ...draft, columns: draft.columns.filter((_, i) => i !== index) }));
  }

  protected shown(node: FieldTree<string>): string[] {
    return this.attempted() ? messagesOf(node as unknown as FieldTree<unknown>) : [];
  }

  protected add(event: Event): void {
    event.preventDefault();
    this.attempted.set(true);
    const draft = this.model();
    if (this.form().invalid() || (draft.type === 'table' && draft.columns.length === 0)) {
      this.form().errorSummary()[0]?.fieldTree().focusBoundControl();
      return;
    }

    const request: NewField = draft;
    this.added.emit(
      newFieldDefinition(request, {
        fieldKeys: this.fieldKeys(),
        sectionKeys: this.sectionKeys(),
        sections: this.sections().map((section) => ({ key: section.key, order: section.order, fieldOrders: section.items.map((item) => item.field.order) })),
      }),
    );
    this.close();
  }

  protected close(): void {
    this.dialog().nativeElement.close();
  }

  protected closed(): void {
    this.model.set({ ...BLANK });
  }

  private focusLater(selector: string): void {
    afterNextRender(() => this.dialog().nativeElement.querySelector<HTMLElement>(selector)?.focus(), { injector: this.injector });
  }
}
