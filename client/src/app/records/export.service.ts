import { DOCUMENT } from '@angular/common';
import { HttpClient, type HttpResponse } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { type Observable, map } from 'rxjs';
import { apiBase, type Schemas } from '../api/types';

export type ExportRequest = Schemas['ExportRequest'];

/** The export formats, as the API names them. */
export type ExportFormat = 'html' | 'pdf' | 'docx' | 'md' | 'json';

/** The formats of an on-call summary: every one but JSON. */
export type OnCallFormat = Exclude<ExportFormat, 'json'>;

/** A file the API made: its name (from Content-Disposition) and its content. */
export interface ExportedFile {
  readonly fileName: string;
  readonly blob: Blob;
}

/**
 * The name the API gives an export (`ExportFileNames` in src/Vitals.Export): the record's name with letters and digits
 * only (accents dropped, anything else a hyphen, at most 80 characters), the day and the extension:
 * "Harbor-HR-2026-10-06.html". The dialog shows it before the file is made; the download takes the API's own.
 */
export function exportFileName(recordName: string, day: string, extension: string): string {
  return `${exportStem(recordName, day)}.${extension}`;
}

/** The name the API gives an on-call summary: "Harbor-HR-on-call-2026-10-06.pdf". */
export function onCallFileName(recordName: string, day: string, extension: string): string {
  return `${exportStem(recordName, day).slice(0, -day.length - 1)}-on-call-${day}.${extension}`;
}

/** The file name without its extension: "Harbor-HR-2026-10-06". */
export function exportStem(recordName: string, day: string): string {
  const stem = recordName
    .normalize('NFD')
    .replace(/\p{Mn}/gu, '')
    .replace(/[^A-Za-z0-9]+/g, '-')
    .replace(/^-+|-+$/g, '')
    .slice(0, 80)
    .replace(/-+$/, '');
  return `${stem || 'export'}-${day}`;
}

/** The file name in a Content-Disposition header: `filename*` (UTF-8) first, then `filename`. */
export function fileNameOf(disposition: string | null): string | null {
  if (!disposition) {
    return null;
  }

  const star = /filename\*\s*=\s*UTF-8''([^;]+)/i.exec(disposition);
  if (star) {
    try {
      return decodeURIComponent(star[1]!.trim());
    } catch {
      // fall through to the plain name
    }
  }

  const plain = /filename\s*=\s*"?([^";]+)"?/i.exec(disposition);
  return plain ? plain[1]!.trim() : null;
}

/**
 * `POST records/{id}/export` and `POST records/{id}/export/on-call` (sub-project 3 spec 4). The file comes back as a
 * blob through HttpClient, so the antiforgery header goes with it and a refusal can be shown; unsubscribing stops it.
 * Each call is one request.
 */
@Injectable({ providedIn: 'root' })
export class ExportService {
  private readonly http = inject(HttpClient);

  export(recordId: string, request: ExportRequest, fallbackName: string): Observable<ExportedFile> {
    return this.file(`${apiBase}/records/${encodeURIComponent(recordId)}/export`, request, fallbackName);
  }

  /** `POST records/{id}/export/on-call`: the record's on-call summary, one printed page (sub-project 3 spec 3c). */
  onCall(recordId: string, format: OnCallFormat, fallbackName: string): Observable<ExportedFile> {
    return this.file(`${apiBase}/records/${encodeURIComponent(recordId)}/export/on-call`, { format }, fallbackName);
  }

  private file(url: string, body: unknown, fallbackName: string): Observable<ExportedFile> {
    return this.http
      .post(url, body, { observe: 'response', responseType: 'blob' })
      .pipe(map((response: HttpResponse<Blob>) => ({ fileName: fileNameOf(response.headers.get('Content-Disposition')) ?? fallbackName, blob: response.body ?? new Blob() })));
  }
}

/** Hands a file to the browser to save, as a link with a download name would (a separate service, so tests can watch it). */
@Injectable({ providedIn: 'root' })
export class Downloads {
  private readonly document = inject(DOCUMENT);

  save(file: ExportedFile): void {
    // Saved as plain bytes: even a browser that ignored `download` would not show an HTML export inside VITALS.
    const url = URL.createObjectURL(new Blob([file.blob], { type: 'application/octet-stream' }));
    const link = this.document.createElement('a');
    link.href = url;
    link.download = file.fileName;
    link.hidden = true;
    this.document.body.append(link);
    link.click();
    link.remove();
    // The browser has the file once the click is handled; the address is let go of a little later, to be safe.
    setTimeout(() => URL.revokeObjectURL(url), 60_000);
  }
}
