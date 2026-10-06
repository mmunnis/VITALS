import { ChangeDetectionStrategy, Component, type Signal, type WritableSignal, input, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { type FieldTree, form, submit } from '@angular/forms/signals';
import type { Attachment } from '../../api/types';
import { EditContext, PendingSecrets } from '../edit-context';
import { FieldEditor } from '../field-editor';
import { type EditField, FIELD_TYPE_REGISTRY, type FieldMarks, entryOf } from '../field-type';

/** The draft an editor test edits: one field, "f". */
export interface TestDraft {
  values: Record<string, unknown>;
}

/** Shows one FieldEditor the way the edit page does, for the editor tests. */
@Component({
  selector: 'app-editor-host',
  imports: [FieldEditor],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<app-field-editor [field]="field()" [control]="control()" [marks]="marks()" [ariaLabel]="ariaLabel()" />`,
})
export class EditorHost {
  readonly field = input.required<EditField>();
  readonly control = input.required<FieldTree<unknown>>();
  readonly marks = input<FieldMarks | null>(null);
  readonly ariaLabel = input<string | null>(null);
}

/** An EditContext for tests: a record id, its attachments and the page's pending secret values. */
export class TestEditContext extends EditContext {
  readonly recordId: Signal<string> = signal('rec-1');
  readonly recordName: Signal<string> = signal('Harbor HR');
  readonly attachments: WritableSignal<readonly Attachment[]> = signal([]);
  readonly secrets = new PendingSecrets();
  readonly retrySecrets = vi.fn();
}

export interface RenderedEditor {
  readonly element: HTMLElement;
  readonly model: WritableSignal<TestDraft>;
  readonly form: FieldTree<TestDraft>;
  readonly control: FieldTree<unknown>;
  /** The field's draft value now. */
  value(): unknown;
  /** Lets the page settle after a change. */
  settle(): Promise<void>;
}

/**
 * Renders the editor of a type for a stored value (made into a draft by the registry, as the page does). The test's
 * TestBed must provide the field types (FIELD_TYPE_REGISTRY) and what the editor injects (EditContext, lookups…).
 */
export async function renderEditor(
  type: string,
  value: unknown,
  options: {
    settings?: Record<string, unknown> | null;
    label?: string;
    help?: string | null;
    required?: boolean;
    alone?: boolean;
    marks?: FieldMarks | null;
    ariaLabel?: string | null;
    /** The value is a list of items of the type, handed to its editor whole (as a list field does). */
    list?: boolean;
  } = {},
): Promise<RenderedEditor> {
  const field: EditField = {
    key: 'f',
    label: options.label ?? 'Field',
    type,
    settings: options.settings ?? null,
    help: options.help ?? null,
    required: options.required ?? false,
    alone: options.alone ?? false,
  };
  const types = TestBed.inject(FIELD_TYPE_REGISTRY);
  const draft = options.list
    ? (Array.isArray(value) ? value : []).map((element) => entryOf(types, type).toDraft(element, field, types))
    : entryOf(types, type).toDraft(value, field, types);
  const model = signal<TestDraft>({ values: { f: draft } });
  const tree = TestBed.runInInjectionContext(() => form(model));
  const control = (tree.values as unknown as Record<string, FieldTree<unknown>>)['f']!;
  const fixture = TestBed.createComponent(EditorHost);
  fixture.componentRef.setInput('field', field);
  fixture.componentRef.setInput('control', control);
  fixture.componentRef.setInput('marks', options.marks ?? null);
  fixture.componentRef.setInput('ariaLabel', options.ariaLabel ?? null);
  await fixture.whenStable();
  return {
    element: fixture.nativeElement as HTMLElement,
    model,
    form: tree,
    control,
    value: () => model().values['f'],
    settle: () => fixture.whenStable(),
  };
}

/** Places the API's messages on nodes, as the page does after a refused save. */
export async function placeErrors(tree: FieldTree<unknown>, errors: readonly { readonly node: FieldTree<unknown>; readonly message: string }[]): Promise<void> {
  await submit(tree, {
    action: async () => errors.map((error) => ({ kind: 'server', message: error.message, fieldTree: error.node })),
    ignoreValidators: 'all',
  });
}

/** The node of one part of an object value, for placing messages in tests. */
export function part(control: FieldTree<unknown>, name: string): FieldTree<unknown> {
  return (control as unknown as Record<string, FieldTree<unknown>>)[name]!;
}

/** Types into an input or text area as a person does. */
export function typeInto(input: HTMLInputElement | HTMLTextAreaElement, text: string): void {
  input.value = text;
  input.dispatchEvent(new Event('input'));
}
