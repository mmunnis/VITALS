import { ChangeDetectionStrategy, Component, signal } from '@angular/core';
import { NgTemplateOutlet } from '@angular/common';
import { type FieldTree, FormField } from '@angular/forms/signals';
import { Icon } from '../../shared/icon';
import { asRecord, member } from '../values';
import { FieldErrorsView, FieldMarksView, part } from './editor-base';
import { ItemActions, ItemsEditorBase } from './items';

const TEXT_PARTS = ['name', 'role', 'phone', 'email', 'directoryUrl'] as const;

/** "DW" for Dana Whitfield. */
export function initials(name: string | null): string {
  return (name ?? '')
    .split(/\s+/)
    .filter((word) => word.length > 0)
    .slice(0, 2)
    .map((word) => word[0]!.toUpperCase())
    .join('');
}

/** "System owner · x4412 · dana.whitfield@riverton.example · Internal". A contact not marked internal is external, as the server reads it. */
export function contactMeta(value: unknown): string {
  return [member(value, 'role'), member(value, 'phone'), member(value, 'email'), asRecord(value)?.['isInternal'] === true ? 'Internal' : 'External']
    .filter((part) => part !== null)
    .join(' · ');
}

/**
 * Contacts: a list of them in the order to call them (the sample's cards, moved with the arrows), each opened with Edit
 * into its form. A new contact, and any contact the API found a problem in, opens at once. A single contact field is
 * its form.
 */
