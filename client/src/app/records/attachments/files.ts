import { HttpErrorResponse } from '@angular/common/http';
import type { RecordResponse, Schemas } from '../../api/types';
import { fileSize } from '../../fields/types/attachment';
import { asRecord } from '../../fields/values';

export type UploadLimits = Schemas['UploadLimitsResponse'];

/** Types that can run scripts in a browser: never allowed, whatever the settings say (spec 1, 4.5). */
const ACTIVE = new Set(['svg', 'svgz', 'html', 'htm', 'xhtml', 'xht', 'xml', 'js', 'mjs']);

const KINDS: Readonly<Record<string, string>> = {
  png: 'PNG image',
  jpg: 'JPEG image',
  jpeg: 'JPEG image',
  gif: 'GIF image',
  webp: 'WebP image',
  svg: 'SVG image',
  bmp: 'BMP image',
  tif: 'TIFF image',
  tiff: 'TIFF image',
  pdf: 'PDF',
  docx: 'Word document',
  doc: 'Word document',
  xlsx: 'Excel workbook',
  xls: 'Excel workbook',
  pptx: 'PowerPoint deck',
  ppt: 'PowerPoint deck',
  vsdx: 'Visio drawing',
  txt: 'Text file',
  log: 'Log file',
  md: 'Markdown file',
  csv: 'CSV file',
  zip: 'ZIP archive',
  msg: 'Outlook message',
};

/** The images the API serves in place (spec 1, 4.5). */
export const INLINE = new Set(['png', 'jpg', 'jpeg', 'gif', 'webp']);

/** "pdf" for "Payroll calendar.PDF"; '' for a name without one. */
export function extensionOf(fileName: string): string {
  const dot = fileName.lastIndexOf('.');
  return dot > 0 && dot < fileName.length - 1 ? fileName.slice(dot + 1).toLowerCase() : '';
}

/** "Word document", "PNG image"; "LOG file" for a type it doesn't name. */
export function kindName(fileName: string): string {
  const extension = extensionOf(fileName);
  return KINDS[extension] ?? (extension ? `${extension.toUpperCase()} file` : 'File');
}

/** The plate's code for a file: "PDF", "DOCX". */
export function plateCode(fileName: string): string {
  return extensionOf(fileName).toUpperCase().slice(0, 4) || 'FILE';
}

/** Why a file can't be added, in the sample's words: what is wrong, then what to do. */
export interface Refusal {
  readonly title: string;
  readonly fix: string | null;
}

function listed(extensions: readonly string[]): string {
  const upper = extensions.map((e) => e.toUpperCase());
  return upper.length <= 1 ? (upper[0] ?? '') : `${upper.slice(0, -1).join(', ')} and ${upper.at(-1)}`;
}

/**
 * Refuses, before it is sent, a file the API would refuse for its type or size (spec 2 section 9: the browser checks
 * both against `GET attachments/limits`). The API still checks every upload, its content included.
 */
export function checkFile(file: Pick<File, 'name' | 'size'>, limits: UploadLimits): Refusal | null {
  const extension = extensionOf(file.name);
  if (!extension) {
    return { title: 'The file needs an extension.', fix: 'Rename it so its name ends in its type, such as .pdf, then add it again.' };
  }

  if (ACTIVE.has(extension)) {
    return { title: `${extension.toUpperCase()} files aren’t allowed.`, fix: 'They can run scripts in a browser. Save it as PNG or PDF and add that instead.' };
  }

  if (!limits.extensions.includes(extension)) {
    return { title: `.${extension} files aren’t allowed here.`, fix: `VITALS takes ${listed(limits.extensions)}. Ask a VITALS administrator if you need another type.` };
  }

  if (file.size > limits.maxBytes) {
    return { title: `It’s ${fileSize(file.size)}, larger than ${limits.maxSizeText}.`, fix: `Files can be up to ${limits.maxSizeText}. Compress it or split it, then add it again.` };
  }

  return null;
}

