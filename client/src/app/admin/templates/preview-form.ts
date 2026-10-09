import { Injectable, type Signal, signal } from '@angular/core';
import type { Attachment } from '../../api/types';
import { EditContext, PendingSecrets } from '../../fields/edit-context';
import { type EditField, type FieldTypes, entryOf } from '../../fields/field-type';
import { LEAD_FIELD } from '../../records/record-layout';
import type { EditItem, EditSection } from '../../records/edit/edit-model';
import { type DraftField, type DraftModel, type DraftSection } from './draft-model';

/**
 * What the editors in a preview share (the template editor's): no record, no files, nothing kept. The previews are
 * inert, so nothing is ever sent.
 */
@Injectable()
export class PreviewContext extends EditContext {
  readonly recordId: Signal<string> = signal('');
  readonly recordName: Signal<string> = signal('the new record');
  readonly attachments: Signal<readonly Attachment[]> = signal([]);
  readonly secrets = new PendingSecrets();

  retrySecrets(): void {
    // Nothing is sent from a preview.
  }
}

/** A draft's field as the edit page's editors take it. */
export function editField(field: DraftField, alone = false): EditField {
  return { key: field.key, label: field.label, type: field.type, settings: field.settings, help: field.help || null, required: field.required, alone };
}

/** A field's empty value, as its editor starts from it. */
export function emptyDraft(field: DraftField, types: FieldTypes): unknown {
  return entryOf(types, field.type).toDraft(null, editField(field), types);
}

/** The values of a new record: every field empty. */
export function emptyValues(model: DraftModel, types: FieldTypes): Record<string, unknown> {
  return Object.fromEntries(model.sections.flatMap((s) => s.fields.map((f) => [f.key, emptyDraft(f, types)])));
}

/** The edit page's sections of a new record made from the draft (records/edit/edit-model's `editSections`). */
export function previewSections(model: DraftModel, types: FieldTypes): EditSection[] {
  return model.sections.map((section: DraftSection, i) => {
    const alone = section.fields.length === 1 && entryOf(types, section.fields[0]!.type).layout(editField(section.fields[0]!), types) === 'block';
    return {
      key: section.key,
      title: section.title || 'Untitled section',
      order: (i + 1) * 10,
      local: false,
      items: section.fields.map(
        (field, j): EditItem => ({
          field: { ...editField(field, alone), order: (j + 1) * 10, pinned: field.pinned, source: 'template' },
          layout: field.key === LEAD_FIELD && field.type === 'richText' ? 'wide' : entryOf(types, field.type).layout(editField(field), types),
          local: false,
        }),
      ),
    };
  });
}
