import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, Injector, afterNextRender, computed, inject, input, signal, viewChild } from '@angular/core';
import type { Subscription } from 'rxjs';
import type { Attachment, KnowledgeEntry, LayoutField, RecordLink, RecordResponse } from '../api/types';
import { fileSize } from '../fields/types/attachment';
import { asArray } from '../fields/values';
import { CLOCK, isoDay } from '../shared/dates';
import { Icon } from '../shared/icon';
import { actionFailure } from '../shared/problems';
import { ExportThemes } from '../settings/export-theme.service';
import { ToastService } from '../shared/toast.service';
import { Downloads, type ExportFormat, ExportService, exportStem } from './export.service';
import { type ShownSection, listOf } from './record-layout';

/** A format as the dialog offers it (the sample's format plates). */
interface FormatChoice {
  readonly value: ExportFormat;
  readonly label: string;
  readonly good: string;
  readonly what: string;
}

/** One line of the label: what goes in the file, in the order it goes in. */
interface LabelLine {
  readonly title: string;
  readonly detail: string;
  readonly on: boolean;
  readonly sensitive?: boolean;
  /** The detail is data (a schema id): set in the monospaced font. */
  readonly mono?: boolean;
}

type Part = 'components' | 'knowledge' | 'attachments' | 'sensitive';

type Phase = 'choose' | 'preparing' | 'done' | 'failed';

export const FORMATS: readonly FormatChoice[] = [
  { value: 'html', label: 'HTML', good: 'Good for reading in any browser, offline, and printing.', what: 'One file, readable offline and printable' },
  { value: 'pdf', label: 'PDF', good: 'Good for printing, binders and change tickets.', what: 'Letter pages, with page numbers' },
  { value: 'docx', label: 'Word', good: 'Good for handover documents people will edit.', what: 'Word headings, so the navigation pane works' },
  { value: 'md', label: 'Markdown', good: 'Good for a wiki or a Git repository.', what: 'Plain text with headings' },
  { value: 'json', label: 'JSON', good: 'Good for scripts, and for importing later.', what: 'The record as stored, schema vitals.export/v1' },
];

/** The image types PDF and Word show in place; HTML and Markdown show every image a browser shows inline. */
const PLACED: Partial<Record<ExportFormat, readonly string[]>> = {
  pdf: ['image/png', 'image/jpeg'],
  docx: ['image/png', 'image/jpeg', 'image/gif'],
};

/** A field that holds secrets or certificates: what "Sensitive fields" adds (metadata only). */
export function isSensitiveField(field: Pick<LayoutField, 'type' | 'settings'>): boolean {
  return field.type === 'secret' || field.type === 'certificate' || listOf(field, 'secret') || listOf(field, 'certificate');
}

/** "1 certificate and 2 secrets", "3 secrets", or null. */
function sensitiveCount(certificates: number, secrets: number): string | null {
  const parts = [
    certificates > 0 ? `${certificates} ${certificates === 1 ? 'certificate' : 'certificates'}` : null,
    secrets > 0 ? `${secrets} ${secrets === 1 ? 'secret' : 'secrets'}` : null,
  ].filter((part): part is string => part !== null);
  return parts.length === 0 ? null : parts.join(' and ');
}

function count(n: number, one: string, many: string): string {
  return `${n} ${n === 1 ? one : many}`;
}

/**
 * Export (sub-project 3 spec 3a; the approved sample export-dialog.html), on a system's or a component's page, for
 * everyone who can read it. The person picks a format and what to include; the label beside the choices says what the
 * file will hold, in the order it will hold it, and under what name. Sensitive fields show the sample's notice. The file
 * is made by the API from the record as it is now and downloaded as a blob; a slow export can be stopped. After a
 * download the dialog stays open with "Download again"; a failure offers "Try again". Escape and the backdrop don't
 * close it while a file is being made.
 */