/** What went wrong with an upload the API answered: a refusal (it won't take the file) or a stop (try again). */
export function uploadFailure(error: unknown, fileName: string): { readonly refusal: Refusal; readonly stopped: boolean } {
  const status = error instanceof HttpErrorResponse ? error.status : -1;
  const body = error instanceof HttpErrorResponse && error.error && typeof error.error === 'object' ? (error.error as { title?: unknown; errors?: Record<string, readonly string[]> }) : {};
  const message = body.errors?.['file']?.join(' ') ?? (typeof body.title === 'string' ? body.title : null);
  if (status === 0) {
    return { refusal: { title: 'VITALS couldn’t reach the server. The file wasn’t saved.', fix: 'Check your connection, then try again. It starts from the beginning.' }, stopped: true };
  }

  if (status >= 500) {
    return { refusal: { title: `The server had a problem (error ${status}). The file wasn’t saved.`, fix: 'Try again in a moment.' }, stopped: true };
  }

  if (status === 429) {
    return { refusal: { title: 'Too many uploads at once. The file wasn’t saved.', fix: 'Try again in a minute.' }, stopped: true };
  }

  if (status === 408) {
    return { refusal: { title: 'The server stopped waiting for the file. It wasn’t saved.', fix: 'Try again. It starts from the beginning.' }, stopped: true };
  }

  if (status === 401) {
    return { refusal: { title: 'Your session ended. The file wasn’t saved.', fix: 'Sign in again, then add it again.' }, stopped: true };
  }

  if (status === 403) {
    return { refusal: { title: 'Your role can’t add files.', fix: 'Ask a VITALS administrator if you need to.' }, stopped: false };
  }

  const mismatch = message ? /content is not a \.(\w+) file/i.exec(message) : null;
  if (mismatch) {
    const extension = mismatch[1]!.toLowerCase();
    const kind = KINDS[extension]?.replace(/ (image|document|workbook|deck|drawing|file|archive)$/, '') ?? extension.toUpperCase();
    return {
      refusal: {
        title: `Its content isn’t a ${kind}, though its name ends in .${extension}.`,
        fix: `It may be damaged, or another kind of file renamed. Open it to check, save it again as ${kind}, then add it.`,
      },
      stopped: false,
    };
  }

  return { refusal: { title: message ?? `${fileName} wasn’t added (error ${status}).`, fix: null }, stopped: false };
}

const ATTACHMENT_ID = /[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}/gi;

/** Every attachment id a value names: in an attachment field's list, or as `attachment:{id}` in rich text. */
function idsIn(value: unknown, found: Set<string>): void {
  if (typeof value === 'string') {
    for (const id of value.match(ATTACHMENT_ID) ?? []) {
      found.add(id.toLowerCase());
    }
  } else if (Array.isArray(value)) {
    value.forEach((item) => idsIn(item, found));
  } else if (asRecord(value)) {
    Object.values(asRecord(value)!).forEach((item) => idsIn(item, found));
  }
}

/** Where a record uses one of its files: the field, and the section it is in. */
export interface FileUse {
  readonly fieldKey: string;
  readonly label: string;
  readonly section: string;
  /** A rich-text field shows it as an image; an attachment field lists it. */
  readonly how: 'image' | 'file';
}

/**
 * Where the record uses each of its files, by attachment id (lower case): any text in a field that names the file's id,
 * as the API reads it when it refuses to delete a file still in use (AttachmentService.Mentions).
 */
export function fileUses(record: Pick<RecordResponse, 'layout' | 'values'>): Map<string, FileUse[]> {
  const uses = new Map<string, FileUse[]>();
  for (const section of record.layout) {
    for (const field of section.fields) {
      const found = new Set<string>();
      idsIn(record.values[field.key], found);
      for (const id of found) {
        const how = field.type === 'attachment' || asRecord(field.settings)?.['itemType'] === 'attachment' ? 'file' : 'image';
        uses.set(id, [...(uses.get(id) ?? []), { fieldKey: field.key, label: field.label, section: section.title, how }]);
      }
    }
  }

  return uses;
}
