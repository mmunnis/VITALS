import { DOCUMENT } from '@angular/common';
import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, Injector, afterNextRender, computed, inject, input, output, signal, viewChild } from '@angular/core';
import { type FieldTree, FormField, form, maxLength, required, validateTree } from '@angular/forms/signals';
import type { KnowledgeEntry, RecordResponse } from '../api/types';
import { FieldErrorsView, messagesOf } from '../fields/editors/editor-base';
import { FieldEditor } from '../fields/field-editor';
import type { EditField } from '../fields/field-type';
import { formatMoment } from '../shared/dates';
import { Icon } from '../shared/icon';
import { actionFailure, conflictOf, validationErrors } from '../shared/problems';
import { UnsavedChanges, type UnsavedWork } from '../shared/unsaved-changes';
import { type PlacedError, placeErrors, standing } from './edit/error-paths';
import { type EntryText, KnowledgeService } from './knowledge.service';

/** The entry as the drawer edits it: rich text as HTML ('' when empty) and the tags as one line. */
interface EntryDraft {
  recordId: string;
  title: string;
  symptoms: string;
  cause: string;
  solution: string;
  tags: string;
}

const BLANK: EntryDraft = { recordId: '', title: '', symptoms: '', cause: '', solution: '', tags: '' };

/** The longest title the API accepts (ColumnLengths.Title). */
export const MAX_TITLE = 300;

/** Tags typed as one line: split at commas, trimmed, blanks and repeats dropped. */
export function tagsOf(line: string): string[] {
  const seen = new Set<string>();
  return line
    .split(',')
    .map((tag) => tag.trim())
    .filter((tag) => tag.length > 0 && !seen.has(tag.toLowerCase()) && seen.add(tag.toLowerCase()));
}

/** The three rich-text parts, as the field editors take them. */
const PARTS: Readonly<Record<'symptoms' | 'cause' | 'solution', EditField>> = {
  symptoms: { key: 'symptoms', label: 'Symptoms', type: 'richText', help: 'What people see, or what the logs say.' },
  cause: { key: 'cause', label: 'Cause', type: 'richText' },
  solution: { key: 'solution', label: 'Solution', type: 'richText', required: true, help: 'Steps someone can follow during an outage. Mark commands as code.' },
};

/**
 * "Add knowledge entry" and an entry's Edit (spec 2 section 3, "2c"; the drawer of the approved sample
 * direction-a-nameplate.html): title, symptoms, cause and solution (rich text, the same editor as the edit page), and
 * tags. Only the title and the solution are required. Added on a system, the entry can go on one of its components.
 * Each entry saves on its own, so it never conflicts with an open edit of its record; someone else's save of the same
 * entry is said, with their version a click away. Closing with typed text asks first, as leaving the page does.
 */
