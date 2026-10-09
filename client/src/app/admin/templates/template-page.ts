import { NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, Injector, afterNextRender, computed, effect, inject, input, signal, untracked, viewChild, viewChildren } from '@angular/core';
import { Title } from '@angular/platform-browser';
import { Router, RouterLink } from '@angular/router';
import type { Schemas } from '../../api/types';
import { Icon } from '../../shared/icon';
import { isNotFound, loadFailure } from '../../shared/problems';
import { ToastService } from '../../shared/toast.service';
import { UnsavedChanges, type UnsavedWork } from '../../shared/unsaved-changes';
import { DetailsDialog } from './details-dialog';
import { DiscardDialog } from './discard-dialog';
import { DraftBar } from './draft-bar';
import { DraftLeaveDialog } from './draft-leave-dialog';
import { type DraftField, type Settings, addField, addSection, allFields, baseField, findField, fixedField, goneFields, isCoreField, keyFromLabel, keysBut, moveField, moveFieldTo, moveSection, putBack, removeField, removeSection, renameSection, updateField } from './draft-model';
import { DraftNotices } from './draft-notices';
import { DraftStore } from './draft-store';
import { type AddedField, FieldDialog } from './field-dialog';
import { type FieldChange, FieldPanel } from './field-panel';
import { NoFieldPanel } from './no-field-panel';
import { TypeSettings } from './type-settings';
import { FieldPreview } from './field-preview';
import { PreviewContext } from './preview-form';
import { TemplatePreview } from './template-preview';
import { TemplateRecords } from './template-records';
import type { PublishedVersion } from './publish-page';
import { PublishedNotice } from './published-notice';
import { Handover } from '../../shared/handover';
import { EditContext } from '../../fields/edit-context';
import { provideFieldTypes } from '../../fields/field-types';
import { TemplateHead, type TemplateView } from './template-head';
import { TemplateSection } from './template-section';

type FieldDefinition = Schemas['FieldDefinitionResponse'];

/**
 * A template's page (`/admin/templates/{id}`, the admin screens spec 4.3 to 4.6 and the approved sample
 * template-editor.html): its head, and three views. Fields is the editor: the draft's sections and fields in the order
 * the edit page shows them, each moved by buttons or dragging; sections added, renamed and removed when empty; a field
 * the draft removed held in place until publishing, with Put back. The draft saves itself a moment after each change
 * (DraftStore); someone else's save in between is said, and nothing is overwritten. With no draft the page shows the
 * published version and Edit template starts one. Discard draft and Review and publish are on the save bar.
 */
@Component({
  selector: 'app-template-page',
  imports: [DetailsDialog, DiscardDialog, DraftBar, DraftLeaveDialog, DraftNotices, FieldDialog, FieldPanel, FieldPreview, Icon, NgTemplateOutlet, NoFieldPanel, PublishedNotice, RouterLink, TemplateHead, TemplatePreview, TemplateRecords, TemplateSection, TypeSettings],
  providers: [DraftStore, provideFieldTypes(), { provide: EditContext, useClass: PreviewContext }],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './template-page.html',
  styleUrl: './template-page.css',
  host: { '(window:beforeunload)': 'beforeUnload($event)', '(document:pointermove)': 'dragOver($event)', '(document:pointerup)': 'dragEnd()', '(document:pointercancel)': 'dragEnd()', '(window:blur)': 'dragEnd()' },
})
export class TemplatePage implements UnsavedWork {
  protected readonly store = inject(DraftStore);
  private readonly router = inject(Router);
  private readonly title = inject(Title);
  private readonly toasts = inject(ToastService);
  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly leave = viewChild(DraftLeaveDialog);
  private readonly sectionViews = viewChildren(TemplateSection);
  private readonly handover = inject(Handover);

  /** The template's id, from the route. */
  readonly id = input.required<string>();
  /** The view, from the query (`?view=preview`); Fields when none. */
  readonly view = input<string | undefined>();

  protected readonly current = computed<TemplateView>(() => (this.view() === 'preview' || this.view() === 'records' ? this.view() : 'fields') as TemplateView);
  protected readonly loaded = signal(false);
  protected readonly failure = signal<string | null>(null);
  protected readonly missing = signal(false);

  protected readonly selected = signal<string | null>(null);
  protected readonly renaming = signal(false);
  protected readonly discarding = signal(false);
  protected readonly starting = signal(false);
  protected readonly showProblems = signal(false);
  protected readonly announcement = signal('');
  /** The version just published on the review page (the notice above the head). */
  protected readonly published = signal<PublishedVersion | null>(null);
  protected readonly dragging = signal<string | null>(null);