@Component({
  selector: 'app-contact-editor',
  imports: [FieldErrorsView, FieldMarksView, FormField, Icon, ItemActions, NgTemplateOutlet],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (isList()) {
      <div class="subfield" [class.is-local]="marks()?.local">
        @if (!ariaLabel() && !field().alone) {
          <div class="subfield__k">
            <span class="flabel" [id]="id + '-label'">{{ field().label }}<app-field-marks [marks]="marks()" /></span>
          </div>
        }
        @if (nodes().length === 0) {
          <div class="emptybox">
            <span>No contacts yet. Add who to call first; the on-call panel lists them in this order.</span>
            <button class="btn btn--sm" type="button" data-add (click)="add()"><app-icon name="plus" size="xs" />Add contact</button>
          </div>
        } @else {
          <ul class="contacts" [attr.aria-label]="ariaLabel() ?? field().label">
            @for (row of rows(); track row.key; let i = $index) {
              @let node = row.node;
              @if (isOpen(node)) {
                <li class="cardfield" [id]="id + '-' + i">
                  <div class="cardfield__head">
                    <app-icon name="user" />
                    <span class="kind">Contact</span>
                    <span class="cs__name">{{ nameOf(node) || 'New contact' }}</span>
                    <span class="cardfield__end">
                      <app-item-actions [index]="i" [count]="nodes().length" [what]="nameOf(node) || 'contact ' + (i + 1)" (moved)="move(i, $event)" (removed)="remove(i)" />
                    </span>
                  </div>
                  <div class="cardfield__body fgrid">
                    <ng-container *ngTemplateOutlet="form; context: { $implicit: node, i }" />
                    <div class="span-2"><button class="btn btn--sm" type="button" (click)="close(node, i)" [disabled]="hasErrors(node)">Done</button></div>
                  </div>
                </li>
              } @else {
                <li class="contact" [id]="id + '-' + i">
                  <span class="avatar" aria-hidden="true">{{ initialsOf(node) }}</span>
                  <div>
                    <p class="contact__name">{{ nameOf(node) }}</p>
                    <p class="contact__meta">{{ metaOf(node) }}</p>
                  </div>
                  <app-item-actions [index]="i" [count]="nodes().length" [what]="nameOf(node)" (moved)="move(i, $event)" (removed)="remove(i)">
                    <button class="btn btn--icon btn--quiet" type="button" data-edit [attr.aria-label]="'Edit ' + nameOf(node)" (click)="open(node, i)"><app-icon name="edit" /></button>
                  </app-item-actions>
                </li>
              }
            }
          </ul>
          <div><button class="btn btn--sm" type="button" data-add (click)="add()"><app-icon name="plus" size="xs" />Add contact</button></div>
        }
        <app-field-errors [for]="id + '-err'" [errors]="errors()" />
      </div>
    } @else {
      <fieldset class="field" [class.is-local]="marks()?.local">
        <legend class="flabel">{{ ariaLabel() ?? field().label }}<app-field-marks [marks]="marks()" /></legend>
        <div class="fgrid">
          <ng-container *ngTemplateOutlet="form; context: { $implicit: control(), i: 0 }" />
        </div>
        @if (field().help) {
          <p class="help">{{ field().help }}</p>
        }
        <app-field-errors [for]="id + '-err'" [errors]="errors()" />
      </fieldset>
    }

    <ng-template #form let-node let-i="i">
      @for (key of parts; track key) {
        <div class="field">
          <label class="flabel" [for]="inputId(i, key)">
            {{ labelOf(key) }}
            @if (key === 'name') {
              <span class="req" aria-hidden="true">*</span><span class="sr-only">(required)</span>
            }
          </label>
          <input class="input" [class.mono]="key === 'phone' || key === 'directoryUrl'" [id]="inputId(i, key)" [formField]="text(node, key)" [attr.aria-invalid]="partErrors(node, key).length > 0 || null" [attr.aria-describedby]="partErrors(node, key).length > 0 ? inputId(i, key) + '-err' : null" [attr.type]="key === 'email' ? 'email' : null" autocomplete="off" />
          <app-field-errors [for]="inputId(i, key) + '-err'" [errors]="partErrors(node, key)" />
        </div>
      }
      <fieldset class="field">
        <legend class="flabel">{{ labelOf('isInternal') }}</legend>
        <div class="radios">
          <label class="check"><input type="radio" [name]="inputId(i, 'isInternal')" [checked]="internal(node)" (change)="setInternal(node, true)" />Internal</label>
          <label class="check"><input type="radio" [name]="inputId(i, 'isInternal')" [checked]="!internal(node)" (change)="setInternal(node, false)" />External</label>
        </div>
      </fieldset>
    </ng-template>
  `,
})
export class ContactEditor extends ItemsEditorBase {
  protected readonly itemType = 'contact';
  protected readonly firstPart = 'name';
  protected readonly parts = TEXT_PARTS;
  private readonly opened = signal<ReadonlySet<FieldTree<unknown>>>(new Set());

  protected nameOf(node: FieldTree<unknown>): string {
    return member(node().value(), 'name') ?? '';
  }

  protected initialsOf(node: FieldTree<unknown>): string {
    return initials(this.nameOf(node));
  }

  protected metaOf(node: FieldTree<unknown>): string {
    return contactMeta(node().value());
  }

  protected internal(node: FieldTree<unknown>): boolean {
    return asRecord(node().value())?.['isInternal'] === true;
  }

  protected setInternal(node: FieldTree<unknown>, internal: boolean): void {
    part(node, 'isInternal')!().value.set(internal);
  }

  /** Whether the API found a problem anywhere in this contact. */
  protected hasErrors(node: FieldTree<unknown>): boolean {
    return node().errorSummary().length > 0;
  }

  /** A contact shows its form when it is new, opened with Edit, or has a problem to fix. */
  protected isOpen(node: FieldTree<unknown>): boolean {
    return this.opened().has(node) || this.nameOf(node) === '' || this.hasErrors(node);
  }

  /** A new contact stays open while it is filled in, until Done. */
  protected override add(): void {
    super.add();
    const added = this.nodes().at(-1);
    if (added) {
      this.opened.update((open) => new Set(open).add(added));
    }
  }

  protected open(node: FieldTree<unknown>, index: number): void {
    this.opened.update((open) => new Set(open).add(node));
    this.focusLater(`#${this.inputId(index, 'name')}`);
  }

  /** Closes a contact's form, and puts focus back on its Edit button. */
  protected close(node: FieldTree<unknown>, index: number): void {
    this.opened.update((open) => {
      const next = new Set(open);
      next.delete(node);
      return next;
    });
    this.focusLater(`#${this.id}-${index} [data-edit]`);
  }
}