@Component({
  selector: 'app-knowledge-dialog',
  imports: [FieldEditor, FieldErrorsView, FormField, Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '(window:beforeunload)': 'beforeUnload($event)' },
  styles: `:host { display: contents; }`,
  template: `
    <dialog class="drawer" #dialog aria-labelledby="kb-title" aria-describedby="kb-lede" (cancel)="cancel($event)" (close)="closed()">
      <form novalidate (submit)="save($event)">
        <div class="modal__head">
          <h2 id="kb-title">{{ editing() ? 'Edit ' + editing()!.displayNumber : 'Add knowledge entry' }}</h2>
          <button class="btn btn--sm btn--icon btn--quiet" type="button" aria-label="Close" (click)="close()"><app-icon name="x" /></button>
        </div>
        <div class="modal__body">
          <p class="help" id="kb-lede">{{ where() }} · Only Title and Solution are required. You can fill in the rest later.</p>
          @if (problem(); as problem) {
            <div class="dlg-err" role="alert">
              <app-icon name="alert" />
              <span>
                {{ problem }}
                @if (theirs()) {
                  {{ ' ' }}<button class="linkbtn" type="button" (click)="loadTheirs()">Load their version</button>
                }
              </span>
            </div>
          }
          @if (asking()) {
            <div class="note note--info" role="alert">
              <app-icon name="alert" size="xs" />
              <p>
                Discard this entry? VITALS doesn’t keep drafts, so what you typed is lost.
                <button class="linkbtn" type="button" (click)="answer(true)">Discard</button> ·
                <button class="linkbtn" type="button" (click)="answer(false)">Keep writing</button>
              </p>
            </div>
          }
          <div class="field">
            <label class="flabel" for="kb-t">Title <span class="req" aria-hidden="true">*</span><span class="sr-only">(required)</span></label>
            <input class="input" id="kb-t" autocomplete="off" placeholder="What goes wrong, in a few words" [formField]="form.title" [attr.aria-invalid]="shown(form.title).length > 0 || null" [attr.aria-describedby]="shown(form.title).length > 0 ? 'kb-t-err' : null" />
            <app-field-errors for="kb-t-err" [errors]="shown(form.title)" />
          </div>
          @if (places().length > 1) {
            <div class="field">
              <label class="flabel" for="kb-c">Component</label>
              <span class="select select--block">
                <select id="kb-c" [formField]="form.recordId">
                  @for (place of places(); track place.id) {
                    <option [value]="place.id">{{ place.name }}</option>
                  }
                </select>
                <app-icon name="down" size="xs" />
              </span>
            </div>
          }
          @if (shownOnce()) {
            <app-field-editor [field]="parts.symptoms" [control]="part('symptoms')" />
            <app-field-editor [field]="parts.cause" [control]="part('cause')" />
            <app-field-editor [field]="parts.solution" [control]="part('solution')" [marks]="solutionMarks" />
          }
          <div class="field">
            <label class="flabel" for="kb-tags">Tags<small>Optional</small></label>
            <input class="input" id="kb-tags" autocomplete="off" placeholder="sftp, firewall" [formField]="form.tags" aria-describedby="kb-tags-help" />
            <p class="help" id="kb-tags-help">Separated by commas. People find entries by them.</p>
            <app-field-errors for="kb-tags-err" [errors]="tagErrors()" />
          </div>
        </div>
        <div class="modal__foot">
          @if (editing(); as entry) {
            <span class="help">Added {{ added(entry) }} by {{ entry.createdBy }}</span>
          }
          <button class="btn" type="button" (click)="close()">Cancel</button>
          <button class="btn btn--primary" type="submit" [attr.aria-disabled]="saving() || null">
            @if (saving()) {
              <span class="spin" aria-hidden="true"><i></i><i></i><i></i></span><span>Saving…</span>
            } @else {
              <app-icon [name]="editing() ? 'check' : 'plus'" /><span>{{ editing() ? 'Save entry' : 'Add knowledge entry' }}</span>
            }
          </button>
        </div>
      </form>
    </dialog>
  `,
})
export class KnowledgeDialog implements UnsavedWork {
  private readonly service = inject(KnowledgeService);
  private readonly unsaved = inject(UnsavedChanges);
  private readonly injector = inject(Injector);
  private readonly document = inject(DOCUMENT);
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');

  /** The page's record: a new entry goes on it, or on one of its components. */
  readonly record = input.required<RecordResponse>();

  /** The entry was saved: the page shows it. */
  readonly saved = output<KnowledgeEntry>();

  protected readonly parts = PARTS;
  protected readonly solutionMarks = { required: true, local: false, edited: false, todo: false };

  private readonly model = signal<EntryDraft>({ ...BLANK });
  private start: EntryDraft = { ...BLANK };
  private readonly placed = signal<readonly PlacedError[]>([]);