  /** Add field (into a section), or Choose another type (for a field). */
  protected readonly adding = signal<{ readonly section: string; readonly retyping: DraftField | null } | null>(null);
  /** On a narrow screen a field's settings open under its row. */
  protected readonly narrow = signal(false);

  protected readonly editor = computed(() => this.store.editor());
  protected readonly chosen = computed(() => findField(this.store.model(), this.selected()));
  /** The version the draft becomes. */
  protected readonly next = computed(() => (this.editor()?.draft?.baseVersion ?? this.editor()?.baseVersion ?? 0) + 1);
  /** The key the chosen field's label gives. */
  protected readonly labelKey = computed(() => {
    const chosen = this.chosen();
    return chosen ? keyFromLabel(this.store.model(), chosen.field.id, chosen.field.label, this.editor()?.publishedFields) : '';
  });

  /** The chosen field is a published one: its key, type and a list's item type are fixed. */
  protected readonly isFixed = computed(() => {
    const chosen = this.chosen();
    return !!chosen && !!fixedField(chosen.field, this.editor()?.publishedFields ?? []);
  });

  /** The chosen field as the version the draft started from has it, when it is a published field. */
  protected readonly before = computed(() => (this.isFixed() ? baseField(this.editor()?.base ?? null, this.chosen()!.field.key) : null));

  protected readonly fieldProblems = computed(() => this.store.problems().filter((p) => p.field !== null && p.field === this.selected()));

  protected readonly takenKey = computed(() => {
    const chosen = this.chosen();
    const published = this.editor()?.publishedFields ?? [];
    return !!chosen && !fixedField(chosen.field, published) && keysBut(this.store.model(), chosen.field.id, published).has(chosen.field.key);
  });
  protected readonly editable = computed(() => this.store.editable());
  protected readonly gone = computed(() => goneFields(this.store.model(), this.editor()?.base ?? null));

  constructor() {
    inject(DestroyRef).onDestroy(inject(UnsavedChanges).register(this));
    effect(() => {
      const id = this.id();
      untracked(() => void this.load(id));
    });
    if (typeof matchMedia === 'function') {
      const query = matchMedia('(max-width: 1100px)');
      this.narrow.set(query.matches);
      const changed = (event: MediaQueryListEvent) => this.narrow.set(event.matches);
      query.addEventListener('change', changed);
      inject(DestroyRef).onDestroy(() => query.removeEventListener('change', changed));
    }

    effect(() => {
      const name = this.editor()?.template.name;
      this.title.setTitle(name ? `${name} · Templates · VITALS` : 'Template · VITALS');
    });
  }

  private async load(id: string): Promise<void> {
    this.loaded.set(false);
    this.failure.set(null);
    this.missing.set(false);
    const published = this.handover.take<PublishedVersion>(id, 'published');
    if (published) {
      this.published.set(published);
    }

    try {
      await this.store.load(id);
      this.loaded.set(true);
      if (published) {
        this.focus('#published-n');
      }
    } catch (error) {
      this.missing.set(isNotFound(error));
      this.failure.set(loadFailure(error));
    }
  }

  hasUnsavedChanges(): boolean {
    return this.store.unsaved();
  }

  /** Leaving saves what is waiting first; only changes that couldn't be saved ask. */
  async confirmLeave(): Promise<boolean> {
    await this.store.flush();
    return !this.store.unsaved() || (await this.leave()?.ask()) === true;
  }

  protected beforeUnload(event: BeforeUnloadEvent): void {
    if (this.store.unsaved()) {
      event.preventDefault();
      event.returnValue = '';
    }
  }

  protected setView(view: TemplateView): void {
    void this.router.navigate([], { queryParams: { view: view === 'fields' ? null : view }, queryParamsHandling: 'merge', replaceUrl: true });
  }

  protected number(index: number): string {
    return String(index + 1).padStart(2, '0');
  }

  protected goneIn(sectionKey: string): FieldDefinition[] {
    return this.gone().filter((f) => f.section === sectionKey);
  }

  protected moveSection(key: string, by: -1 | 1): void {
    const model = moveSection(this.store.model(), key, by);
    this.store.change(model);
    const index = model.sections.findIndex((s) => s.key === key);
    const title = model.sections[index]?.title || 'untitled';
    this.announce(`Moved section ${title} to position ${index + 1} of ${model.sections.length}.`);
    this.refocus(`#sec-${key} [data-smv="${by}"]:not([disabled]), #sec-${key} [data-smv="${-by}"]`);
  }

