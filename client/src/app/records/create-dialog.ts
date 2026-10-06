import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, ElementRef, Injector, PendingTasks, afterNextRender, computed, inject, input, signal, viewChild } from '@angular/core';
import { type FieldTree, FormField, form, maxLength, required, validateTree } from '@angular/forms/signals';
import { Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { apiBase, type RecordResponse, type SystemListPage, type TemplateDetails } from '../api/types';
import { FieldErrorsView, messagesOf } from '../fields/editors/editor-base';
import { Handover } from '../shared/handover';
import { Icon } from '../shared/icon';
import { LookupsService } from '../shared/lookups.service';
import { actionFailure, conflictOf, validationErrors } from '../shared/problems';
import { TemplatesService } from '../shared/templates.service';
import { ToastService } from '../shared/toast.service';
import { type PlacedError, placeErrors, standing } from './edit/error-paths';
import { RecordsService } from './records.service';
import { type TemplateCard, suggestedType, templateCards } from './template-cards';

/** What the dialog asks for: four things for a system; template, name and place for a component. */
interface CreateDraft {
  templateId: string;
  name: string;
  typeCode: string;
  classCode: string;
  /** '' for directly under the system. */
  parentId: string;
}

const BLANK: CreateDraft = { templateId: '', name: '', typeCode: '', classCode: '', parentId: '' };

/** The choices whose problems the dialog shows under them. */
const SHOWN = new Set(['templateId', 'name', 'typeCode', 'classCode']);

/**
 * "New system" and "Add component" (spec 2, section 2: a short dialog, then the edit page): the approved create dialog.
 * It asks only what identifies the record (the template, with what it adds; the name; a system's type and class; a
 * component's place under its system) and creates it, then opens the edit page with the template's required fields
 * marked. Nothing half-made exists before Create. A name that is taken says so, and links to the record that has it.
 */
@Component({
  selector: 'app-create-dialog',
  imports: [FieldErrorsView, FormField, Icon, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <dialog class="modal" [class.modal--lg]="kind() === 'component'" #dialog aria-labelledby="cr-title" aria-describedby="cr-lede" (close)="closed()">
      <form novalidate (submit)="create($event)">
        <div class="modal__head">
          <h2 id="cr-title">{{ kind() === 'system' ? 'New system' : 'Add component' }}</h2>
          <button class="btn btn--sm btn--icon btn--quiet" type="button" aria-label="Close" (click)="close()"><app-icon name="x" /></button>
        </div>
        <div class="modal__body">
          @if (kind() === 'system') {
            <p class="modal__lede" id="cr-lede">Four things identify a system. Everything else goes on the next page, where the template’s required fields are marked.</p>
          } @else {
            <p class="modal__lede" id="cr-lede">
              A part of {{ system()?.name }} with a record of its own, such as a feed, a connection or a job. It takes {{ system()?.name }}’s class ({{ system()?.classCode }}). Everything else goes on the next page.
            </p>
          }
          @if (problem(); as problem) {
            <p class="dlg-err" role="alert"><app-icon name="alert" /><span>{{ problem }}</span></p>
          }
          <fieldset class="plain" [disabled]="creating()">
            <fieldset class="tplpick" [class.tplpick--3]="cards().length > 2" [attr.aria-describedby]="shown(form.templateId).length > 0 ? 'cr-tpl-err' : null">
              <legend class="flabel">Template <span class="req" aria-hidden="true">*</span><span class="sr-only">(required)</span></legend>
              @if (loading()) {
                <p class="help">Loading the templates…</p>
              } @else if (loadFailed()) {
                <p class="help">The templates didn’t load. <button class="linkbtn" type="button" (click)="retryTemplates()">Try again</button></p>
              }
              @for (card of cards(); track card.id) {
                <label class="tplcard">
                  <input type="radio" [formField]="form.templateId" [value]="card.id" (change)="picked(card)" />
                  <span class="tplcard__code" aria-hidden="true">{{ card.code }}</span>
                  <span>
                    <span class="tplcard__name">{{ card.name }}<span class="tplcard__ver" aria-hidden="true">v{{ card.version }}</span><span class="sr-only">, version {{ card.version }}</span></span>
                    @if (card.description) {
                      <span class="tplcard__desc">{{ card.description }}</span>
                    }
                  </span>
                  <span class="tplcard__lamp" aria-hidden="true"></span>
                  @if (card.adds.length > 0) {
                    <span class="tplcard__adds">
                      Adds
                      @for (section of card.adds; track section) {
                        <span class="sectag">{{ section }}</span>
                      }
                      @if (card.fields) {
                        <span>· {{ card.fields }}</span>
                      }
                    </span>
                  }
                </label>
              }
              <app-field-errors for="cr-tpl-err" [errors]="shown(form.templateId)" />
            </fieldset>

            <div class="field">
              <label class="flabel" for="cr-name">Name <span class="req" aria-hidden="true">*</span><span class="sr-only">(required)</span></label>
              <input class="input" id="cr-name" [formField]="form.name" autocomplete="off" spellcheck="false" [attr.aria-invalid]="shown(form.name).length > 0 || null" [attr.aria-describedby]="'cr-name-help' + (shown(form.name).length > 0 ? ' cr-name-err' : '')" />
              <p class="help" id="cr-name-help">
                {{ kind() === 'system' ? 'The name people know it by. Other names go in Aliases on the next page.' : 'What the team calls it, for example “Benefits carrier feed”.' }}
              </p>
              @if (taken(); as taken) {
                <p class="ferror" id="cr-name-err">
                  <app-icon name="alert" size="xs" />
                  <span>
                    {{ shown(form.name).join(' ') }}
                    <span class="ferror__fix">Use a different name, or <a [routerLink]="['/systems', taken.id]" (click)="close()">open {{ taken.name }}</a> to edit it.</span>
                  </span>
                </p>
              } @else {
                <app-field-errors for="cr-name-err" [errors]="shown(form.name)" />
              }
            </div>

            @if (kind() === 'system') {
              <div class="dlg-row">
                <fieldset class="field" aria-describedby="cr-type-help">
                  <legend class="flabel">Type <span class="req" aria-hidden="true">*</span><span class="sr-only">(required)</span></legend>
                  <div class="radios">
                    @for (type of types(); track type.code) {
                      <label class="check"><input type="radio" [formField]="form.typeCode" [value]="type.code" (change)="typeChosen = true" />{{ type.label }}</label>
                    }
                  </div>
                  <p class="help" id="cr-type-help">Follows the template you pick. Change it if the system is a mix.</p>
                  <app-field-errors for="cr-type-err" [errors]="shown(form.typeCode)" />
                </fieldset>
                <fieldset class="field" [attr.aria-describedby]="'cr-class-help' + (shown(form.classCode).length > 0 ? ' cr-class-err' : '')">
                  <legend class="flabel">Class <span class="req" aria-hidden="true">*</span><span class="sr-only">(required)</span></legend>
                  <div class="classpick">
                    @for (plate of classes(); track plate.code) {
                      <label>
                        <input type="radio" [formField]="form.classCode" [value]="plate.code" [attr.aria-label]="plate.spoken" />
                        <span aria-hidden="true">{{ plate.code }}<small>{{ plate.cycle }}</small></span>
                      </label>
                    }
                  </div>
                  <p class="help" id="cr-class-help">Sets how often it is reviewed.</p>
                  <app-field-errors for="cr-class-err" [errors]="shown(form.classCode)" />
                </fieldset>
              </div>
            } @else {
              <fieldset class="tree" aria-describedby="cr-place-help">
                <legend class="flabel">Place it</legend>
                <label class="tree__opt">
                  <input type="radio" [formField]="form.parentId" value="" />
                  <span class="cls" aria-hidden="true">{{ system()?.classCode }}</span><span>Directly under {{ system()?.name }}</span><span class="kind">System</span>
                </label>
                @for (parent of parents(); track parent.id) {
                  <label class="tree__opt tree__opt--child">
                    <input type="radio" [formField]="form.parentId" [value]="parent.id" />
                    <span>Under {{ parent.name }}</span><span class="kind">{{ parent.kind }}</span>
                  </label>
                }
                <p class="help" id="cr-place-help">Components nest two levels deep at most. You can move it later.</p>
              </fieldset>
            }
          </fieldset>
        </div>
        <div class="modal__foot">
          <button class="btn" type="button" (click)="close()">Cancel</button>
          <button class="btn btn--primary" type="submit" [attr.aria-disabled]="creating() || null">
            @if (creating()) {
              <span class="spin" aria-hidden="true"><i></i><i></i><i></i></span><span>Creating…</span>
            } @else {
              <app-icon name="plus" /><span>{{ kind() === 'system' ? 'Create system' : 'Create component' }}</span>
            }
          </button>
        </div>
      </form>
    </dialog>
  `,
})
export class CreateDialog {
  private readonly http = inject(HttpClient);
  private readonly records = inject(RecordsService);
  private readonly lookups = inject(LookupsService);
  private readonly toasts = inject(ToastService);
  private readonly router = inject(Router);
  private readonly handover = inject(Handover);
  private readonly injector = inject(Injector);
  private readonly pending = inject(PendingTasks);
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');

  /** Asked for only when the dialog is used, so a page that offers it reads no templates until then. */
  private get templates(): TemplatesService {
    return this.injector.get(TemplatesService);
  }

  /** What it creates: a system, or a component of `system`. */
  readonly kind = input.required<'system' | 'component'>();

  /** For a component: its system (name, class and components). */
  readonly system = input<RecordResponse | null>(null);

  /** For a component: the component it starts under (opened from that component's page), or null for the system. */
  readonly parentId = input<string | null>(null);

  private readonly model = signal<CreateDraft>({ ...BLANK });
  private readonly placed = signal<readonly PlacedError[]>([]);

  protected readonly form = form(this.model, (draft) => {
    required(draft.templateId, { message: 'Choose a template.' });
    required(draft.name, { message: 'Enter a name.' });
    maxLength(draft.name, 200, { message: 'Use at most 200 characters.' });
    required(draft.typeCode, { message: 'Choose a type.', when: () => this.kind() === 'system' });
    required(draft.classCode, { message: 'Choose a class.', when: () => this.kind() === 'system' });
    validateTree(draft, ({ fieldTree }) => standing(fieldTree, this.placed()));
  });

  protected readonly creating = signal(false);
  protected readonly attempted = signal(false);
  protected readonly problem = signal<string | null>(null);
  protected readonly taken = signal<{ readonly id: string; readonly name: string } | null>(null);
  protected readonly loading = signal(false);
  protected readonly loadFailed = signal(false);
  protected readonly cards = signal<TemplateCard[]>([]);

  /** Set once the person picks a type, so a later template choice doesn't change it back. */
  protected typeChosen = false;

  protected readonly types = computed(() => this.lookups.values('SystemType').filter((type) => type.isActive));
  protected readonly classes = computed(() =>
    this.lookups
      .values('SystemClass')
      .filter((value) => value.isActive)
      .map((value) => ({
        code: value.code,
        cycle: value.reviewCycleDays ? `${value.reviewCycleDays} d` : '—',
        spoken: value.reviewCycleDays ? `Class ${value.label}, reviewed every ${value.reviewCycleDays} days` : `Class ${value.label}`,
      })),
  );

  /** The places a component can go: under its system, or under one of the system's top-level components. */
  protected readonly parents = computed(() =>
    (this.system()?.components ?? [])
      .filter((component) => !component.isArchived)
      .map((component) => ({ id: component.id, name: component.name, kind: this.templates.find(component.templateId)?.name ?? 'Component' })),
  );

  /**
   * Opens the dialog, empty (a component starts under the place it was asked from), or with a template already chosen
   * ("Add database" on a database server's page chooses the Database template).
   */
  open(templateId?: string): void {
    this.model.set({ ...BLANK, parentId: this.parentId() ?? '', templateId: templateId ?? '' });
    this.placed.set([]);
    this.attempted.set(false);
    this.problem.set(null);
    this.taken.set(null);
    this.typeChosen = false;
    this.dialog().nativeElement.showModal();
    void this.pending.run(() => this.loadTemplates());
  }

  protected close(): void {
    this.dialog().nativeElement.close();
  }

  protected closed(): void {
    this.creating.set(false);
  }

  /** The active templates for this kind of record, with their definitions (what each adds), in the order they were made. */
  protected async loadTemplates(): Promise<void> {
    this.loading.set(true);
    this.loadFailed.set(false);
    try {
      const all = await this.templates.load();
      const offered = all.filter((t) => t.appliesTo === this.kind() && !t.isArchived).sort((a, b) => a.id.localeCompare(b.id));
      const details = await Promise.all(offered.map((t) => firstValueFrom(this.http.get<TemplateDetails>(`${apiBase}/templates/${t.id}`))));
      this.cards.set(templateCards(details));
      afterNextRender(() => this.dialog().nativeElement.querySelector<HTMLInputElement>('.tplcard input')?.focus(), { injector: this.injector });
    } catch {
      this.loadFailed.set(true);
    } finally {
      this.loading.set(false);
    }
  }

  protected retryTemplates(): void {
    void this.pending.run(() => this.loadTemplates());
  }

  /** A template was picked: a system's type follows it, unless the person already chose one. */
  protected picked(card: TemplateCard): void {
    const type = suggestedType(card.name, this.types(), card.id);
    if (this.kind() === 'system' && type && !this.typeChosen) {
      this.form.typeCode().value.set(type);
    }
  }

  /** The messages to show on a part: after a first try at Create. */
  protected shown(node: FieldTree<unknown> | FieldTree<string>): string[] {
    return this.attempted() ? messagesOf(node as FieldTree<unknown>) : [];
  }

  protected async create(event: Event): Promise<void> {
    event.preventDefault();
    if (this.creating()) {
      return;
    }

    this.attempted.set(true);
    this.placed.set([]);
    this.problem.set(null);
    this.taken.set(null);
    if (this.form().invalid()) {
      this.form().errorSummary()[0]?.fieldTree().focusBoundControl();
      return;
    }

    const draft = this.model();
    this.creating.set(true);
    try {
      const created =
        this.kind() === 'system'
          ? await this.records.createSystem({ templateId: draft.templateId, name: draft.name, typeCode: draft.typeCode, classCode: draft.classCode })
          : await this.records.createComponent(this.system()!.id, {
              templateId: draft.templateId,
              name: draft.name,
              placement: { parentComponentId: draft.parentId || null, sortOrder: this.siblings(draft.parentId) },
            });
      this.close();
      this.toasts.show(`Created ${created.name}.`);
      this.handover.give(created.id, 'created', true);
      if (!(await this.router.navigate([created.kind === 'system' ? '/systems' : '/components', created.id, 'edit']))) {
        this.handover.take(created.id, 'created');
      }
    } catch (error) {
      await this.refused(error, draft.name);
    } finally {
      this.creating.set(false);
    }
  }

  /** How many components are already in the chosen place, so the new one goes last. */
  private siblings(parentId: string): number {
    const components = this.system()?.components ?? [];
    return parentId ? (components.find((c) => c.id === parentId)?.children.length ?? 0) : components.length;
  }

  private async refused(error: unknown, name: string): Promise<void> {
    const problems = validationErrors(error);
    const conflict = conflictOf(error);
    if (problems) {
      // Problems with the template, name, type or class go under them; any other (the place, say) is said above.
      const placed = placeErrors(this.form, problems);
      const shown = (error: PlacedError) => error.trail.length > 0 && SHOWN.has(error.path.split('.')[0]!);
      this.placed.set(placed.filter(shown));
      const rest = placed.filter((error) => !shown(error)).map((error) => error.message);
      this.problem.set(rest.length > 0 ? rest.join(' ') : null);
      this.form().errorSummary()[0]?.fieldTree().focusBoundControl();
    } else if (conflict && !/already exists/.test(conflict.title)) {
      // An archived system or template.
      this.problem.set(conflict.title);
    } else if (conflict) {
      // A name taken (spec 1, 10): said on the name, with a link to the system that has it.
      this.placed.set(placeErrors(this.form, { name: [conflict.title] }));
      this.form.name().focusBoundControl();
      if (this.kind() === 'system') {
        this.taken.set(await this.findSystem(name));
      }
    } else {
      this.problem.set(actionFailure(error, this.kind() === 'system' ? 'create systems' : 'add components'));
    }
  }

  /** The active system with this name (compared trimmed, ignoring case), if any. */
  private async findSystem(name: string): Promise<{ readonly id: string; readonly name: string } | null> {
    try {
      const page = await firstValueFrom(this.http.get<SystemListPage>(`${apiBase}/systems`, { params: { q: name.trim(), pageSize: 25 } }));
      return page.items.find((s) => s.name.trim().toLowerCase() === name.trim().toLowerCase()) ?? null;
    } catch {
      return null;
    }
  }
}