  protected readonly form = form(this.model, (draft) => {
    required(draft.title, { message: 'Enter a title.' });
    maxLength(draft.title, MAX_TITLE, { message: `Use at most ${MAX_TITLE} characters.` });
    validateTree(draft, ({ fieldTree }) => standing(fieldTree, this.placed()));
  });

  protected readonly editing = signal<KnowledgeEntry | null>(null);
  protected readonly saving = signal(false);
  protected readonly attempted = signal(false);
  protected readonly problem = signal<string | null>(null);
  protected readonly tagErrors = signal<readonly string[]>([]);
  /** Set after a 409 with a stamp: someone else saved this entry; their version can be loaded. */
  protected readonly theirs = signal(false);
  /** Closing (or leaving) with typed text asks first. */
  protected readonly asking = signal(false);
  /** The rich-text editors are made the first time the drawer opens, and kept. */
  protected readonly shownOnce = signal(false);
  private resolveAsk: ((leave: boolean) => void) | null = null;
  private unregister: (() => void) | null = null;

  /** Where a new entry can go: the record, and on a system each of its components. */
  protected readonly places = computed(() => {
    const record = this.record();
    if (this.editing() || record.kind !== 'system') {
      return [{ id: record.id, name: record.name }];
    }

    return [
      { id: record.id, name: 'Whole system' },
      ...record.components.flatMap((c) => [{ id: c.id, name: c.name }, ...c.children.map((child) => ({ id: child.id, name: `${c.name} › ${child.name}` }))]),
    ];
  });

  protected readonly where = computed(() => {
    const entry = this.editing();
    return entry ? entry.recordName : this.record().name;
  });

  constructor() {
    inject(DestroyRef).onDestroy(() => this.unregister?.());
  }

  /** Opens the drawer for a new entry, on the record (or one of its components, chosen in the drawer). */
  open(): void {
    this.fill(null, { ...BLANK, recordId: this.record().id });
  }

  /** Opens the drawer on an entry, to edit it. */
  edit(entry: KnowledgeEntry): void {
    this.fill(entry, draftOf(entry));
  }

  /** Whether the drawer was last opened on an existing entry (the page says "Saved" rather than "Added"). */
  get wasEditing(): boolean {
    return this.editing() !== null;
  }

  hasUnsavedChanges(): boolean {
    return this.dialog().nativeElement.open && JSON.stringify(this.model()) !== JSON.stringify(this.start);
  }

  confirmLeave(): Promise<boolean> {
    return this.ask();
  }

  protected part(key: 'symptoms' | 'cause' | 'solution'): FieldTree<unknown> {
    return this.form[key] as unknown as FieldTree<unknown>;
  }

  /** The messages on a part: after a first try at saving (the API's at once). */
  protected shown(node: FieldTree<string>): string[] {
    return this.attempted() ? messagesOf(node as unknown as FieldTree<unknown>) : [];
  }

  protected added(entry: KnowledgeEntry): string {
    return formatMoment(entry.createdAt);
  }

  /** Close, Cancel and Escape: with typed text, ask first. */
  protected async close(): Promise<void> {
    if (!this.hasUnsavedChanges() || (await this.ask())) {
      this.dialog().nativeElement.close();
    }
  }

  protected cancel(event: Event): void {
    event.preventDefault();
    void this.close();
  }

  protected closed(): void {
    this.saving.set(false);
    this.asking.set(false);
    this.unregister?.();
    this.unregister = null;
  }

  protected answer(leave: boolean): void {
    const resolve = this.resolveAsk;
    this.resolveAsk = null;
    this.asking.set(false);
    resolve?.(leave);
    if (!leave) {
      this.document.getElementById('kb-t')?.focus();
    }
  }

  protected beforeUnload(event: BeforeUnloadEvent): void {
    if (this.hasUnsavedChanges()) {
      event.preventDefault();
    }
  }

