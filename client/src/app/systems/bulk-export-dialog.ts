import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, Injector, afterNextRender, computed, effect, inject, signal, viewChild } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { apiBase, type ProblemDetails, type SystemListItem, type SystemListPage } from '../api/types';
import { fileSize } from '../fields/types/attachment';
import { type ExportFormat, exportStem } from '../records/export.service';
import { CLOCK, formatMoment, formatTime, isoDay } from '../shared/dates';
import { Icon } from '../shared/icon';
import { actionFailure, validationErrors } from '../shared/problems';
import { ToastService } from '../shared/toast.service';
import { BulkExports, isActive, ordinal } from './bulk-export.service';

/** A system chosen on the Systems list, as the dialog lists it. */
export type ChosenSystem = Pick<SystemListItem, 'id' | 'name' | 'classCode' | 'isArchived'>;

/** A format as the bulk dialog offers it (the sample's plates, with what each is good for in bulk). */
export const BULK_FORMATS: readonly { readonly value: ExportFormat; readonly label: string; readonly good: string }[] = [
  { value: 'html', label: 'HTML', good: 'Good for a read-only copy anyone can open.' },
  { value: 'pdf', label: 'PDF', good: 'Good for an audit or a printed binder.' },
  { value: 'docx', label: 'Word', good: 'Good for handing documentation to a vendor.' },
  { value: 'md', label: 'Markdown', good: 'Good for loading a wiki or a repository.' },
  { value: 'json', label: 'JSON', good: 'Good for a backup you can import later.' },
];

/** The most ticks the job plate draws; a longer list of systems shares them out. */
export const MAX_TICKS = 48;

/** The most chosen systems the list shows before it scrolls. */
const LIST_ROWS = 5;

/** The most waiting exports the line draws before it says how many more. */
const LINE_SLOTS = 3;

/** What the systems register holds, for an export of every system: how many active systems (and the first two names), and the archived ones. */
interface Register {
  readonly active: number;
  readonly first: readonly string[];
  readonly archived: number;
  readonly archivedNames: readonly string[];
}

interface LabelLine {
  readonly title: string;
  readonly detail: string;
  readonly on: boolean;
}

/** "in 3 minutes", "in 1 minute", "in less than a minute". */
function took(from: string, to: string): string {
  const minutes = Math.round((Date.parse(to) - Date.parse(from)) / 60_000);
  return minutes < 1 ? 'in less than a minute' : minutes === 1 ? 'in 1 minute' : `in ${minutes} minutes`;
}

/** "Oct 4 at 2:35 PM", in the reader's own time. */
function when(moment: string): string {
  return `${formatMoment(moment).replace(/, \d{4}$/, '')} at ${formatTime(new Date(moment))}`;
}

/** "1 system", "3 systems". */
function systems(n: number): string {
  return n === 1 ? '1 system' : `${n} systems`;
}

/** "A", "A and B", "A, B and C". */
function andList(items: readonly string[]): string {
  return items.length <= 1 ? (items[0] ?? '') : `${items.slice(0, -1).join(', ')} and ${items.at(-1)}`;
}

/**
 * The bulk export dialog (sub-project 3 spec 3c, 9; the approved sample export-dialog.html, "Bulk export"), from the
 * Systems list: for the systems a person selected ("Export N systems", anyone who can read them) or for every system
 * ("Export all systems", Administrators), the format of each system's file, with the label of what the .zip holds;
 * then the person's job: waiting its turn (its place in line), running (a tick a system; the dialog can be closed),
 * and the finished file to download once. A person has one bulk export at a time: asking for another while theirs
 * waits or runs says so and offers to show it. A failed job says at which system it stopped, and a file nobody
 * downloaded within a day says it was removed.
 */
