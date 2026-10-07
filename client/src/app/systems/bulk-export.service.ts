import { HttpClient, HttpErrorResponse, type HttpResponse } from '@angular/common/http';
import { DestroyRef, Injectable, InjectionToken, effect, inject, signal, untracked } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { apiBase, type Schemas } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { Downloads, type ExportFormat, fileNameOf } from '../records/export.service';
import { ToastService } from '../shared/toast.service';

export type BulkExport = Schemas['BulkExportResponse'];

/** How often a waiting or running bulk export is asked after, in milliseconds. */
export const BULK_POLL_MS = new InjectionToken<number>('BULK_POLL_MS', { factory: () => 1500 });

/** The longest wait between asks after failed ones (they back off, doubling, up to this). */
export const BULK_BACKOFF_MAX_MS = 30_000;

/** The most systems one bulk export of chosen systems can hold (BulkExportEndpoints.MaxSystems). */
export const MAX_CHOSEN = 1000;

/** A request: the person's new job, or their own one already waiting or running (a person has one at a time). */
export interface BulkStart {
  readonly job: BulkExport;
  readonly active: boolean;
}

/** Waiting or running: the one bulk export a person may have at a time. */
export function isActive(job: BulkExport | null | undefined): boolean {
  return job?.state === 'waiting' || job?.state === 'running';
}

/** "1st", "2nd", "3rd", "11th": a place in line. */
export function ordinal(n: number): string {
  const tens = n % 100;
  const units = n % 10;
  return `${n}${tens >= 11 && tens <= 13 ? 'th' : units === 1 ? 'st' : units === 2 ? 'nd' : units === 3 ? 'rd' : 'th'}`;
}

/** What a stopped bulk export's toast says, by why it stopped. */
export function stoppedText(job: BulkExport): string {
  return job.failedBecause === 'system' && job.current
    ? `Your bulk export stopped at ${job.current}. Start it again from the Systems list.`
    : job.failedBecause === 'size'
      ? `Your bulk export stopped at ${job.current}: its .zip grew too large. Export fewer systems at a time.`
      : job.failedBecause === 'storage'
      ? 'Your bulk export stopped: its .zip couldn’t be written. The error is in the log for Administrators.'
      : 'Your bulk export stopped before its first system. The error is in the log for Administrators.';
}

/**
 * Bulk export (sub-project 3 spec 3c, 9): the signed-in person's newest bulk export (`GET exports/bulk/latest`; each
 * person sees only their own), asking for one (`POST exports/bulk`, of chosen systems or, for Administrators, every
 * system), and its .zip (`GET exports/bulk/{id}/file`, sent once). While it waits its turn or runs it is asked after
 * every 1.5 seconds, so the Systems list's button and the dialog follow it; failed asks back off up to 30 seconds, a job
 * the server no longer knows (it restarted) is read again as the newest, and an answer older than the last one is
 * ignored. A ready file is read again when its day is up. When a job finishes or stops a toast says so, unless the
 * dialog is open and says so itself (`watch`). Signing out forgets it all.
 */
@Injectable({ providedIn: 'root' })
export class BulkExports {
  private readonly http = inject(HttpClient);
  private readonly downloads = inject(Downloads);
  private readonly toasts = inject(ToastService);
  private readonly pollMs = inject(BULK_POLL_MS);
  private readonly latest = signal<BulkExport | null>(null);
  private timer: ReturnType<typeof setTimeout> | null = null;
  private delay = this.pollMs;
  private asked = 0;
  private answered = 0;
  private watchers = 0;

  /** The person's newest bulk export, or null when they have had none (or it hasn't been read yet). */
  readonly job = this.latest.asReadonly();

  constructor() {
    inject(DestroyRef).onDestroy(() => this.stopTimer());
    const auth = inject(AuthService);
    effect(() => {
      if (!auth.user()) {
        untracked(() => this.forget());
      }
    });
  }

  /** Reads the person's newest bulk export, and follows it while it waits or runs. */
  async refresh(): Promise<BulkExport | null> {
    const asked = ++this.asked;
    const { job } = await firstValueFrom(this.http.get<Schemas['LatestBulkExportResponse']>(`${apiBase}/exports/bulk/latest`));
    this.answer(asked, job ?? null);
    return job ?? null;
  }