  protected moveField(id: string, by: -1 | 1): void {
    const model = moveField(this.store.model(), id, by);
    this.store.change(model);
    const section = model.sections.find((s) => s.fields.some((f) => f.id === id))!;
    const index = section.fields.findIndex((f) => f.id === id);
    this.announce(`Moved ${section.fields[index]!.label || 'the field'} to position ${index + 1} of ${section.fields.length} in ${section.title || 'the untitled section'}.`);
    this.refocus(`[data-id="${id}"] [data-mv="${by}"]:not([disabled]), [data-id="${id}"] [data-mv="${-by}"]`);
  }

  protected renameSection(key: string, title: string): void {
    this.store.change(renameSection(this.store.model(), key, title));
  }

  protected removeSection(key: string): void {
    const model = this.store.model();
    const index = model.sections.findIndex((s) => s.key === key);
    const title = model.sections[index]?.title || 'The untitled section';
    const next = removeSection(model, key);
    this.store.change(next);
    this.toasts.show(`${title} removed.`);
    const neighbour = next.sections[Math.min(index, next.sections.length - 1)];
    if (neighbour) {
      this.refocus(`#sec-${neighbour.key} [data-rename]`);
    }
  }

  protected addSection(): void {
    const { model, key } = addSection(this.store.model());
    this.store.change(model);
    this.announce(`Section ${model.sections.length} added. Give it a title.`);
    afterNextRender(() => this.sectionView(key)?.toggleRename(true), { injector: this.injector });
  }

  private sectionView(key: string): TemplateSection | undefined {
    return this.sectionViews().find((view) => view.section().key === key);
  }

  protected putBack(field: FieldDefinition): void {
    this.store.change(putBack(this.store.model(), field));
    this.toasts.show(`${field.label} is back, as it was in v${this.editor()?.baseVersion}.`);
    this.refocus(`[data-id="f:${field.key}"] .frow__btn`);
  }

  /** Opens a field's settings, the focus on their title. */
  protected choose(id: string): void {
    this.selected.set(id);
    this.focus('#fp-title');
  }

  /** Closes the settings (on a narrow screen), the focus back on the field's row. */
  protected closePanel(): void {
    const id = this.selected();
    this.selected.set(null);
    this.refocus(`[data-id="${id}"] .frow__btn`);
  }

  /** A change from the field's settings; a key that follows the label follows it. */
  protected changeField(id: string, change: FieldChange): void {
    const model = this.store.model();
    const found = findField(model, id);
    if (!found) {
      return;
    }

    const published = this.editor()?.publishedFields ?? [];
    let next = change;
    // A core field's key never follows its label, even in a template not yet published.
    const follows = !fixedField(found.field, published) && !isCoreField(found.field.key) && found.field.key === keyFromLabel(model, id, found.field.label, published);
    if (change.label !== undefined && follows) {
      next = { ...change, key: keyFromLabel(model, id, change.label, published) };
    }

    this.store.change(updateField(model, id, next));
  }

  protected moveTo(id: string, section: string): void {
    const model = moveFieldTo(this.store.model(), id, section);
    this.store.change(model);
    const field = findField(model, id);
    this.toasts.show(`${field?.field.label || 'The field'} moved to the end of ${field?.section.title || 'the untitled section'}.`);
    this.refocus('#p-section');
  }

  protected add(added: AddedField): void {
    this.store.change(addField(this.store.model(), added.section, added.field));
    this.toasts.show(`${added.field.label} added to ${this.store.model().sections.find((s) => s.key === added.section)?.title || 'the untitled section'}.`);
    this.setView('fields');
    this.choose(added.field.id);
  }

  protected retype(id: string, type: string, settings: Settings | null): void {
    const model = updateField(this.store.model(), id, { type, settings });
    this.store.change(model);
    this.toasts.show(`${findField(model, id)?.field.label || 'The field'} is now ${type === 'list' ? 'a list' : type === 'table' ? 'a table' : 'of another type'}.`);
    this.focus('#fp-title');
  }

