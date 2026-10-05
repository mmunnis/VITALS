import type { Signal } from '@angular/core';
import type { Attachment } from '../api/types';

/**
 * What the field displays on one record page share, provided by that page: the record's id (secret values are
 * revealed by it) and its attachments (an attachment field and rich-text images name files by id). Displays outside
 * a record page get none, and say so.
 */
export abstract class RecordContext {
  abstract readonly recordId: Signal<string>;
  abstract readonly attachments: Signal<readonly Attachment[]>;
}
