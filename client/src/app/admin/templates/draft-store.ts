import { HttpErrorResponse } from '@angular/common/http';
import { DestroyRef, Injectable, computed, inject, signal } from '@angular/core';
import type { TemplateEditor, TemplateSummary } from '../../api/types';
import { conflictOf, loadFailure } from '../../shared/problems';
import { type DraftModel, type PlacedProblem, placeProblems, toDefinition, toModel } from './draft-model';
import { TemplatesApi } from './templates-api';

/** How long the draft waits after a change before it saves itself. */
export const SAVE_DELAY_MS = 800;

/**
 * Where the draft stands: `none` (no draft: the published version, read-only until "Edit template"), `saved`, `pending`
 * (changed, saving in a moment), `saving`, `failed` (the save didn't go through; it tries again at the next change or
 * with Try again), `conflict` (someone else saved the draft since it was read: nothing was saved), `gone` (it was
 * published or discarded meanwhile).
 */
export type DraftState = 'none' | 'saved' | 'pending' | 'saving' | 'failed' | 'conflict' | 'gone';

/**
 * A template's draft on its editor page (the admin screens spec 4.4): it reads the editor's state, holds the draft as it
 * is edited, and saves it a moment after each change, with the stamp it read, so two Administrators can't overwrite
 * each other's draft without knowing. Its problems come back with each save, placed on the sections and fields they are
 * about. A save refused because someone else saved first keeps the changes here and says so; reloading takes theirs.
 */
@Injectable()
export class DraftStore {
  private readonly api = inject(TemplatesApi);

  /** The editor's state as last read or saved. */
  readonly editor = signal<TemplateEditor | null>(null);
  /** The draft as edited now (the published version's when there is no draft). */
  readonly model = signal<DraftModel>({ sections: [] });
  readonly state = signal<DraftState>('none');
  readonly problems = signal<readonly PlacedProblem[]>([]);
  /** Why the last save failed (`failed`), or what the conflict said. */
  readonly failure = signal<string | null>(null);
  /** The draft as someone else left it, after a conflict: what Reload shows. */
  readonly theirs = signal<TemplateEditor | null>(null);

  readonly hasDraft = computed(() => this.editor()?.draft !== null && this.editor() !== null);
  /** Changes are allowed: a draft, not archived, nothing in the way. */
  readonly editable = computed(() => this.hasDraft() && !this.editor()!.template.isArchived && this.state() !== 'gone');

  private timer: ReturnType<typeof setTimeout> | null = null;
  private saving: Promise<void> | null = null;
  /** Changed since the save under way was sent. */
  private changedSince = false;
  private id = '';

  constructor() {
    inject(DestroyRef).onDestroy(() => this.cancelTimer());
  }

  /** Reads a template's editor state; the draft's definition (or the published version's) becomes the model. */
  async load(id: string): Promise<void> {
    this.id = id;
    this.cancelTimer();
    this.show(await this.api.editor(id));
  }

  /** The editor's state as it is now: the model, the stamp, the problems. */
  show(editor: TemplateEditor): void {
    this.editor.set(editor);
    this.theirs.set(null);
    this.failure.set(null);
    const definition = editor.draft ?? editor.base ?? { sections: [], fields: [] };
    this.model.set(toModel(definition));
    this.state.set(editor.draft ? 'saved' : 'none');
    this.problems.set(editor.draft ? placeProblems(editor.draft.problems, toDefinition(this.model()).sent) : []);
  }

  /** Starts a draft from the version on show ("Edit template"): saved at once. One that couldn't start leaves nothing unsaved. */
  async start(): Promise<void> {
    await this.save();
    if (!this.hasDraft() && this.state() === 'failed') {
      this.state.set('none');
    }
  }

  /** The template's new name and description (saved at once, apart from the draft): the draft and its changes stay. */
  retitle(summary: TemplateSummary): void {
    this.editor.update((editor) => (editor ? { ...editor, template: { ...editor.template, name: summary.name, description: summary.description } } : editor));
  }

  /** The draft is gone (discarded here): nothing is left to save. */
  forget(): void {
    this.cancelTimer();
    this.state.set('none');
  }

  /** A change to the draft: shown at once, saved a moment later. */
  change(next: DraftModel): void {
    if (!this.editable()) {
      return;
    }

    this.model.set(next);
    if (this.state() === 'conflict') {
      return;
    }

    this.state.set('pending');
    this.changedSince = true;
    this.cancelTimer();
    this.timer = setTimeout(() => void this.save(), SAVE_DELAY_MS);
  }

  /** Saves now, and resolves once nothing is waiting to be saved (before reviewing, or leaving). */
  async flush(): Promise<void> {
    if (this.state() === 'pending') {
      this.cancelTimer();
      await this.save();
    } else if (this.saving) {
      await this.saving;
    }
  }

  /** Whether there are changes not yet saved. */
  unsaved(): boolean {
    return ['pending', 'saving', 'failed', 'conflict'].includes(this.state());
  }

  /** Throws the changes away and takes the draft as it is now (after a conflict, or once it was published or discarded). */
  async reload(): Promise<void> {
    const theirs = this.theirs();
    if (theirs && this.state() === 'conflict') {
      this.show(theirs);
    } else {
      await this.load(this.id);
    }
  }

  private async save(): Promise<void> {
    if (this.saving) {
      // One save at a time: the next one goes when this one is answered.
      await this.saving;
      if (this.state() === 'pending') {
        await this.save();
      }

      return;
    }

    const editor = this.editor();
    if (!editor) {
      return;
    }

    const { sections, fields, sent } = toDefinition(this.model());
    this.state.set('saving');
    this.changedSince = false;
    this.saving = (async () => {
      try {
        const saved = await this.api.saveDraft(this.id || editor.template.id, {
          concurrencyStamp: editor.draft?.concurrencyStamp ?? null,
          baseVersion: editor.draft?.baseVersion ?? editor.baseVersion,
          sections,
          fields,
        });
        this.editor.set(saved);
        this.failure.set(null);
        this.problems.set(placeProblems(saved.draft?.problems ?? [], sent));
        this.state.set(this.changedSince ? 'pending' : 'saved');
      } catch (error) {
        await this.refused(error);
      } finally {
        this.saving = null;
      }
    })();
    await this.saving;
    if (this.state() === 'pending') {
      this.cancelTimer();
      this.timer = setTimeout(() => void this.save(), SAVE_DELAY_MS);
    }
  }

  private async refused(error: unknown): Promise<void> {
    const conflict = conflictOf(error);
    if (conflict) {
      this.failure.set(conflict.title);
      if (conflict.stamp) {
        this.state.set('conflict');
        try {
          this.theirs.set(await this.api.editor(this.id || this.editor()!.template.id));
        } catch {
          this.theirs.set(null);
        }
      } else {
        this.state.set('gone');
      }

      return;
    }

    this.failure.set(error instanceof HttpErrorResponse ? loadFailure(error) : 'The draft wasn’t saved.');
    this.state.set('failed');
  }

  /** Tries again after a failed save. */
  retry(): void {
    if (this.state() === 'failed') {
      void this.save();
    }
  }

  private cancelTimer(): void {
    if (this.timer !== null) {
      clearTimeout(this.timer);
      this.timer = null;
    }
  }
}