@Component({
  selector: 'app-bulk-export-dialog',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @let job = bulk.job();
    <dialog class="modal modal--lg xdlg" #dialog aria-labelledby="bk-title" (close)="closed()">
      <form novalidate (submit)="submit($event)">
        <div class="modal__head">
          <h2 id="bk-title">{{ title() }}</h2>
          <button class="btn btn--icon btn--quiet" type="button" aria-label="Close" (click)="close()"><app-icon name="x" /></button>
        </div>
        <div class="modal__body">
          <div class="notices">
            @if (view() === 'ready' && job) {
              <section class="notice notice--sm notice--go" aria-labelledby="bk-n">
                <div class="notice__k"><app-icon name="check" /><span class="notice__small">Ready</span></div>
                <div class="notice__txt">
                  <h3 id="bk-n" tabindex="-1">{{ job.fileName }} is ready · {{ size(job.sizeBytes) }}</h3>
                  <p>
                    Kept until you download it, or until {{ at(job.expiresAt) }}, whichever comes first. Only you can download it.
                    @if (job.notExported.length > 0) {
                      {{ job.notExported.length === 1 ? '1 system you chose was' : job.notExported.length + ' systems you chose were' }} deleted from VITALS before it could be exported; the README names {{ job.notExported.length === 1 ? 'it' : 'them' }}.
                    }
                  </p>
                </div>
              </section>
            } @else if (view() === 'already' && job) {
              <section class="notice notice--sm notice--new" aria-labelledby="bk-n">
                <div class="notice__k"><app-icon name="info" /><span class="notice__small">{{ job.state === 'waiting' ? 'Waiting' : 'Running' }}</span></div>
                <div class="notice__txt">
                  <h3 id="bk-n" tabindex="-1">You already have a bulk export {{ job.state === 'waiting' ? 'waiting' : 'running' }}.</h3>
                  <p>{{ alreadyText() }}</p>
                </div>
                <div class="notice__act">
                  <button class="btn btn--sm" type="button" (click)="showJob()"><app-icon name="chev" size="xs" />Show its progress</button>
                </div>
              </section>
            } @else if (problem(); as text) {
              <section class="notice notice--sm notice--err" aria-labelledby="bk-n">
                <div class="notice__k"><app-icon name="alert" /><span class="notice__small">Not done</span></div>
                <div class="notice__txt">
                  <h3 id="bk-n" tabindex="-1">{{ text.title }}</h3>
                  <p>{{ text.detail }}</p>
                </div>
              </section>
            } @else if (following() && job?.state === 'failed') {
              <section class="notice notice--sm notice--err" aria-labelledby="bk-n">
                <div class="notice__k"><app-icon name="alert" /><span class="notice__small">Stopped</span></div>
                <div class="notice__txt">
                  @if (job!.failedBecause === 'system' && job!.current) {
                    <h3 id="bk-n" tabindex="-1">Your bulk export stopped at {{ job!.current }}.</h3>
                    <p>VITALS couldn’t write that system’s file, so nothing was kept. The error is in the log for Administrators. Start again; if it stops at the same system, export that system on its own to see what’s wrong.</p>
                  } @else if (job!.failedBecause === 'size') {
                    <h3 id="bk-n" tabindex="-1">Your bulk export stopped at {{ job!.current }}: its .zip grew too large.</h3>
                    <p>VITALS keeps a bulk export’s .zip up to a set size, and this one passed it, so nothing was kept. Export fewer systems at a time, or choose Markdown or JSON, which make smaller files.</p>
                  } @else if (job!.failedBecause === 'storage') {
                    <h3 id="bk-n" tabindex="-1">Your bulk export stopped: its .zip couldn’t be written.</h3>
                    <p>The server’s disk may be full, or VITALS can’t write its bulk exports folder, so nothing was kept. The error is in the log for Administrators. Start again once that is fixed.</p>
                  } @else {
                    <h3 id="bk-n" tabindex="-1">Your bulk export stopped before its first system.</h3>
                    <p>VITALS couldn’t list the systems or read the export theme, so nothing was kept. The error is in the log for Administrators. Start again.</p>
                  }
                </div>
              </section>
            } @else if (following() && job?.state === 'removed' && job?.removedBecause === 'expired') {
              <section class="notice notice--sm notice--new" aria-labelledby="bk-n">
                <div class="notice__k"><app-icon name="clock" /><span class="notice__small">Removed</span></div>
                <div class="notice__txt">
                  <h3 id="bk-n" tabindex="-1">Your last bulk export is no longer available.</h3>
                  <p>It was made on {{ at(job!.finishedAt) }} and removed a day later, as every bulk export is. Start a new one; it takes a few minutes.</p>
                </div>
              </section>
            }
          </div>

          @if (view() === 'choose' || view() === 'already') {
            <div class="xgrid">
              <div class="xopts">
                @if (mode() === 'chosen') {
                  <p class="modal__lede">One <span class="mono">.zip</span> with a file for each system you selected, each with its components and knowledge entries. It runs in the background, in turn with other people’s bulk exports.</p>
                  <section class="chosen" aria-labelledby="ch-h">
                    <div class="chosen__strip"><h3 id="ch-h">Your selection</h3><span>{{ systemsText(chosen().length) }}</span></div>
                    <div
                      class="chosen__scroll"
                      [attr.tabindex]="chosen().length > listRows ? 0 : null"
                      [attr.role]="chosen().length > listRows ? 'region' : null"
                      [attr.aria-label]="chosen().length > listRows ? 'The ' + chosen().length + ' selected systems' : null"
                    >
                      <ul class="chosen__list">
                        @for (system of chosen(); track system.id) {
                          <li>
                            <span class="mcls" [class.hatch]="system.isArchived" aria-hidden="true">{{ system.classCode }}</span>
                            <span class="chosen__name">{{ system.name }}</span>
                            @if (system.isArchived) {
                              <span class="stag stag--quiet"><span>Archived</span></span>
                            } @else if (system.classCode) {
                              <span class="sr-only">, class {{ system.classCode }}</span>
                            }
                          </li>
                        }
                      </ul>
                    </div>
                    <p class="chosen__foot"><app-icon name="info" size="xs" /><span>To change it, close this window and tick other systems on the Systems list.</span></p>
                  </section>
                } @else {
                  <p class="modal__lede">One <span class="mono">.zip</span> with a file for every system, each with its components and knowledge entries. It runs in the background and can take a few minutes.</p>
                }
                <fieldset class="fmtpick" [disabled]="starting() || view() === 'already'">
                  <legend class="flabel">Format of each system’s file</legend>
                  @for (f of formats; track f.value) {
                    <label class="fcard">
                      <input type="radio" name="bfmt" [value]="f.value" [checked]="format() === f.value" (change)="format.set(f.value)" />
                      <span class="ftype" aria-hidden="true">{{ f.value }}</span>
                      <span class="fcard__name">{{ f.label }} <span class="fcard__ext">.{{ f.value }}</span></span>
                      <span class="fcard__good">{{ f.good }}</span>
                      <span class="fcard__lamp" aria-hidden="true"></span>
                    </label>
                  }
                </fieldset>
                <fieldset class="inclpick" [disabled]="view() === 'already'">
                  <legend class="flabel">Include</legend>
                  @if (mode() === 'every') {
                    <div class="incl">
                      <button class="switch" type="button" role="switch" [attr.aria-checked]="archived()" aria-labelledby="bk-arch-n" aria-describedby="bk-arch-d" [disabled]="starting()" (click)="archived.set(!archived())"><span class="switch__track" aria-hidden="true"></span></button>
                      <span class="incl__name" id="bk-arch-n">Archived systems</span>
                      <span class="incl__sub" id="bk-arch-d">{{ archivedText() }}</span>
                    </div>
                  }
                  <div class="incl is-fixed">
                    <span class="incl__fixed" aria-hidden="true"><app-icon name="lock" size="xs" /></span>
                    <span class="incl__name">Attachments and sensitive fields</span>
                    <span class="incl__sub">Always left out of a bulk export. Export a system on its own to include them.</span>
                  </div>
                </fieldset>
              </div>
              <aside class="xlabel" aria-labelledby="bl-h">
                <div class="xlabel__strip"><h3 id="bl-h">In the .zip</h3><span>{{ chosenFormat().label }}</span></div>
                <div class="xlabel__file">
                  <span class="ftype ftype--img" aria-hidden="true">zip</span>
                  <span class="xlabel__name">{{ zipName() }}</span>
                  <span class="xlabel__what">Kept for a day, or until it’s downloaded</span>
                </div>
                <ol class="xlines">
                  @for (line of lines(); track line.title) {
                    <li class="xline" [class.is-off]="!line.on">
                      <span class="xline__lamp" aria-hidden="true"></span>
                      <span class="xline__t">{{ line.title }}@if (!line.on) {<span class="sr-only">, left out</span>}</span>
                      <span class="xline__d">{{ line.detail }}</span>
                    </li>
                  }
                </ol>
                <p class="xlabel__foot">
                  <app-icon name="info" size="xs" />
                  <span>
                    Bulk exports run one at a time, in turn. You can close this window while yours waits or runs.
                    @if (job?.state === 'ready' && view() === 'choose') {
                      Starting this one removes your last one’s file, which you haven’t downloaded.
                    }
                  </span>
                </p>
              </aside>
            </div>
          } @else if ((view() === 'waiting' || view() === 'running' || view() === 'ready') && job) {
            <section class="job" aria-labelledby="job-h">
              <div class="job__strip">
                <h3 id="job-h">Bulk export · {{ label(job.format) }} · {{ job.chosenCount === null ? 'every system' : systemsText(job.chosenCount) }}</h3>
                <span>{{ view() === 'waiting' ? 'Asked for at' : 'Started' }} {{ time(job.startedAt) }}</span>
              </div>
              <div class="job__body">
                <div class="job__count">
                  @if (view() === 'waiting') {
                    <span class="job__n">{{ placeNumber() }}<small>{{ placeSuffix() }} in line</small></span>
                    <span class="job__now"><strong>Waiting</strong> {{ aheadText() }}</span>
                  } @else {
                    <span class="job__n" aria-hidden="true">{{ job.done }}<small> of {{ job.total }}</small></span>
                    @if (view() === 'ready') {
                      <span class="job__now"><strong>Finished</strong> at {{ time(job.finishedAt) }}, {{ took(job.startedAt, job.finishedAt) }}</span>
                    } @else if (job.current) {
                      <span class="job__now">Now: <strong>{{ job.current }}</strong></span>
                    } @else {
                      <span class="job__now">Listing the systems…</span>
                    }
                  }
                </div>
                @if (view() === 'waiting') {
                  <div class="wait">
                    <p class="job__now">{{ startsText() }} Exports run one at a time, in the order they were asked for.</p>
                    <ol class="queue" aria-label="The line of bulk exports">
                      @for (slot of line(); track $index) {
                        @if ($index > 0) {
                          <li aria-hidden="true"><app-icon class="queue__arrow" name="chevl" size="xs" /></li>
                        }
                        <li [class.is-running]="slot === 'running'" [class.is-yours]="slot === 'yours'">
                          <span class="queue__slot">
                            @if (slot === 'running') {
                              <span class="spin" aria-hidden="true"><i></i><i></i><i></i></span>
                            } @else if (slot === 'yours') {
                              <app-icon name="zip" size="xs" />
                            } @else if (slot !== 'waiting') {
                              <span aria-hidden="true">{{ slot }}</span>
                            }
                          </span>
                          {{ slot === 'running' ? 'Running' : slot === 'yours' ? 'Yours' : slot === 'waiting' ? 'Waiting' : 'More waiting' }}
                        </li>
                      }
                    </ol>
                  </div>
                }
                @if (ticks().length > 0) {
                  <div>
                    <div
                      class="jobmeter"
                      [class.is-done]="view() === 'ready'"
                      [class.is-waiting]="view() === 'waiting'"
                      role="progressbar"
                      aria-labelledby="job-h"
                      aria-valuemin="0"
                      [attr.aria-valuemax]="meterTotal()"
                      [attr.aria-valuenow]="view() === 'waiting' ? 0 : job.done"
                      [attr.aria-valuetext]="view() === 'waiting' ? 'Waiting, ' + placeNumber() + placeSuffix() + ' in line' : job.done + ' of ' + job.total + ' systems'"
                      [style.--ticks]="ticks().length"
                    >
                      @for (tick of ticks(); track $index) {
                        <i [class.on]="tick === 'on'" [class.now]="tick === 'now'"></i>
                      }
                    </div>
                    <div class="jobmeter__k" aria-hidden="true">
                      <span>{{ job.chosenCount !== null ? 'Your selection' : job.includeArchived ? 'Every system' : 'Active systems' }}</span><span>{{ meterTotal() }} in all</span>
                    </div>
                  </div>
                }
                @if (view() === 'ready') {
                  <ul class="zip" aria-label="In the .zip">
                    <li><span class="ftype ftype--sm" aria-hidden="true">{{ job.format }}</span><span class="mono">{{ job.systemFiles }} system {{ job.systemFiles === 1 ? 'file' : 'files' }}</span><small>{{ label(job.format) }}</small></li>
                    <li><span class="ftype ftype--sm" aria-hidden="true">json</span><span class="mono">vitals-export.json</span><small>{{ size(job.jsonBytes) }}</small></li>
                    <li><span class="ftype ftype--sm" aria-hidden="true">txt</span><span class="mono">README.txt</span><small>{{ size(job.readmeBytes) }}</small></li>
                  </ul>
                } @else {
                  <p class="job__note">
                    <app-icon name="info" size="xs" />
                    <span>{{ view() === 'waiting' ? 'You can close this window. Your export keeps its place in line, and the Systems list shows when it’s ready.' : 'You can close this window. The export keeps running, and the Systems list shows when it’s ready.' }}</span>
                  </p>
                }
              </div>
            </section>
          }
        </div>
        <div class="modal__foot">
          <span class="xfoot__status" role="status">
            @if (downloading()) {
              Downloading <span class="mono">{{ job?.fileName }}</span>
            }
          </span>
          <button class="btn" type="button" #closeButton (click)="close()">{{ view() === 'choose' ? 'Cancel' : 'Close' }}</button>
          @if (view() === 'choose' || view() === 'ready') {
            <button class="btn btn--primary" type="submit" #go [attr.aria-disabled]="starting() || downloading() ? 'true' : null">
              @if (starting() || downloading()) {
                <span class="spin" aria-hidden="true"><i></i><i></i><i></i></span><span>{{ starting() ? 'Starting…' : 'Downloading…' }}</span>
              } @else {
                <app-icon [name]="view() === 'ready' ? 'download' : 'zip'" /><span>{{ goText() }}</span>
              }
            </button>
          }
        </div>
      </form>
    </dialog>
  `,
})
export class BulkExportDialog {
  protected readonly bulk = inject(BulkExports);
  private readonly http = inject(HttpClient);
  private readonly toasts = inject(ToastService);
  private readonly now = inject(CLOCK);
  private readonly injector = inject(Injector);
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');
  private readonly closeButton = viewChild.required<ElementRef<HTMLButtonElement>>('closeButton');

  protected readonly formats = BULK_FORMATS;
  protected readonly listRows = LIST_ROWS;
  protected readonly format = signal<ExportFormat>('html');
  protected readonly archived = signal(false);
  protected readonly starting = signal(false);
  protected readonly downloading = signal(false);
  protected readonly problem = signal<{ title: string; detail: string } | null>(null);
  protected readonly register = signal<Register | null>(null);

  /** What the dialog was opened for: the selected systems, every system, or the person's own job. */
  protected readonly mode = signal<'chosen' | 'every' | 'job'>('every');
  protected readonly chosen = signal<readonly ChosenSystem[]>([]);

  /** Whether the dialog shows the person's job (once asked for, opened on it, or "Show its progress"). */
  protected readonly following = signal(false);

  private release: (() => void) | null = null;

  /**
   * What the dialog shows: the choices; "you already have one" over the choices; the person's job waiting, running or
   * ready; or, opened on a job that has since stopped or gone, only its notice.
   */
  protected readonly view = computed<'choose' | 'already' | 'waiting' | 'running' | 'ready' | 'ended'>(() => {
    const job = this.bulk.job();
    if (this.following() && job && (isActive(job) || job.state === 'ready')) {
      return job.state as 'waiting' | 'running' | 'ready';
    }

    if (!this.following() && this.mode() === 'chosen' && isActive(job)) {
      return 'already';
    }

    return this.mode() === 'job' ? 'ended' : 'choose';
  });

  protected readonly title = computed(() => {
    const job = this.bulk.job();
    const count = this.following() && job ? job.chosenCount : this.mode() === 'chosen' ? this.chosen().length : this.mode() === 'every' ? null : (job?.chosenCount ?? null);
    return count === null ? 'Export all systems' : `Export ${systems(count)}`;
  });

  protected readonly chosenFormat = computed(() => BULK_FORMATS.find((f) => f.value === this.format())!);
  protected readonly zipName = computed(() => `vitals-export-${isoDay(this.now())}.zip`);

  protected readonly archivedText = computed(() => {
    const register = this.register();
    if (!register) {
      return 'Marked “Archived” in their title blocks';
    }

    return register.archived === 0 ? 'No archived systems' : `${register.archived} archived: ${this.names(register)}`;
  });

  protected readonly goText = computed(() => {
    const job = this.bulk.job();
    if (this.view() === 'ready') {
      return 'Download .zip';
    }

    return this.following() && job?.state === 'failed' ? 'Start again' : this.following() && job?.state === 'removed' && job.removedBecause === 'expired' ? 'Start a new export' : 'Start export';
  });

  protected readonly alreadyText = computed(() => {
    const job = this.bulk.job();
    if (!job) {
      return '';
    }

    const which = job.chosenCount === null ? 'every system' : systems(job.chosenCount);
    const where = job.state === 'waiting' ? `is waiting, ${ordinal(job.placeInLine ?? 1)} in line` : `is at ${job.done} of ${job.total}`;
    const these = this.chosen().length === 1 ? 'this system' : `these ${systems(this.chosen().length)}`;
    return `Your export of ${which} ${where}. Each person has one bulk export at a time: export ${these} once it has finished.`;
  });

  /** The label's lines (the sample's renderBulkLabel). */
  protected readonly lines = computed<LabelLine[]>(() => (this.mode() === 'chosen' ? this.chosenLines() : this.everyLines()));

  protected readonly placeNumber = computed(() => this.bulk.job()?.placeInLine ?? 1);
  protected readonly placeSuffix = computed(() => ordinal(this.placeNumber()).slice(String(this.placeNumber()).length));

  protected readonly aheadText = computed(() => {
    const ahead = this.placeNumber() - 1;
    return ahead === 0 ? 'to start: it’s next' : ahead === 1 ? 'for the export ahead of yours' : `for ${ahead} exports ahead of yours`;
  });

  protected readonly startsText = computed(() => {
    const ahead = this.placeNumber() - 1;
    return ahead === 0 ? 'Yours starts in a moment.' : `Yours starts on its own when ${ahead === 1 ? 'that one has' : 'they’ve'} finished.`;
  });

  /** The line as the plate draws it: the running export, the waiting ones ahead (a few, then how many more), and yours. */
  protected readonly line = computed<string[]>(() => {
    const ahead = this.placeNumber() - 1;
    if (ahead === 0) {
      return ['yours'];
    }

    const waiting = ahead - 1;
    const shown = Array.from({ length: Math.min(waiting, LINE_SLOTS) }, () => 'waiting');
    return ['running', ...shown, ...(waiting > LINE_SLOTS ? [`+${waiting - LINE_SLOTS}`] : []), 'yours'];
  });

  /** How many systems the job holds: its total once it runs, the chosen count while it waits. */
  protected readonly meterTotal = computed(() => {
    const job = this.bulk.job();
    return job ? job.total || job.chosenCount || 0 : 0;
  });

  /** The plate's ticks: one a system (shared out when there are more than MAX_TICKS), lit as they are done. */
  protected readonly ticks = computed<('on' | 'now' | 'off')[]>(() => {
    const job = this.bulk.job();
    const total = this.meterTotal();
    if (!job || total === 0) {
      return [];
    }

    const count = Math.max(1, Math.min(total, MAX_TICKS));
    if (job.state === 'waiting') {
      return Array.from({ length: count }, () => 'off');
    }

    const done = job.state === 'ready' ? count : Math.floor((job.done * count) / total);
    return Array.from({ length: count }, (_, i) => (i < done ? 'on' : i === done && job.state === 'running' ? 'now' : 'off'));
  });

  constructor() {
    inject(DestroyRef).onDestroy(() => this.release?.());

    // While the dialog is open, a job that finishes or stops says so where the focus is: on its notice.
    let before = this.bulk.job();
    effect(() => {
      const job = this.bulk.job();
      if (this.release && this.following() && isActive(before) && job?.id === before!.id && (job.state === 'ready' || job.state === 'failed')) {
        this.focusNotice();
      }

      before = job;
    });
  }

  /**
   * Opens on a new bulk export: of the selected systems, or of every system (null; Administrators). An Administrator's
   * every-system dialog opens on their job when one waits, runs or is ready; a selection opens on its choices, and says
   * so when the person's own export is already under way.
   */
  async open(chosen: readonly ChosenSystem[] | null): Promise<void> {
    this.mode.set(chosen ? 'chosen' : 'every');
    this.chosen.set(chosen ?? []);
    this.following.set(chosen === null);
    await this.show(() => {
      if (chosen === null) {
        void this.readRegister();
      }
    });
  }

  /** Opens on the person's own job, from the Systems list's button. */
  async openJob(): Promise<void> {
    this.mode.set('job');
    this.chosen.set([]);
    this.following.set(true);
    await this.show(() => undefined);
  }

  /** "Show its progress": from "you already have one" to the person's own job. */
  protected showJob(): void {
    this.following.set(true);
    afterNextRender(() => this.closeButton().nativeElement.focus(), { injector: this.injector });
  }

  protected close(): void {
    this.dialog().nativeElement.close();
  }

  protected closed(): void {
    this.problem.set(null);
    this.release?.();
    this.release = null;
  }

  protected async submit(event: Event): Promise<void> {
    event.preventDefault();
    if (this.starting() || this.downloading()) {
      return;
    }

    if (this.view() === 'ready') {
      await this.download();
    } else if (this.view() === 'choose') {
      await this.start();
    }
  }

  private async show(more: () => void): Promise<void> {
    this.problem.set(null);
    this.format.set('html');
    this.archived.set(false);
    this.release?.();
    this.release = this.bulk.watch();
    this.dialog().nativeElement.showModal();
    let first: HTMLElement | null = null;
    afterNextRender(
      () => {
        first = this.defaultTarget;
        first?.focus();
      },
      { injector: this.injector },
    );
    more();
    try {
      await this.bulk.refresh();
    } catch (error) {
      this.problem.set({ title: 'Your last bulk export couldn’t be read.', detail: actionFailure(error, 'read bulk exports') });
    }

    // An Administrator's every-system dialog shows their job only while it is under way or its file waits.
    if (this.mode() === 'every') {
      const job = this.bulk.job();
      this.following.set(isActive(job) || job?.state === 'ready');
    }

    // The view may have changed with the newest job; the focus moves with it unless the person has moved it meanwhile.
    afterNextRender(
      () => {
        const active = document.activeElement;
        if (active === first || active === this.dialog().nativeElement || active === document.body) {
          this.defaultTarget?.focus();
        }
      },
      { injector: this.injector },
    );
  }

  private async start(): Promise<void> {
    this.problem.set(null);
    this.starting.set(true);
    try {
      const ids = this.mode() === 'chosen' ? this.chosen().map((s) => s.id) : null;
      const { active } = await this.bulk.start(this.format(), ids, this.archived());
      if (active && this.mode() === 'chosen') {
        this.following.set(false);
        this.focusNotice();
      } else {
        this.following.set(true);
        afterNextRender(() => this.closeButton().nativeElement.focus(), { injector: this.injector });
      }
    } catch (error) {
      this.problem.set({ title: 'The bulk export didn’t start.', detail: this.startFailure(error) });
      this.focusNotice();
    } finally {
      this.starting.set(false);
    }
  }

  private async download(): Promise<void> {
    const job = this.bulk.job();
    if (!job) {
      return;
    }

    this.problem.set(null);
    this.downloading.set(true);
    try {
      const fileName = await this.bulk.download(job);
      this.toasts.show(`Downloaded ${fileName}. The file is removed from the server.`);
      this.close();
    } catch (error) {
      if (error instanceof HttpErrorResponse && error.status === 404) {
        await this.bulk.refresh().catch(() => undefined);
      }

      this.problem.set({ title: 'The .zip wasn’t downloaded.', detail: actionFailure(error, 'download the bulk export') });
      this.focusNotice();
    } finally {
      this.downloading.set(false);
    }
  }

  /** Why a request was refused: a chosen system gone (the API's words), a full line, or as for any action. */
  private startFailure(error: unknown): string {
    const field = validationErrors(error)?.['systemIds']?.[0];
    if (field) {
      return field;
    }

    if (error instanceof HttpErrorResponse && error.status === 503) {
      return (error.error as ProblemDetails | null)?.title ?? 'Too many bulk exports are waiting. Try again in a few minutes.';
    }

    return actionFailure(error, 'start a bulk export');
  }

  protected systemsText(n: number): string {
    return systems(n);
  }

  protected label(format: string): string {
    return BULK_FORMATS.find((f) => f.value === format)?.label ?? format;
  }

  protected size(bytes: number | null | undefined): string {
    return fileSize(bytes ?? 0);
  }

  protected time(moment: string | null | undefined): string {
    return moment ? formatTime(new Date(moment)) : '';
  }

  protected at(moment: string | null | undefined): string {
    return moment ? when(moment) : '';
  }

  protected took(from: string, to: string | null | undefined): string {
    return to ? took(from, to) : '';
  }

  private chosenLines(): LabelLine[] {
    const ext = this.format();
    const chosen = this.chosen();
    const files = chosen.map((s) => `${exportStem(s.name, '').slice(0, -1)}.${ext}`);
    const archived = chosen.filter((s) => s.isArchived).map((s) => s.name);
    const lines: LabelLine[] = [
      {
        title: `${chosen.length} system ${chosen.length === 1 ? 'file' : 'files'}`,
        detail: `${files.length <= 3 ? andList(files) : `${files.slice(0, 2).join(', ')} and ${files.length - 2} more`}, each with its components and knowledge entries`,
        on: true,
      },
      { title: 'vitals-export.json', detail: `${chosen.length === 1 ? 'This system' : `These ${systems(chosen.length)}`} in the vitals.export/v1 envelope, ready to import later`, on: true },
      { title: 'README.txt', detail: 'The systems you selected, when it was made and by whom', on: true },
    ];
    if (archived.length > 0) {
      lines.push({ title: 'Archived systems', detail: `${andList(archived)}, marked “Archived” in ${archived.length === 1 ? 'its title block' : 'their title blocks'}`, on: true });
    }

    lines.push({ title: 'Attachments, sensitive fields', detail: 'Left out of bulk exports', on: false });
    return lines;
  }

  private everyLines(): LabelLine[] {
    const register = this.register();
    const ext = this.format();
    const archived = this.archived();
    const files = register ? register.active + (archived ? register.archived : 0) : null;
    const examples = register?.first.map((name) => `${exportStem(name, '').slice(0, -1)}.${ext}`) ?? [];
    const lines: LabelLine[] = [
      {
        title: files === null ? 'A file for each system' : `${files} system ${files === 1 ? 'file' : 'files'}`,
        detail: `${examples.length > 0 ? `${examples.join(', ')}${files !== null && files > examples.length ? ' and the rest' : ''}, ` : ''}each with its components and knowledge entries`,
        on: true,
      },
      { title: 'vitals-export.json', detail: 'Every record in the vitals.export/v1 envelope, ready to import later', on: true },
      { title: 'README.txt', detail: 'What’s inside, when it was made and by whom', on: true },
    ];
    if (register && register.archived > 0) {
      lines.push(archived ? { title: 'Archived systems', detail: `${this.names(register)}, marked “Archived” in ${register.archived === 1 ? 'its title block' : 'their title blocks'}`, on: true } : { title: 'Archived systems', detail: `Left out (${register.archived})`, on: false });
    }

    lines.push({ title: 'Attachments, sensitive fields', detail: 'Left out of bulk exports', on: false });
    return lines;
  }

  /** "PeopleTrack", "PeopleTrack and Grants Tracker", "A, B, C and 2 more". */
  private names(register: Register): string {
    const shown = register.archivedNames.slice(0, 3);
    const more = register.archived - shown.length;
    if (more > 0) {
      return `${shown.join(', ')} and ${more} more`;
    }

    return andList(shown);
  }

  /** How many systems there are, the first two names, and the archived ones, for the every-system label. */
  private async readRegister(): Promise<void> {
    try {
      const [active, archived] = await Promise.all([
        firstValueFrom(this.http.get<SystemListPage>(`${apiBase}/systems`, { params: { pageSize: 2 } })),
        firstValueFrom(this.http.get<SystemListPage>(`${apiBase}/systems`, { params: { archived: true, pageSize: 3 } })),
      ]);
      this.register.set({ active: active.total, first: active.items.map((s) => s.name), archived: archived.total, archivedNames: archived.items.map((s) => s.name) });
    } catch {
      // The label says less without the counts; the export itself doesn't need them.
      this.register.set(null);
    }
  }

  /** The running job's Close, the finished file's Download, "Show its progress", or the chosen format. */
  private get defaultTarget(): HTMLElement | null {
    const dialog = this.dialog().nativeElement;
    switch (this.view()) {
      case 'ready':
        return dialog.querySelector<HTMLElement>('button[type="submit"]');
      case 'already':
        return dialog.querySelector<HTMLElement>('.notice__act button');
      case 'choose':
        return dialog.querySelector<HTMLElement>('input[name="bfmt"]:checked');
      default:
        return this.closeButton().nativeElement;
    }
  }

  private focusNotice(): void {
    afterNextRender(() => this.dialog().nativeElement.querySelector<HTMLElement>('#bk-n')?.focus(), { injector: this.injector });
  }
}
