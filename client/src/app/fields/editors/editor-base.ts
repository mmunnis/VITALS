import { ChangeDetectionStrategy, Component, Directive, input } from '@angular/core';
import type { FieldTree } from '@angular/forms/signals';
import { Icon } from '../../shared/icon';
import type { EditField, FieldMarks } from '../field-type';
import { uniqueId } from '../values';

/**
 * What every editor is given (FieldEditor binds these): the field, its node in the page's form (Angular signal forms,
 * `form()` over the record's draft), the marks next to its label, and, inside a list or a table, the accessible name it
 * goes by instead of a visible label. The node's `value` is the draft; its `errors()` are the API's messages for it.
 */
@Directive()
export abstract class FieldEditorBase {
  readonly field = input.required<EditField>();
  readonly control = input.required<FieldTree<unknown>>();
  readonly marks = input<FieldMarks | null>(null);

  /** Set inside a list or a table: the editor shows its input alone, named by this. */
  readonly ariaLabel = input<string | null>(null);

  /** Ids of this editor's elements (labels, help and messages refer to them). */
  protected readonly id = uniqueId('fe');
}

/** The node of one part of an object value ("host" of a server). */
export function part(control: FieldTree<unknown>, name: string): FieldTree<unknown> | undefined {
  return (control as unknown as Record<string, FieldTree<unknown> | undefined>)[name];
}

/** The node of one item of a list or row of a table. */
export function item(control: FieldTree<unknown>, index: number): FieldTree<unknown> | undefined {
  return (control as unknown as Record<number, FieldTree<unknown> | undefined>)[index];
}

/** A node typed as the input it is bound to expects (a text input binds a string). */
export function as<T>(control: FieldTree<unknown> | undefined): FieldTree<T> {
  return control as unknown as FieldTree<T>;
}

/** The messages on a node: the API's errors for it, placed by path after a save was refused. */
export function messagesOf(control: FieldTree<unknown> | undefined): string[] {
  return control ? control().errors().map((error) => error.message ?? 'Check this value.') : [];
}

/**
 * The marks next to a field's label: *, "This record only", "Edited", "Empty" for a required field still empty, and the
 * template editor's preview marks ("New in v4", "Changed").
 */
@Component({
  selector: 'app-field-marks',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (marks(); as marks) {
      @if (marks.required) {
        <span class="req" aria-hidden="true">*</span><span class="sr-only">(required)</span>
      }
      @if (marks.local) {
        <span class="local"><app-icon name="plus" size="xs" />This record only</span>
      }
      @if (marks.edited) {
        <span class="edited">Edited</span>
      }
      @if (marks.todo) {
        <span class="todo">Empty</span>
      }
      @if (marks.draft; as draft) {
        <span [class]="draft.kind === 'new' ? 'addmark' : 'edited'">{{ draft.text }}</span>
      }
    }
  `,
  styles: `:host { display: contents; }`,
})
export class FieldMarksView {
  readonly marks = input<FieldMarks | null>(null);
}

/** A field's messages under its input, in one paragraph whose id the input's aria-describedby names. */
@Component({
  selector: 'app-field-errors',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (errors().length > 0) {
      <p class="ferror" [id]="for()"><app-icon name="alert" size="xs" /><span>{{ errors().join(' ') }}</span></p>
    }
  `,
  styles: `:host { display: contents; }`,
})
export class FieldErrorsView {
  readonly errors = input<readonly string[]>([]);

  /** The id the paragraph takes (the editor's id plus "-err"). */
  readonly for = input.required<string>();
}

/** The ids an input's aria-describedby names: its help, its counter and its messages, the ones that are there. */
export function describedBy(...ids: (string | false | null | undefined)[]): string | null {
  const present = ids.filter((id): id is string => typeof id === 'string' && id.length > 0);
  return present.length > 0 ? present.join(' ') : null;
}