  /**
   * Asks for a bulk export: of the chosen systems' ids, or of every system when there are none (Administrators). When
   * the person already has one waiting or running, that one comes back as active; when it finished in between, the
   * request is tried once more.
   */
  async start(format: ExportFormat, systemIds: readonly string[] | null, includeArchived = false): Promise<BulkStart> {
    const body = systemIds ? { format, systemIds } : { format, includeArchived };
    for (let attempt = 0; ; attempt++) {
      const asked = ++this.asked;
      try {
        const job = await firstValueFrom(this.http.post<BulkExport>(`${apiBase}/exports/bulk`, body));
        this.answer(asked, job);
        return { job, active: false };
      } catch (error) {
        if (!(error instanceof HttpErrorResponse && error.status === 409)) {
          throw error;
        }

        const mine = await this.refresh();
        if (mine && isActive(mine)) {
          return { job: mine, active: true };
        }

        if (attempt > 0) {
          throw error;
        }
      }
    }
  }

  /** Downloads the finished .zip (the server then removes it) and reads the job again. */
  async download(job: BulkExport): Promise<string> {
    const response: HttpResponse<Blob> = await firstValueFrom(this.http.get(`${apiBase}/exports/bulk/${encodeURIComponent(job.id)}/file`, { observe: 'response', responseType: 'blob' }));
    const fileName = fileNameOf(response.headers.get('Content-Disposition')) ?? job.fileName ?? 'vitals-export.zip';
    this.downloads.save({ fileName, blob: response.body ?? new Blob() });
    await this.refresh().catch(() => undefined);
    return fileName;
  }

  /** The dialog is open and says itself when the job finishes or stops: no toast meanwhile. Returns the release. */
  watch(): () => void {
    this.watchers++;
    let released = false;
    return () => {
      if (!released) {
        released = true;
        this.watchers--;
      }
    };
  }

  /** An answer, unless a newer one has already been taken. */
  private answer(asked: number, job: BulkExport | null): void {
    if (asked < this.answered) {
      return;
    }

    this.answered = asked;
    this.delay = this.pollMs;
    this.adopt(job);
  }

  private adopt(job: BulkExport | null): void {
    const before = this.latest();
    this.latest.set(job);
    if (job && before?.id === job.id && isActive(before) && this.watchers === 0) {
      if (job.state === 'ready') {
        this.toasts.show(`Your bulk export is ready: ${job.fileName}. Download it from the Systems list.`);
      } else if (job.state === 'failed') {
        this.toasts.show(stoppedText(job));
      }
    }

    this.stopTimer();
    if (isActive(job)) {
      this.later(() => this.poll(job!.id), this.delay);
    } else if (job?.state === 'ready' && job.expiresAt) {
      // Read again when its day is up, so the button doesn't offer a file the server has removed.
      // (A timer can wait about 24 days at most; a file's day is far shorter.)
      this.later(() => void this.refresh().catch(() => undefined), Math.min(2_147_483_647, Math.max(0, Date.parse(job.expiresAt) - Date.now()) + 1000));
    }
  }

  private poll(id: string): void {
    const asked = ++this.asked;
    firstValueFrom(this.http.get<BulkExport>(`${apiBase}/exports/bulk/${encodeURIComponent(id)}`)).then(
      (job) => this.answer(asked, job),
      (error: unknown) => {
        if (!(error instanceof HttpErrorResponse)) {
          return;
        }

        if (error.status === 404) {
          // The server no longer knows it (it restarted, or it is long past): the newest job is the one to show.
          void this.refresh().catch(() => this.forget());
        } else if (error.status === 0 || error.status >= 500) {
          // A dropped request or a server error: asked again, a little later each time.
          this.delay = Math.min(BULK_BACKOFF_MAX_MS, this.delay * 2);
          this.later(() => this.poll(id), this.delay);
        }

        // Signed out, or no longer allowed: it stops.
      },
    );
  }

  private forget(): void {
    this.stopTimer();
    this.asked++;
    this.answered = this.asked;
    this.latest.set(null);
  }

  private later(work: () => void, ms: number): void {
    this.stopTimer();
    this.timer = setTimeout(() => {
      this.timer = null;
      work();
    }, ms);
  }

  private stopTimer(): void {
    if (this.timer !== null) {
      clearTimeout(this.timer);
      this.timer = null;
    }
  }
}
