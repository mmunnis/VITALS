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
import { addSection, goneFields, moveField, moveSection, putBack, removeSection, renameSection } from './draft-model';
import { DraftNotices } from './draft-notices';
import { DraftStore } from './draft-store';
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
  imports: [DetailsDialog, DiscardDialog, DraftBar, DraftLeaveDialog, DraftNotices, Icon, RouterLink, TemplateHead, TemplateSection],
  providers: [DraftStore],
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
  protected readonly dragging = signal<string | null>(null);

  protected readonly editor = computed(() => this.store.editor());
  protected readonly editable = computed(() => this.store.editable());
  protected readonly gone = computed(() => goneFields(this.store.model(), this.editor()?.base ?? null));

  constructor() {
    inject(DestroyRef).onDestroy(inject(UnsavedChanges).register(this));
    effect(() => {
      const id = this.id();
      untracked(() => void this.load(id));
    });
    effect(() => {
      const name = this.editor()?.template.name;
      this.title.setTitle(name ? `${name} · Templates · VITALS` : 'Template · VITALS');
    });
  }

  private async load(id: string): Promise<void> {
    this.loaded.set(false);
    this.failure.set(null);
    this.missing.set(false);
    try {
      await this.store.load(id);
      this.loaded.set(true);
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

  protected choose(id: string): void {
    this.selected.set(id);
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