@Component({
  selector: 'app-export-dialog',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @let r = record();
    <dialog class="modal modal--lg xdlg" #dialog aria-labelledby="xd-title" (cancel)="refuseWhileBusy($event)" (close)="closed()">
      <form novalidate (submit)="submit($event)">
        <div class="modal__head">
          <h2 id="xd-title">Export {{ r.name }}</h2>
          <button class="btn btn--icon btn--quiet" type="button" [attr.aria-label]="busy() ? 'Stop' : 'Close'" (click)="cancel()"><app-icon name="x" /></button>
        </div>
        <div class="modal__body">
          <div class="notices">
            @if (phase() === 'done' && done(); as file) {
              <section class="notice notice--sm notice--go" aria-labelledby="xn-h">
                <div class="notice__k"><app-icon name="check" /><span class="notice__small">Done</span></div>
                <div class="notice__txt">
                  <h3 id="xn-h" tabindex="-1">Downloaded {{ file.fileName }} · {{ file.size }}</h3>
                  <p>Your browser saved it, usually in Downloads. The export is in the audit log{{ file.sensitive ? ', marked as including sensitive fields.' : '.' }} Change the format or options to make another.</p>
                </div>
              </section>
            }
            @if (phase() === 'failed') {
              <section class="notice notice--sm notice--err" aria-labelledby="xn-h">
                <div class="notice__k"><app-icon name="alert" /><span class="notice__small">Failed</span></div>
                <div class="notice__txt">
                  <h3 id="xn-h" tabindex="-1">The {{ chosen().label }} file couldn’t be made.</h3>
                  <p>{{ failure() }}</p>
                </div>
                <div class="notice__act"><button class="btn btn--sm" type="button" (click)="start()"><app-icon name="retry" size="xs" />Try again</button></div>
              </section>
            }
          </div>
          <div class="xgrid">
            <fieldset class="plain xopts" [disabled]="busy()">
              <fieldset class="fmtpick">
                <legend class="flabel">Format</legend>
                @for (f of formats(); track f.value) {
                  <label class="fcard">
                    <input type="radio" name="xfmt" [value]="f.value" [checked]="format() === f.value" (change)="choose(f.value)" />
                    <span class="ftype" aria-hidden="true">{{ f.value }}</span>
                    <span class="fcard__name">{{ f.label }} <span class="fcard__ext">.{{ f.value }}</span></span>
                    <span class="fcard__good">{{ f.good }}</span>
                    <span class="fcard__lamp" aria-hidden="true"></span>
                  </label>
                }
              </fieldset>

              <fieldset class="inclpick">
                <legend class="flabel">Include</legend>
                @if (isSystem()) {
                  <div class="incl">
                    <button class="switch" type="button" role="switch" [attr.aria-checked]="components()" aria-labelledby="inc-comp" aria-describedby="inc-comp-d" (click)="toggle('components')"><span class="switch__track" aria-hidden="true"></span></button>
                    <span class="incl__name" id="inc-comp">Components</span>
                    <span class="incl__sub" id="inc-comp-d">{{ componentsText() }}</span>
                  </div>
                }
                <div class="incl">
                  <button class="switch" type="button" role="switch" [attr.aria-checked]="knowledge()" aria-labelledby="inc-kb" aria-describedby="inc-kb-d" (click)="toggle('knowledge')"><span class="switch__track" aria-hidden="true"></span></button>
                  <span class="incl__name" id="inc-kb">Knowledge entries</span>
                  <span class="incl__sub" id="inc-kb-d">{{ knowledgeText() }}</span>
                </div>
                <div class="incl">
                  <button class="switch" type="button" role="switch" [attr.aria-checked]="attachments()" aria-labelledby="inc-att" aria-describedby="inc-att-d" (click)="toggle('attachments')"><span class="switch__track" aria-hidden="true"></span></button>
                  <span class="incl__name" id="inc-att">Attachments</span>
                  <span class="incl__sub" id="inc-att-d">{{ attachmentsText() }}</span>
                </div>
                <div class="incl">
                  <button class="switch" type="button" role="switch" [attr.aria-checked]="sensitive()" aria-labelledby="inc-sens" aria-describedby="inc-sens-d" (click)="toggle('sensitive')"><span class="switch__track" aria-hidden="true"></span></button>
                  <span class="incl__name" id="inc-sens">Sensitive fields <app-icon name="lock" size="xs" /></span>
                  <span class="incl__sub" id="inc-sens-d">{{ sensitiveText() }}</span>
                </div>
              </fieldset>

              @if (sensitive()) {
                <section class="notice notice--sens notice--sm" #sensNotice aria-labelledby="sens-h">
                  <div class="notice__k"><app-icon name="lock" /><span class="notice__small">Sensitive</span></div>
                  <div class="notice__txt">
                    <h3 id="sens-h">Contains sensitive fields: secrets and certificates, metadata only.</h3>
                    <p>Names, vault locations, owners and expiry dates go in; a secret’s value never does. The file says so at the top{{ format() === 'pdf' ? ' and on every page' : '' }}, and the audit log records it.</p>
                  </div>
                </section>
              }
            </fieldset>

            <aside class="xlabel" aria-labelledby="xl-h">
              <div class="xlabel__strip"><h3 id="xl-h">In the file</h3><span>{{ chosen().label }}</span></div>
              <div class="xlabel__file">
                <span class="ftype ftype--img" aria-hidden="true">{{ extension() }}</span>
                <span class="xlabel__name">{{ fileName() }}</span>
                <span class="xlabel__what">{{ zipped() ? stem() + '.md and an attachments folder' : chosen().what }}</span>
              </div>
              <ol class="xlines">
                @for (line of lines(); track line.title) {
                  <li class="xline" [class.is-off]="!line.on" [class.is-sens]="line.sensitive" [class.is-new]="line.sensitive && justSensitive()">
                    <span class="xline__lamp" aria-hidden="true"></span>
                    <span class="xline__t">{{ line.title }}@if (!line.on) {<span class="sr-only">, left out</span>}</span>
                    <span class="xline__d" [class.mono]="line.mono">{{ line.detail }}</span>
                  </li>
                }
              </ol>
              <p class="xlabel__foot"><app-icon name="history" size="xs" /><span>Made from the record as it is now and logged in the audit log. VITALS keeps no copy.</span></p>
            </aside>
          </div>
        </div>
        <div class="modal__foot">
          <span class="xfoot__status" role="status">
            @if (busy()) {
              Making <span class="mono">{{ fileName() }}</span>
            }
          </span>
          <button class="btn" type="button" [class.btn--primary]="phase() === 'done'" (click)="cancel()">{{ cancelText() }}</button>
          <button class="btn" type="submit" #go [class.btn--primary]="phase() !== 'done'" [attr.aria-disabled]="busy()">
            @if (busy()) {
              <span class="spin" aria-hidden="true"><i></i><i></i><i></i></span><span>Preparing…</span>
            } @else {
              <app-icon name="download" /><span>{{ phase() === 'done' ? 'Download again' : 'Download ' + chosen().label }}</span>
            }
          </button>
        </div>
      </form>
    </dialog>
  `,
})
export class ExportDialog {
  private readonly exports = inject(ExportService);
  private readonly themes = inject(ExportThemes);
  private readonly downloads = inject(Downloads);
  private readonly toasts = inject(ToastService);
  private readonly now = inject(CLOCK);
  private readonly injector = inject(Injector);
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');
  private readonly sensNotice = viewChild<ElementRef<HTMLElement>>('sensNotice');
  private readonly go = viewChild.required<ElementRef<HTMLButtonElement>>('go');

  /** The record on the page, its system for a component, and what the page shows of it. */
  readonly record = input.required<RecordResponse>();
  readonly system = input<RecordResponse | null | undefined>(null);
  readonly sections = input<readonly ShownSection[]>([]);
  readonly entries = input<readonly KnowledgeEntry[]>([]);
  readonly links = input<readonly RecordLink[]>([]);
  readonly files = input<readonly Attachment[]>([]);

  /** The paper exports are made on (the export theme's), for the PDF plate: Letter until the theme is read. */
  protected readonly paper = computed(() => (this.themes.current()?.paper === 'a4' ? 'A4' : 'Letter'));
  protected readonly formats = computed(() => FORMATS.map((f) => (f.value === 'pdf' ? { ...f, what: `${this.paper()} pages, with page numbers` } : f)));
  protected readonly format = signal<ExportFormat>('html');
  protected readonly components = signal(true);
  protected readonly knowledge = signal(true);
  protected readonly attachments = signal(true);
  protected readonly sensitive = signal(false);
  protected readonly justSensitive = signal(false);
  protected readonly phase = signal<Phase>('choose');
  protected readonly done = signal<{ fileName: string; size: string; sensitive: boolean } | null>(null);
  protected readonly failure = signal('');

  private running: Subscription | null = null;

  constructor() {
    inject(DestroyRef).onDestroy(() => this.running?.unsubscribe());
  }

  protected readonly busy = computed(() => this.phase() === 'preparing');
  protected readonly isSystem = computed(() => this.record().kind === 'system');
  protected readonly chosen = computed(() => this.formats().find((f) => f.value === this.format())!);

  /** Markdown with attachments is a zip of the .md and an attachments folder. */
  protected readonly zipped = computed(() => this.format() === 'md' && this.attachments() && this.files().length > 0);
  protected readonly extension = computed(() => (this.zipped() ? 'zip' : this.format()));
  protected readonly stem = computed(() => exportStem(this.record().name, isoDay(this.now())));
  protected readonly fileName = computed(() => `${this.stem()}.${this.extension()}`);

  protected readonly cancelText = computed(() => ({ choose: 'Cancel', preparing: 'Stop', done: 'Close', failed: 'Cancel' })[this.phase()]);

  private readonly componentNames = computed(() => {
    const names: string[] = [];
    const walk = (nodes: RecordResponse['components']) => nodes.forEach((n) => (names.push(n.name), walk(n.children)));
    walk(this.record().components);
    return names;
  });

  /** The images the chosen format shows in place (the API's ExportImages.ShowsInPlace); the rest are listed by name. */
  private readonly images = computed(() => {
    const types = PLACED[this.format()];
    return this.files().filter((f) => f.inline && (!types || types.includes(f.contentType))).length;
  });

  /** The certificates and secrets an export would add: the record's own, and those of its components that the page knows of. */
  private readonly sensitiveCounts = computed(() => {
    const record = this.record();
    let certificates = 0;
    let secrets = 0;
    for (const field of record.layout.flatMap((s) => s.fields)) {
      const items = field.type === 'list' ? asArray(record.values[field.key]).length : record.values[field.key] ? 1 : 0;
      if (field.type === 'certificate' || listOf(field, 'certificate')) {
        certificates += items;
      } else if (field.type === 'secret' || listOf(field, 'secret')) {
        secrets += items;
      }
    }

    for (const item of record.expiring.filter((e) => e.recordId !== record.id)) {
      if (item.kind === 'certificate') {
        certificates++;
      } else if (item.kind === 'secret') {
        secrets++;
      }
    }

    return { certificates, secrets };
  });

  protected readonly componentsText = computed(() => {
    const n = this.componentNames().length;
    return n === 0 ? 'No components yet' : `${count(n, 'component', 'components')}, each with its own fields`;
  });

  protected readonly knowledgeText = computed(() => {
    const n = this.entries().length;
    return n === 0 ? 'No knowledge entries yet' : `${count(n, 'entry', 'entries')}, newest first${this.isSystem() ? ', including those on its components' : ''}`;
  });

  protected readonly attachmentsText = computed(() => {
    const total = this.files().length;
    const images = this.images();
    const others = total - images;
    if (total === 0) {
      return 'No attachments';
    }

    const where = { pdf: 'on the page', docx: 'in the document' }[this.format() as 'pdf' | 'docx'] ?? 'inside the file';
    switch (this.format()) {
      case 'md':
        return `${total === 1 ? 'The file' : `All ${total} files`} in an attachments folder, in a .zip with the .md`;
      case 'json':
        return `Name, type, size and SHA-256 of ${total === 1 ? 'the file' : `all ${total} files`}; no file contents`;
      default:
        return [
          images > 0 ? `${images === 1 ? 'The image' : `${images} images`} ${where}` : null,
          others > 0 ? `${images > 0 ? count(others, 'other file', 'other files') : count(others, 'file', 'files')} listed by name` : null,
        ]
          .filter(Boolean)
          .join('; ');
    }
  });

  protected readonly sensitiveText = computed(() => {
    const { certificates, secrets } = this.sensitiveCounts();
    const what = sensitiveCount(certificates, secrets);
    return what ? `${what}: names, locations, owners and dates` : 'No certificates or secrets';
  });

  /** The label's lines (the sample's renderLabel): what the file holds, in its order, and what is left out. */
  protected readonly lines = computed<LabelLine[]>(() => {
    const record = this.record();
    const json = this.format() === 'json';
    const lines: LabelLine[] = [];
    const sensitive = this.sensitive();
    const hasSensitive = this.sensitiveCounts().certificates + this.sensitiveCounts().secrets > 0;
    if (json) {
      lines.push({ title: 'Envelope', detail: 'vitals.export/v1: when, by whom, and these options', on: true });
      if (sensitive) {
        lines.push({ title: 'Sensitive fields', detail: '"containsSensitive": true; metadata only, never a value', on: true, sensitive: true, mono: true });
      }

      lines.push({ title: 'The record', detail: 'Every field as stored, with its template version', on: true });
    } else {
      const classCode = record.kind === 'system' ? record.classCode : this.system()?.classCode;
      const pinned = record.layout.flatMap((s) => s.fields).filter((f) => f.pinned && record.values[f.key] != null).map((f) => f.label);
      lines.push({ title: 'Title block', detail: [classCode ? `Class ${classCode}` : 'Class', 'type, owner, review dates', ...pinned].join(', '), on: true });
      if (sensitive) {
        const notice = { md: 'A quoted notice at the top', pdf: 'At the top, and in the header of every page', docx: 'At the top of the document' }[this.format() as 'md' | 'pdf' | 'docx'] ?? 'At the top of the file';
        lines.push({ title: 'Sensitive notice', detail: notice, on: true, sensitive: true });
      }

      const sections = this.sections().filter((s) => sensitive || !s.groups.every((g) => (g.kind === 'grid' ? g.fields : [g.field]).every((f) => isSensitiveField(f.field))));
      if (sections.length > 0) {
        lines.push({ title: `${count(sections.length, 'section', 'sections')}, in template order`, detail: sections.map((s) => s.title).join(', '), on: true });
      }
    }

    if (this.isSystem()) {
      const names = this.componentNames();
      lines.push(this.components() ? { title: `Components · ${names.length}`, detail: names.join(', ') || 'None yet', on: true } : { title: 'Components', detail: 'Left out', on: false });
    }

    const entries = this.entries();
    lines.push(
      this.knowledge()
        ? { title: `Knowledge entries · ${entries.length}`, detail: entries.length === 0 ? 'None yet' : entries.length === 1 ? entries[0]!.displayNumber : `${entries[0]!.displayNumber} to ${entries.at(-1)!.displayNumber}, newest first`, on: true }
        : { title: 'Knowledge entries', detail: 'Left out', on: false },
    );
    const links = this.links();
    if (links.length > 0) {
      lines.push({ title: `Links · ${links.length}`, detail: links.map((l) => l.otherRecordName).join(', '), on: true });
    }

    const files = this.files();
    const images = this.images();
    const placed = (where: string) => [images > 0 ? `${count(images, 'image', 'images')} ${where}` : null, files.length - images > 0 ? `${count(files.length - images, 'file', 'files')} listed by name` : null].filter(Boolean).join(' · ');
    const attachmentLine = {
      html: placed('inside the file'),
      pdf: placed('on the page'),
      docx: placed('in the document'),
      md: `${count(files.length, 'file', 'files')} in attachments/${images > 0 ? `; ${images === 1 ? 'the image' : 'images'} linked in place` : ''}`,
      json: `${count(files.length, 'file', 'files')} as name, size and SHA-256`,
    }[this.format()];
    lines.push(this.attachments() ? { title: `Attachments · ${files.length}`, detail: files.length === 0 ? 'None yet' : attachmentLine, on: true } : { title: 'Attachments', detail: 'Left out', on: false });
    if (!sensitive && hasSensitive) {
      lines.push({ title: 'Certificates and secrets', detail: json ? 'Left out' : 'Left out; the file says so', on: false });
    }

    if (!json) {
      lines.push({ title: 'Export record', detail: 'Date, your name and these options', on: true });
    }

    return lines;
  });

  /** Opens with the sample's defaults: HTML, everything but sensitive fields, the chosen format focused. */
  open(): void {
    this.running?.unsubscribe();
    this.running = null;
    this.format.set('html');
    this.components.set(true);
    this.knowledge.set(true);
    this.attachments.set(true);
    this.sensitive.set(false);
    this.justSensitive.set(false);
    this.phase.set('choose');
    this.done.set(null);
    this.dialog().nativeElement.showModal();
    // The theme's paper, for the PDF plate; until it is read (or if it can't be) the plate says Letter, the default.
    this.themes.ensure().catch(() => undefined);
    // Once the view shows the defaults, so the radio that has the focus is HTML's.
    afterNextRender(() => this.dialog().nativeElement.querySelector<HTMLInputElement>('input[name="xfmt"]:checked')?.focus(), { injector: this.injector });
  }

  protected choose(format: ExportFormat): void {
    this.format.set(format);
    this.settle();
  }

  protected toggle(part: Part): void {
    const target = { components: this.components, knowledge: this.knowledge, attachments: this.attachments, sensitive: this.sensitive }[part];
    target.update((on) => !on);
    this.justSensitive.set(part === 'sensitive' && this.sensitive());
    this.settle();
    if (part === 'sensitive' && this.sensitive()) {
      afterNextRender(() => this.sensNotice()?.nativeElement.scrollIntoView?.({ block: 'nearest' }), { injector: this.injector });
    }
  }

  /** A change of format or options starts afresh: the last download's or failure's notice goes. */
  private settle(): void {
    if (!this.busy()) {
      this.phase.set('choose');
    }
  }

  protected submit(event: Event): void {
    event.preventDefault();
    if (!this.busy()) {
      this.start();
    }
  }

  protected start(): void {
    const record = this.record();
    const sensitive = this.sensitive();
    this.phase.set('preparing');
    // "Try again" leaves with its notice: the focus goes to the button that now reads "Preparing…".
    this.focusGo();
    this.running = this.exports
      .export(
        record.id,
        {
          format: this.format(),
          includeComponents: this.isSystem() && this.components(),
          includeKnowledge: this.knowledge(),
          includeAttachments: this.attachments(),
          includeSensitive: sensitive,
        },
        this.fileName(),
      )
      .subscribe({
        next: (file) => {
          this.running = null;
          this.downloads.save(file);
          this.done.set({ fileName: file.fileName, size: fileSize(file.blob.size), sensitive });
          this.phase.set('done');
          this.focusNotice();
        },
        error: (error: unknown) => {
          this.running = null;
          this.failure.set(
            error instanceof HttpErrorResponse && error.status >= 500
              ? 'Something went wrong while building it, and nothing was downloaded. The error is logged for an Administrator. Try again; if it fails again, try another format.'
              : actionFailure(error, 'export this record'),
          );
          this.phase.set('failed');
          this.focusNotice();
        },
      });
  }

  /**
   * Cancel (and the Close button) closes; while a file is being made it is Stop, which stops the request, says nothing
   * was downloaded and gives the focus to Download.
   */
  protected cancel(): void {
    if (this.busy()) {
      this.stop();
      this.focusGo();
      return;
    }

    this.dialog().nativeElement.close();
  }

  private stop(): void {
    this.running?.unsubscribe();
    this.running = null;
    this.phase.set('choose');
    this.toasts.show('Stopped. Nothing was downloaded.');
  }

  /** Escape doesn't close the dialog while a file is being made: Stop does that (a browser may still close it, see closed()). */
  protected refuseWhileBusy(event: Event): void {
    if (this.busy()) {
      event.preventDefault();
    }
  }

  /** Closed while a file was being made (a browser lets a second Escape through): the export stops, and says so. */
  protected closed(): void {
    if (this.busy()) {
      this.stop();
    }

    this.phase.set('choose');
  }

  private focusGo(): void {
    afterNextRender(() => this.go().nativeElement.focus(), { injector: this.injector });
  }

  private focusNotice(): void {
    afterNextRender(() => this.dialog().nativeElement.querySelector<HTMLElement>('#xn-h')?.focus(), { injector: this.injector });
  }
}
