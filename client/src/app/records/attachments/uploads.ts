import { DOCUMENT } from '@angular/common';
import { HttpClient, HttpEventType, HttpRequest, httpResource } from '@angular/common/http';
import { DestroyRef, Injectable, computed, effect, inject, signal, untracked } from '@angular/core';
import type { Subscription } from 'rxjs';
import { apiBase, type Attachment } from '../../api/types';
import { AuthService } from '../../auth/auth.service';
import { type Refusal, type UploadLimits, checkFile, uploadFailure } from './files';

/** Spec 2 section 9: two uploads run at a time; the rest wait their turn. */
export const PARALLEL_UPLOADS = 2;

/** A success the API sent without the file it made: nothing to show, so it can be tried again. */
const NO_ANSWER: Refusal = { title: 'The server didn’t say what it saved.', fix: 'Try again. It starts from the beginning.' };

/** Where a file is on its way in. */
export type UploadState = 'waiting' | 'up' | 'done' | 'refused' | 'stopped';

/** One file being added to a record, as the intake list shows it. */
export interface Upload {
  readonly id: number;
  readonly recordId: string;
  readonly file: File;
  readonly state: UploadState;
  /** Bytes sent so far, and of how many. */
  readonly loaded: number;
  readonly total: number;
  readonly problem: Refusal | null;
  /** The attachment the API made of it, once it is in. */
  readonly attachment: Attachment | null;
  /** Who asked for it: an attachment field takes the file once it is in. */
  readonly target: string | null;
}

/**
 * The size limit and the allowed types (`GET attachments/limits`), read once per session when first needed, and read
 * again when the first read failed. Until they arrive, the API's own checks are the only ones.
 */
@Injectable({ providedIn: 'root' })
export class UploadLimitsService {
  private readonly limits = httpResource<UploadLimits>(() => `${apiBase}/attachments/limits`);

  /** The limits, once they have arrived. */
  readonly value = computed(() => (this.limits.hasValue() ? this.limits.value() : null));

  /** Reads the limits again if the last read failed. */
  ensure(): void {
    if (this.limits.status() === 'error') {
      this.limits.reload();
    }
  }
}

/**
 * The files on their way into records: each is checked against the limits, then sent with its progress, two at a time
 * (spec 2 section 9); a refusal says why and what to do, a stop (a network failure, a server error, a busy server) can
 * be tried again from the beginning. One queue for the whole app, so an upload goes on when its page is left and the
 * file still arrives on its record. Leaving VITALS while files are on their way asks first; signing out stops them. A
 * file dropped where nothing takes files is ignored, rather than the browser leaving VITALS to open it.
 */
@Injectable({ providedIn: 'root' })
export class UploadQueue {
  private readonly http = inject(HttpClient);
  private readonly limits = inject(UploadLimitsService);
  private readonly running = new Map<number, Subscription>();
  private next = 1;
  private readonly finished = new Set<(upload: Upload) => void>();

  private readonly list = signal<readonly Upload[]>([]);
  readonly uploads = this.list.asReadonly();

  /** How many are in each state: "1 added · 2 uploading · 1 waiting". */
  readonly counts = computed(() => {
    const count = (state: UploadState) => this.list().filter((u) => u.state === state).length;
    return { done: count('done'), up: count('up'), waiting: count('waiting'), refused: count('refused'), stopped: count('stopped') };
  });

  /** Nothing is on its way: the list can be cleared. */
  readonly settled = computed(() => this.counts().up === 0 && this.counts().waiting === 0);

  /** Files are on their way. */
  readonly busy = computed(() => !this.settled());

  constructor() {
    const auth = inject(AuthService);
    effect(() => {
      if (auth.user() === null) {
        untracked(() => this.stopAll());
      }
    });

    const window = inject(DOCUMENT).defaultView;
    if (window) {
      const leaving = (event: BeforeUnloadEvent) => {
        if (this.busy()) {
          event.preventDefault();
        }
      };
      const stray = (event: DragEvent) => {
        if (!event.defaultPrevented && event.dataTransfer?.types.includes('Files')) {
          event.preventDefault();
          if (event.type === 'dragover') {
            event.dataTransfer.dropEffect = 'none';
          }
        }
      };
      window.addEventListener('beforeunload', leaving);
      window.addEventListener('dragover', stray);
      window.addEventListener('drop', stray);
      inject(DestroyRef).onDestroy(() => {
        window.removeEventListener('beforeunload', leaving);
        window.removeEventListener('dragover', stray);
        window.removeEventListener('drop', stray);
      });
    }

    inject(DestroyRef).onDestroy(() => this.stopAll());
  }

