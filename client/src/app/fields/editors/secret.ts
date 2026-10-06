import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { type FieldTree, FormField } from '@angular/forms/signals';
import { ExpiryStamp } from '../../shared/expiry-tag';
import { Icon } from '../../shared/icon';
import { EditContext } from '../edit-context';
import { asRecord, member } from '../values';
import { FieldErrorsView, FieldMarksView } from './editor-base';
import { ItemActions, ItemsEditorBase } from './items';

/** The parts of a secret's form, in the sample's order. */
const PARTS = [
  { key: 'name', mono: true, required: true, date: false },
  { key: 'usedBy', mono: false, required: false, date: false },
  { key: 'location', mono: true, required: false, date: false },
  { key: 'expiresOn', mono: false, required: false, date: true },
  { key: 'owner', mono: false, required: false, date: false },
] as const;

/**
 * Secrets as the sample's cards: name, used by, vault location, expiry and owner, and the value. The value is never
 * part of the record: one typed here waits on the page (EditContext.secrets) until the record is saved, and is then
 * stored on its own. A value that wasn't stored stays here, with what went wrong and "Try again".
 */
@Component({
  selector: 'app-secret-editor',
  imports: [ExpiryStamp, FieldErrorsView, FieldMarksView, FormField, Icon, ItemActions],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="subfield" [class.is-local]="marks()?.local">
      @if (!ariaLabel() && !field().alone) {
        <div class="subfield__k"><span class="flabel">{{ field().label }}<app-field-marks [marks]="marks()" /></span></div>
      }
      @if (nodes().length === 0) {
        <div class="emptybox"><span>No secrets.</span></div>
      }
      @for (row of rows(); track row.key; let i = $index) {
        @let node = row.node;
        <div class="cardfield" [class.is-failed]="pending(node)?.state === 'failed'" [id]="id + '-' + i" role="group" [attr.aria-labelledby]="id + '-' + i + '-name'">
          <div class="cardfield__head">
            <app-icon name="key" />
            <span class="kind">Secret</span>
            <span class="cs__name" [id]="id + '-' + i + '-name'">{{ nameOf(node) || 'New secret' }}</span>
            <span class="cardfield__end">
              @if (pending(node)?.state === 'failed') {
                <span class="stag stag--crit"><span><app-icon name="alert" size="xs" />Value not stored</span></span>
              }
              @if (expiresOf(node); as expires) {
                <app-expiry-stamp [expiresOn]="expires" />
              }
              @if (isList()) {
                <app-item-actions [index]="i" [count]="nodes().length" [what]="nameOf(node) || 'secret ' + (i + 1)" (moved)="move(i, $event)" (removed)="remove(i)" />
              }
            </span>
          </div>
          <div class="cardfield__body fgrid">
            @for (part of parts; track part.key) {
              <div class="field">
                <label class="flabel" [for]="inputId(i, part.key)">
                  {{ labelOf(part.key) }}
                  @if (part.required) {
                    <span class="req" aria-hidden="true">*</span><span class="sr-only">(required)</span>
                  }
                </label>
                <input class="input" [class.mono]="part.mono" [attr.type]="part.date ? 'date' : null" [id]="inputId(i, part.key)" [formField]="text(node, part.key)" [attr.aria-invalid]="partErrors(node, part.key).length > 0 || null" [attr.aria-describedby]="partErrors(node, part.key).length > 0 ? inputId(i, part.key) + '-err' : null" autocomplete="off" />
                <app-field-errors [for]="inputId(i, part.key) + '-err'" [errors]="partErrors(node, part.key)" />
              </div>
            }
            <div class="field span-2">
              <span class="flabel">Value</span>
              @let state = pending(node)?.state;
              @if (state === 'failed') {
                <div class="vfail" role="alert">
                  <app-icon name="alert" />
                  <strong [id]="inputId(i, 'value') + '-fail'" tabindex="-1">The new value wasn’t stored</strong>
                  <span>The rest of the record was saved, but sending this value failed: {{ pending(node)?.problem }} VITALS still holds the old value. Your new value is kept below until you leave this page.</span>
                  <span class="actions"><button class="btn btn--sm" type="button" (click)="context.retrySecrets()"><app-icon name="retry" size="xs" />Try again</button></span>
                </div>
              } @else if (state === 'stored') {
                <p class="vok" role="status"><app-icon name="check" size="xs" />Stored the new value of {{ nameOf(node) }} just now.</p>
              }
              @if (state === 'stored' || (state === undefined && hasStoredValue(node) && !opened(node))) {
                <div class="vstate">
                  <span class="stag stag--quiet"><span><app-icon name="lock" size="xs" />Value stored</span></span>
                  <button class="btn btn--sm" type="button" (click)="open(node, i)">Replace value</button>
                </div>
              } @else if (state === undefined && !opened(node)) {
                <label class="check">
                  <input type="checkbox" (change)="open(node, i)" />
                  <span>Store the value in VITALS<small>Encrypted. Every reveal is logged with the viewer’s name.</small></span>
                </label>
              } @else {
                <label class="help" [for]="inputId(i, 'value')">New value</label>
                <div class="affix">
                  <input class="input mono" [type]="shown(node) ? 'text' : 'password'" [id]="inputId(i, 'value')" [value]="pending(node)?.value ?? ''" (input)="typeValue(node, $event)" autocomplete="new-password" data-1p-ignore data-lpignore="true" data-bwignore spellcheck="false" [attr.aria-describedby]="inputId(i, 'value') + '-help'" />
                  <button class="btn" type="button" [attr.aria-pressed]="shown(node)" (click)="toggleShown(node)">
                    <app-icon [name]="shown(node) ? 'eyeoff' : 'eye'" /><span>{{ shown(node) ? 'Hide' : 'Show' }}</span>
                  </button>
                </div>
                <p class="help" [id]="inputId(i, 'value') + '-help'">
                  {{ state === 'failed' ? 'Kept in this page only. It is not stored anywhere until “Try again” succeeds.' : 'Stored, encrypted, when you save. The current value stays until then.' }}
                </p>
              }
            </div>
          </div>
        </div>
      }
      @if (isList()) {
        <div><button class="btn btn--sm" type="button" data-add (click)="add()"><app-icon name="plus" size="xs" />Add secret</button></div>
      }
      <app-field-errors [for]="id + '-err'" [errors]="errors()" />
    </div>
  `,
})
export class SecretEditor extends ItemsEditorBase {
  protected readonly context = inject(EditContext);

  protected readonly itemType = 'secret';
  protected readonly firstPart = 'name';
  protected readonly parts = PARTS;

  /** Secrets whose value input is open (Replace value, or Store the value). */
  private readonly openValues = signal<ReadonlySet<string>>(new Set());

  /** Secrets whose new value is shown in clear, until "Hide". */
  private readonly clear = signal<ReadonlySet<string>>(new Set());

  /** The record's field the secrets live in: its key addresses their stored values. */
  private readonly fieldKey = computed(() => this.field().key);

  protected nameOf(node: FieldTree<unknown>): string {
    return member(node().value(), 'name') ?? '';
  }

  private idOf(node: FieldTree<unknown>): string {
    return member(node().value(), 'id') ?? '';
  }

  protected hasStoredValue(node: FieldTree<unknown>): boolean {
    return asRecord(node().value())?.['hasStoredValue'] === true;
  }

  protected expiresOf(node: FieldTree<unknown>): string | null {
    const expires = member(node().value(), 'expiresOn');
    return expires && /^\d{4}-\d{2}-\d{2}$/.test(expires) ? expires : null;
  }

  protected pending(node: FieldTree<unknown>) {
    return this.context.secrets.get(this.fieldKey(), this.idOf(node));
  }

  protected opened(node: FieldTree<unknown>): boolean {
    return this.openValues().has(this.idOf(node));
  }

  protected shown(node: FieldTree<unknown>): boolean {
    return this.clear().has(this.idOf(node));
  }

  /** Opens the value input (after "Replace value" or "Store the value in VITALS") and puts focus in it. */
  protected open(node: FieldTree<unknown>, index: number): void {
    if (this.pending(node)?.state === 'stored') {
      this.context.secrets.discard(this.fieldKey(), this.idOf(node));
    }

    this.openValues.update((ids) => new Set(ids).add(this.idOf(node)));
    this.focusLater(`#${this.inputId(index, 'value')}`);
  }

  protected typeValue(node: FieldTree<unknown>, event: Event): void {
    this.context.secrets.type(this.fieldKey(), this.idOf(node), (event.target as HTMLInputElement).value);
  }

  protected toggleShown(node: FieldTree<unknown>): void {
    const id = this.idOf(node);
    this.clear.update((ids) => {
      const next = new Set(ids);
      if (next.has(id)) {
        next.delete(id);
      } else {
        next.add(id);
      }

      return next;
    });
  }
}