  protected async save(event: Event): Promise<void> {
    event.preventDefault();
    if (this.saving()) {
      return;
    }

    this.attempted.set(true);
    // The solution's editor shows its messages at once, so its "required" is said only after a try at saving.
    this.placed.set(this.model().solution.trim() === '' ? placeErrors(this.form, { solution: ['Enter a solution.'] }) : []);
    this.problem.set(null);
    this.tagErrors.set([]);
    if (this.form().invalid()) {
      this.form().errorSummary()[0]?.fieldTree().focusBoundControl();
      return;
    }

    const draft = this.model();
    const text: EntryText = {
      title: draft.title.trim(),
      symptoms: draft.symptoms || null,
      cause: draft.cause || null,
      solution: draft.solution,
      tags: tagsOf(draft.tags),
    };
    this.saving.set(true);
    try {
      const editing = this.editing();
      const saved = editing ? await this.service.update(editing.id, text, editing.concurrencyStamp) : await this.service.add(draft.recordId, text);
      this.start = this.model();
      this.dialog().nativeElement.close();
      this.saved.emit(saved);
    } catch (error) {
      this.refused(error);
    } finally {
      this.saving.set(false);
    }
  }

  /** After someone else's save: their version replaces what was typed (the person chose so). */
  protected async loadTheirs(): Promise<void> {
    const editing = this.editing();
    if (!editing) {
      return;
    }

    try {
      const current = await this.service.get(editing.id);
      this.fill(current, draftOf(current));
    } catch (error) {
      this.problem.set(actionFailure(error, 'read knowledge entries'));
    }
  }

  private refused(error: unknown): void {
    const problems = validationErrors(error);
    const conflict = conflictOf(error);
    if (problems) {
      const placed = placeErrors(this.form, Object.fromEntries(Object.entries(problems).filter(([key]) => !key.startsWith('tags'))));
      this.placed.set(placed.filter((p) => p.trail.length > 0));
      const tags = Object.entries(problems).filter(([key]) => key.startsWith('tags')).flatMap(([, messages]) => messages);
      this.tagErrors.set(tags);
      const rest = placed.filter((p) => p.trail.length === 0).map((p) => p.message);
      this.problem.set(rest.length > 0 ? rest.join(' ') : null);
      this.form().errorSummary()[0]?.fieldTree().focusBoundControl();
    } else if (conflict?.stamp) {
      this.theirs.set(true);
      this.problem.set('Someone else saved this entry while you were writing. What you typed is still here: copy what you need, then load their version and add it again.');
    } else if (conflict) {
      this.problem.set(conflict.title);
    } else {
      this.problem.set(actionFailure(error, this.editing() ? 'edit knowledge entries' : 'add knowledge entries'));
    }
  }

  private fill(entry: KnowledgeEntry | null, draft: EntryDraft): void {
    this.editing.set(entry);
    this.model.set(draft);
    this.start = { ...draft };
    this.placed.set([]);
    this.attempted.set(false);
    this.problem.set(null);
    this.tagErrors.set([]);
    this.theirs.set(false);
    this.asking.set(false);
    this.shownOnce.set(true);
    const dialog = this.dialog().nativeElement;
    if (!dialog.open) {
      dialog.showModal();
    }

    this.unregister?.();
    this.unregister = this.unsaved.register(this);
    afterNextRender(() => this.document.getElementById('kb-t')?.focus(), { injector: this.injector });
  }

  private ask(): Promise<boolean> {
    this.resolveAsk?.(false);
    this.asking.set(true);
    afterNextRender(() => this.dialog().nativeElement.querySelector<HTMLButtonElement>('.note .linkbtn:last-child')?.focus(), { injector: this.injector });
    return new Promise((resolve) => (this.resolveAsk = resolve));
  }
}

function draftOf(entry: KnowledgeEntry): EntryDraft {
  return { recordId: entry.recordId, title: entry.title, symptoms: entry.symptoms ?? '', cause: entry.cause ?? '', solution: entry.solution, tags: entry.tags.join(', ') };
}