  /** Called with each file the API took. */
  onAdded(listener: (upload: Upload) => void): () => void {
    this.finished.add(listener);
    return () => this.finished.delete(listener);
  }

  /** Adds files to the record: each is checked, then queued. `target` names who asked (an attachment field's key). */
  add(recordId: string, files: Iterable<File>, target: string | null = null): void {
    this.limits.ensure();
    const limits = this.limits.value();
    const added = [...files].map((file): Upload => {
      const refusal = limits ? checkFile(file, limits) : null;
      return { id: this.next++, recordId, file, state: refusal ? 'refused' : 'waiting', loaded: 0, total: file.size, problem: refusal, attachment: null, target };
    });
    this.list.update((list) => [...list, ...added]);
    this.pump();
  }

  /** Stops a file that is waiting or on its way, and takes it off the list. */
  cancel(id: number): void {
    this.running.get(id)?.unsubscribe();
    this.running.delete(id);
    this.list.update((list) => list.filter((u) => u.id !== id));
    this.pump();
  }

  /** Sends a stopped file again, from the beginning. */
  retry(id: number): void {
    this.change(id, { state: 'waiting', loaded: 0, problem: null });
    this.pump();
  }

  /** Takes a finished, refused or stopped file off the list. */
  dismiss(id: number): void {
    this.list.update((list) => list.filter((u) => u.id !== id || u.state === 'up' || u.state === 'waiting'));
  }

  /** Clears the list (or the files named) of everything that isn't on its way. */
  clear(ids?: Iterable<number>): void {
    const only = ids ? new Set(ids) : null;
    this.list.update((list) => list.filter((u) => u.state === 'up' || u.state === 'waiting' || (only !== null && !only.has(u.id))));
  }

  /** Stops every file and empties the list (signing out). */
  private stopAll(): void {
    this.running.forEach((subscription) => subscription.unsubscribe());
    this.running.clear();
    if (this.list().length > 0) {
      this.list.set([]);
    }
  }

  private pump(): void {
    const waiting = this.list().filter((u) => u.state === 'waiting');
    const free = PARALLEL_UPLOADS - this.list().filter((u) => u.state === 'up').length;
    for (const upload of waiting.slice(0, Math.max(0, free))) {
      this.send(upload);
    }
  }

  private send(upload: Upload): void {
    this.change(upload.id, { state: 'up', loaded: 0 });
    const form = new FormData();
    form.append('file', upload.file, upload.file.name);
    const request = new HttpRequest('POST', `${apiBase}/records/${encodeURIComponent(upload.recordId)}/attachments`, form, { reportProgress: true });
    const subscription = this.http.request<Attachment>(request).subscribe({
      next: (event) => {
        if (event.type === HttpEventType.UploadProgress) {
          this.change(upload.id, { loaded: event.loaded, total: event.total ?? upload.total });
        } else if (event.type === HttpEventType.Response && event.body) {
          this.change(upload.id, { state: 'done', loaded: upload.total, attachment: event.body });
          const done = this.list().find((u) => u.id === upload.id);
          if (done) {
            this.finished.forEach((listener) => listener(done));
          }
        } else if (event.type === HttpEventType.Response) {
          this.change(upload.id, { state: 'stopped', problem: NO_ANSWER });
        }
      },
      error: (error: unknown) => {
        const failure = uploadFailure(error, upload.file.name);
        this.change(upload.id, { state: failure.stopped ? 'stopped' : 'refused', problem: failure.refusal });
        this.running.delete(upload.id);
        this.pump();
      },
      complete: () => {
        this.running.delete(upload.id);
        this.pump();
      },
    });
    this.running.set(upload.id, subscription);
  }

  private change(id: number, changes: Partial<Upload>): void {
    this.list.update((list) => list.map((u) => (u.id === id ? { ...u, ...changes } : u)));
  }
}