  /** Removes the chosen field: a published one stays in place, hatched, until the draft is published. */
  protected removeField(id: string): void {
    const model = this.store.model();
    const found = findField(model, id);
    if (!found) {
      return;
    }

    const published = !!fixedField(found.field, this.editor()?.publishedFields ?? []);
    const index = found.section.fields.findIndex((f) => f.id === id);
    const next = removeField(model, id);
    this.store.change(next);
    const name = found.field.label || 'The new field';
    this.toasts.show(published ? `${name} will be removed when you publish. Records keep their values.` : `${name} removed.`);
    const rest = next.sections.find((s) => s.key === found.section.key)!.fields;
    const neighbour = rest[Math.min(index, rest.length - 1)];
    this.selected.set(neighbour?.id ?? null);
    this.refocus(neighbour ? `[data-id="${neighbour.id}"] .frow__btn` : `#sec-${found.section.key} .addfield`);
  }

  protected async edit(): Promise<void> {
    if (this.starting()) {
      return;
    }

    this.starting.set(true);
    try {
      await this.store.start();
      if (this.store.hasDraft()) {
        this.toasts.show('Draft started. It saves itself as you go; only Administrators see it.');
      }
    } finally {
      this.starting.set(false);
    }
  }

  /** "Start a new draft" on the published notice: the notice goes, and a draft starts. */
  protected async startAfterPublish(): Promise<void> {
    this.published.set(null);
    await this.edit();
  }

  /** Try again after a failed load, Reload the template when the draft went, or Reload the draft after a conflict. */
  protected async reload(): Promise<void> {
    if (this.failure() || this.store.state() === 'gone') {
      await this.load(this.id());
    } else {
      await this.store.reload();
    }

    this.focus('#t-title');
  }

  /** Review and publish: the draft saves first; with problems, the problems show instead. */
  protected async review(): Promise<void> {
    await this.store.flush();
    if (this.store.state() === 'conflict' || this.store.state() === 'gone') {
      this.focus('#conflict-n');
      return;
    }

    if (this.store.problems().length > 0) {
      this.problems();
      return;
    }

    // A new field may not take a key another field has, or a published version had: it would take over that field's values.
    const published = this.editor()?.publishedFields ?? [];
    const model = this.store.model();
    const clash = allFields(model).find(({ field }) => !fixedField(field, published) && keysBut(model, field.id, published).has(field.key));
    if (clash) {
      this.selected.set(clash.field.id);
      this.toasts.show(`${clash.field.label || 'The new field'}’s key is taken. Choose another before publishing.`);
      this.focus('#p-key');
      return;
    }

    void this.router.navigate(['/admin/templates', this.id(), 'publish']);
  }

  /** Shows the problems notice and takes the focus there. */
  protected problems(): void {
    this.showProblems.set(true);
    this.focus('#problems-n');
  }

  protected discarded(): void {
    this.discarding.set(false);
    this.store.forget();
    void this.router.navigate(['/admin/templates']);
  }

  /** Dragging a field by its left edge, within its section. */
  protected grab(id: string, event: PointerEvent): void {
    if (!this.editable()) {
      return;
    }

    event.preventDefault();
    this.dragging.set(id);
  }

  protected dragOver(event: PointerEvent): void {
    const id = this.dragging();
    if (!id) {
      return;
    }

    const row = document.elementFromPoint(event.clientX, event.clientY)?.closest<HTMLElement>('.frow');
    const over = row?.dataset['id'];
    if (!over || over === id) {
      return;
    }

    const model = this.store.model();
    const section = model.sections.find((s) => s.fields.some((f) => f.id === id));
    const to = section?.fields.findIndex((f) => f.id === over) ?? -1;
    if (!section || to < 0) {
      return;
    }

    const from = section.fields.findIndex((f) => f.id === id);
    this.store.change(moveField(model, id, to - from));
  }

  protected dragEnd(): void {
    const id = this.dragging();
    if (!id) {
      return;
    }

    this.dragging.set(null);
    const section = this.store.model().sections.find((s) => s.fields.some((f) => f.id === id));
    const index = section?.fields.findIndex((f) => f.id === id) ?? -1;
    if (section && index >= 0) {
      this.announce(`Moved ${section.fields[index]!.label || 'the field'} to position ${index + 1} of ${section.fields.length}.`);
    }
  }

  private announce(text: string): void {
    this.announcement.set(text);
  }

  private refocus(selector: string): void {
    afterNextRender(() => this.host.nativeElement.querySelector<HTMLElement>(selector)?.focus(), { injector: this.injector });
  }

  private focus(selector: string): void {
    afterNextRender(
      () => {
        const target = this.host.nativeElement.querySelector<HTMLElement>(selector);
        target?.scrollIntoView?.({ block: 'center' });
        target?.focus({ preventScroll: true });
      },
      { injector: this.injector },
    );
  }
}
