import { DOCUMENT } from '@angular/common';
import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, Injector, afterNextRender, afterRenderEffect, computed, effect, forwardRef, inject, input, signal, untracked, viewChild } from '@angular/core';
import { form, validateTree } from '@angular/forms/signals';
import { Title } from '@angular/platform-browser';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { type Attachment, apiBase, type RecordResponse } from '../../api/types';
import { AuthService } from '../../auth/auth.service';
import { cleanValue, copyDraft, sameValue } from '../../fields/drafts';
import { initials } from '../../fields/editors/contact';
import { EditContext, PendingSecrets } from '../../fields/edit-context';
import { FIELD_TYPE_REGISTRY, type FieldMarks, entryOf } from '../../fields/field-type';
import { provideFieldTypes } from '../../fields/field-types';
import { RecordContext } from '../../fields/record-context';
import { SecretsService } from '../../fields/secrets.service';
import { asArray, member } from '../../fields/values';
import { CLOCK, ago, daysFrom, formatTime } from '../../shared/dates';
import { Handover } from '../../shared/handover';
import { Icon } from '../../shared/icon';
import { actionFailure, conflictOf, isNotFound, loadFailure, validationErrors } from '../../shared/problems';
import { ToastService } from '../../shared/toast.service';
import { UnsavedChanges, type UnsavedWork } from '../../shared/unsaved-changes';
import { type RecordKind, RecordsService } from '../records.service';
import { AddFieldDialog, type AddedField } from './add-field-dialog';
import { type Side, differences, merge } from './conflict';
import { ConflictReview } from './conflict-review';
import { COLUMNS, type Change, IDENTITY, type RecordDraft, changesOf, editSections, emptyValue, recordDraft, updateRequest } from './edit-model';
import { EditOutline, type OutlineEntry, type SectionStatus } from './edit-outline';
import { EditSectionView } from './edit-section';
import { type PathName, type PlacedError, type ServerError, describePath, isServerError, placeErrors, standing } from './error-paths';
import { type UpgradeOutcome, countWord } from '../template-update-page';
import { UploadQueue } from '../attachments/uploads';
import { IdentitySection } from './identity-section';
import { LeaveDialog } from './leave-dialog';

/** "Three required fields": counts as words, as the sample writes them. */
const NUMBERS: Readonly<Record<number, string>> = { 2: 'Two', 3: 'Three', 4: 'Four', 5: 'Five', 6: 'Six', 7: 'Seven', 8: 'Eight', 9: 'Nine', 10: 'Ten' };

const EMPTY: RecordDraft = { name: '', shortDescription: '', aliases: '', typeCode: '', classCode: '', ownerName: '', ownerEmail: '', values: {}, extraSections: [], extraFields: [] };

/** A problem on the page, with the words the error summary names it by. */
export interface ShownError {
  readonly error: ServerError;
  readonly name: PathName;
}

/** A save that failed for a reason that isn't about a value: the API's reason, or what went wrong. */
interface Failure {
  readonly title: string;
  readonly text: string;
}

/**
 * The edit page (/systems/:id/edit, /components/:id/edit; spec 2, section 3, "2b. Editing"): the whole record as a form,
 * the sample's edit screen. The record is read once and made into a draft (edit-model.ts); Angular signal forms runs
 * over the draft, each field edited by its type's editor (FieldEditor). "Save changes" sends the whole record (PUT);
 * the API's problems are placed on their fields by path and listed at the top, and each section's count shows in the
 * outline; empty required fields never block a save. New secret values are stored after the record, one by one; one
 * that isn't stored stays on the page to try again. After a save the record's page opens, with a toast. Leaving with
 * unsaved changes (another page, closing the tab, signing out) asks first; nothing is kept in the browser.
 */
@Component({
  selector: 'app-edit-page',
  imports: [AddFieldDialog, ConflictReview, EditOutline, EditSectionView, Icon, IdentitySection, LeaveDialog, RouterLink],
  providers: [
    provideFieldTypes(),
    { provide: EditContext, useExisting: forwardRef(() => EditPage) },
    { provide: RecordContext, useExisting: forwardRef(() => EditPage) },
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './edit-page.html',
  host: { '(window:beforeunload)': 'beforeUnload($event)' },
})
export class EditPage extends EditContext implements RecordContext, UnsavedWork {
  private readonly document = inject(DOCUMENT);
  private readonly title = inject(Title);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);
  private readonly router = inject(Router);
  private readonly auth = inject(AuthService);
  private readonly records = inject(RecordsService);
  private readonly secretValues = inject(SecretsService);
  private readonly toasts = inject(ToastService);
  private readonly now = inject(CLOCK);
  protected readonly types = inject(FIELD_TYPE_REGISTRY);
  private readonly leaveDialog = viewChild(LeaveDialog);

  /** From the route: the record's id, and whether it is a system or a component. */
  readonly id = input.required<string>();
  readonly kind = input.required<RecordKind>();

  protected readonly read = httpResource<RecordResponse>(() => `${apiBase}/${this.kind() === 'system' ? 'systems' : 'components'}/${encodeURIComponent(this.id())}`);

  /** A component's system: its class, and its owner when the component has none. */
  protected readonly systemRead = httpResource<RecordResponse>(() => {
    const record = this.read.hasValue() ? this.read.value() : undefined;
    return record?.kind === 'component' && record.systemId ? `${apiBase}/systems/${record.systemId}` : undefined;
  });

  private readonly files = httpResource<Attachment[]>(() => `${apiBase}/records/${encodeURIComponent(this.id())}/attachments`);

  /** The record as it was read or last saved: what the draft is compared with, and the stamp the save sends. */
  protected readonly baseline = signal<RecordResponse | null>(null);

  /** The draft of the baseline: unsaved changes are the draft's differences from it. */
  private readonly start = signal<RecordDraft>(EMPTY);

  /** The record as the person is changing it. */
  protected readonly draft = signal<RecordDraft>(EMPTY);

  /** The API's problems from the last refused save, each on its field until its value changes. */
  private readonly placed = signal<readonly PlacedError[]>([]);

  /** The page's form: signal forms over the draft. The API's problems are its only errors (the server is the judge). */
  protected readonly form = form(this.draft, (root) => validateTree(root, ({ fieldTree }) => standing(fieldTree, this.placed())));

  readonly secrets = new PendingSecrets();
  readonly recordId = computed(() => this.id());
  readonly recordName = computed(() => this.baseline()?.name ?? '');
  private readonly uploadQueue = inject(UploadQueue);

  /** How many files are still on their way into this record's attachment fields: saving waits for them. */
  protected readonly fieldUploads = computed(
    () => this.uploadQueue.uploads().filter((u) => u.recordId === this.id() && u.target !== null && (u.state === 'up' || u.state === 'waiting')).length,
  );
  protected readonly waitText = computed(() => `Wait for ${this.fieldUploads() === 1 ? '1 upload' : this.fieldUploads() + ' uploads'} to finish, then save.`);
  readonly attachments = computed(() => (this.files.hasValue() ? this.files.value() : []));
  protected readonly identityKey = IDENTITY.key;

  /** Opened straight after a template update whose values break the new rules: those values are marked. */
  protected readonly upgraded = signal(inject(Handover).take<UpgradeOutcome>(inject(ActivatedRoute).snapshot.paramMap.get('id'), 'upgraded'));
  protected readonly countWord = countWord;

  /** "Contract number (NW-22-0193) and License model": the values a template update moved. */
  protected readonly movedText = computed(() => {
    const moved = (this.upgraded()?.moved ?? []).map((m) => (m.value ? `${m.label} (${m.value})` : m.label));
    return moved.length <= 1 ? (moved[0] ?? '') : `${moved.slice(0, -1).join(', ')} and ${moved.at(-1)}`;
  });

  /** Opened straight after Create (the create dialog says so): the page says the record is new. */
  protected readonly created = signal(inject(Handover).take<boolean>(inject(ActivatedRoute).snapshot.paramMap.get('id'), 'created') === true);

  protected readonly saving = signal(false);
  protected readonly failure = signal<Failure | null>(null);
  protected readonly changesOpen = signal(false);

  /** Someone else saved the record while the person was editing (a 409 with the current stamp): what they saved. */
  protected readonly conflict = signal<RecordResponse | null>(null);

  /** Whether the conflict's notice is shown ("Keep editing" puts it away; saving still shows their changes first). */
  protected readonly conflictNotice = signal(false);

  /** "Review their changes": theirs beside the person's own, field by field. */
  protected readonly reviewing = signal(false);

  /** When the person started editing this record ("2:06 PM"). */
  protected readonly startedAt = signal('');

  /** When the record's values were saved but a secret value wasn't: the time the record was saved. */
  protected readonly savedAt = signal<string | null>(null);

  protected readonly system = computed(() => (this.systemRead.hasValue() ? this.systemRead.value() : undefined));
  protected readonly notFound = computed(() => isNotFound(this.read.error()));
  protected readonly loadProblem = computed(() => (this.read.error() && !this.notFound() ? loadFailure(this.read.error()) : null));

  protected readonly canEdit = computed(() => {
    const roles = this.auth.user()?.roles ?? [];
    return roles.includes('Editor') || roles.includes('Administrator');
  });

  protected readonly sections = computed(() => {
    const record = this.baseline();
    return record ? editSections(record, this.draft(), this.types) : [];
  });

  /** Secret values still to send, named by their secrets as the draft has them now. */
  private readonly unsentSecrets = computed(() =>
    this.secrets.unsent().map((secret) => {
      const item = asArray(this.draft().values[secret.fieldKey]).find((value) => member(value, 'id')?.toLowerCase() === secret.valueId.toLowerCase());
      return { ...secret, name: member(item, 'name') ?? '' };
    }),
  );

  protected readonly changes = computed<Change[]>(() => changesOf(this.start(), this.draft(), this.sections(), this.unsentSecrets()));
  protected readonly dirty = computed(() => this.changes().length > 0);

  /** The API's problems still standing, named for the error summary. */
  protected readonly errors = computed<ShownError[]>(() =>
    this.form()
      .errorSummary()
      .filter(isServerError)
      .map((error) => ({ error, name: describePath(error.path, this.sections(), this.draft()) })),
  );

  /** Secrets whose new value wasn't stored. */
  protected readonly notStored = computed(() => this.unsentSecrets().filter((secret) => secret.state === 'failed'));

  /** What differs between the person's form and the record someone else saved, field by field. */
  protected readonly conflicts = computed(() => {
    const theirs = this.conflict();
    if (!theirs) {
      return [];
    }

    const theirsDraft = recordDraft(theirs, this.types);
    return differences(this.start(), this.draft(), theirsDraft, { mine: this.sections(), theirs: editSections(theirs, theirsDraft, this.types) }, this.types);
  });

  protected readonly initialsOf = initials;
  protected readonly bothChanged = computed(() => this.conflicts().filter((d) => d.changedBy === 'both').length);
  protected readonly conflictAt = computed(() => {
    const theirs = this.conflict();
    return theirs ? formatTime(new Date(theirs.updatedAt)) : '';
  });

  private readonly changedKeys = computed(() => new Set(this.changes().map((change) => change.key)));

  /** The columns changed, for Identity's "Edited" marks (the owner's name and email are one change). */
  protected readonly changedColumns = computed(() => {
    const keys = new Set(this.changes().filter((change) => change.key.startsWith('column-')).map((change) => change.key.slice('column-'.length)));
    if (keys.has('ownerName')) {
      keys.add('ownerEmail');
    }

    return keys;
  });

  /** Only secret values are left to send, after the record itself was saved: the save bar offers "Try again". */
  protected readonly secretsOnly = computed(
    () => this.savedAt() !== null && this.notStored().length > 0 && this.changes().every((change) => change.key.startsWith('secret:')),
  );

  /** Each field's marks: required, this record only, edited, and "Empty" when required and still empty. */
  protected readonly marks = computed(() => {
    const items = new Map(this.sections().flatMap((section) => section.items.map((item) => [item.field.key, item] as const)));
    const changed = this.changedKeys();
    const draft = this.draft();
    return (key: string): FieldMarks => {
      const item = items.get(key);
      const required = item?.field.required ?? false;
      return {
        required,
        local: item?.local ?? false,
        edited: changed.has(key),
        todo: required && !!item && this.isEmpty(item.field, draft.values[key]),
      };
    };
  });

  protected readonly statuses = computed(() => {
    const statuses = new Map<string, SectionStatus>();
    const errors = this.errors();
    const changes = this.changes();
    const draft = this.draft();
    statuses.set(IDENTITY.key, {
      errors: errors.filter((e) => e.name.section === IDENTITY.key).length,
      todo: [draft.name, ...(this.kind() === 'system' ? [draft.typeCode, draft.classCode] : [])].filter((value) => value.trim() === '').length,
      edited: changes.some((change) => change.section === IDENTITY.title),
      empty: false,
    });
    for (const section of this.sections()) {
      statuses.set(section.key, {
        errors: errors.filter((e) => e.name.section === section.key).length,
        todo: section.items.filter((item) => item.field.required && this.isEmpty(item.field, draft.values[item.field.key])).length,
        edited: section.items.some((item) => this.changedKeys().has(item.field.key)),
        empty: section.items.every((item) => this.isEmpty(item.field, draft.values[item.field.key])),
      });
    }

    return statuses;
  });

  protected readonly outline = computed<OutlineEntry[]>(() => [
    { key: IDENTITY.key, number: '01', title: IDENTITY.title, local: false, status: this.status(IDENTITY.key) },
    ...this.sections().map((section, index) => ({
      key: section.key,
      number: this.number(index),
      title: section.title,
      local: section.local,
      status: this.status(section.key),
    })),
  ]);

  protected readonly required = computed(() => this.sections().flatMap((s) => s.items).filter((item) => item.field.required));
  protected readonly filled = computed(() => this.required().filter((item) => !this.isEmpty(item.field, this.draft().values[item.field.key])).length);

  /** "Last saved 3 days ago by Marcus Lee", or "Created just now by Marcus Lee" for a new record. */
  protected readonly lastSaved = computed(() => {
    const record = this.baseline();
    if (!record) {
      return '';
    }

    return this.created()
      ? `Created just now by ${record.createdBy}`
      : this.upgraded()
        ? `Updated just now by ${record.updatedBy}`
        : `Last saved ${ago(-daysFrom(this.now(), record.updatedAt))} by ${record.updatedBy}`;
  });

  /** The required fields still empty, in the page's order. */
  protected readonly toFill = computed(() => this.required().filter((item) => this.isEmpty(item.field, this.draft().values[item.field.key])));

  /** What the new record's notice says about its required fields. */
  protected readonly toFillText = computed(() => {
    const name = this.baseline()?.name ?? '';
    const count = this.toFill().length;
    return count === 0
      ? 'Fill in what you know; you can save at any point.'
      : `${count === 1 ? 'One required field is' : `${NUMBERS[count] ?? count} required fields are`} empty and marked below. You can save at any point; until ${count === 1 ? 'it is' : 'they are'} filled, ${name} counts as incomplete.`;
  });

  protected readonly recordLink = computed(() => [this.kind() === 'system' ? '/systems' : '/components', this.id()]);

  /** Set when the loading heading had focus (the shell puts it there): the edit page's heading gets it once it arrives. */
  protected loadingFocused = false;

  constructor() {
    super();
    // A file an attachment field uploaded joins the record's files at once (the field takes it too).
    const stopListening = this.uploadQueue.onAdded((upload) => {
      if (upload.recordId === this.id()) {
        this.files.reload();
      }
    });
    inject(DestroyRef).onDestroy(stopListening);

    inject(DestroyRef).onDestroy(inject(UnsavedChanges).register(this));

    // The record arrives: it becomes the page's starting point (once per record; a save sets it from then on).
    effect(() => {
      const record = this.read.hasValue() ? this.read.value() : undefined;
      if (record && untracked(this.baseline)?.id !== record.id) {
        untracked(() => this.load(record));
      }
    });

    effect(() => {
      const record = this.baseline();
      if (record) {
        this.title.setTitle(`Editing ${record.name}${record.kind === 'component' ? ` · ${record.systemName}` : ''} · VITALS`);
      }
    });

    // A secret removed from the record takes its typed value with it.
    effect(() => {
      const values = this.draft().values;
      untracked(() =>
        this.secrets.keep((fieldKey, valueId) => {
          const value = values[fieldKey];
          return (Array.isArray(value) ? value : [value]).some((item) => member(item, 'id')?.toLowerCase() === valueId.toLowerCase());
        }),
      );
    });

    afterRenderEffect(() => {
      const settled = this.baseline() !== null || this.notFound() || this.loadProblem() !== null;
      if (settled && this.loadingFocused) {
        untracked(() => {
          this.loadingFocused = false;
          const active = this.document.activeElement;
          if (active === null || active === this.document.body) {
            this.host.nativeElement.querySelector<HTMLElement>('h1[data-focus]')?.focus({ preventScroll: true });
          }
        });
      }
    });
  }

  hasUnsavedChanges(): boolean {
    return this.dirty();
  }

  /** Asks before the page goes ("Leave without saving?"); true to leave. */
  confirmLeave(): Promise<boolean> {
    return this.leaveDialog()?.ask('leave') ?? Promise.resolve(!this.dirty());
  }

  /** Closing or reloading the tab with unsaved changes: the browser asks with its own words. */
  protected beforeUnload(event: BeforeUnloadEvent): void {
    if (this.dirty()) {
      event.preventDefault();
      event.returnValue = '';
    }
  }

  /** "Discard changes": after asking, the record as it was read (or last saved) comes back, and nothing is pending. */
  protected async discard(): Promise<void> {
    if (!(await (this.leaveDialog()?.ask('discard') ?? Promise.resolve(false)))) {
      return;
    }

    const record = this.baseline();
    if (record) {
      this.load(record);
    }

    this.secrets.discard();
    this.failure.set(null);
    this.savedAt.set(null);
    this.focusLater('#edit-title');
  }

  /** Makes a record the page's starting point: its draft, with nothing changed and no problems. */
  private load(record: RecordResponse): void {
    if (!this.startedAt()) {
      this.startedAt.set(formatTime(this.now()));
    }

    const draft = recordDraft(record, this.types);
    const first = this.baseline() === null;
    this.baseline.set(record);
    this.start.set(draft);
    this.draft.set(copyDraft(draft));
    this.placed.set([]);
    // The values a template update found breaking the new rules are marked, as a refused save's are.
    const upgraded = this.upgraded();
    if (first && upgraded && Object.keys(upgraded.errors).length > 0) {
      this.placed.set(placeErrors(this.form, upgraded.errors));
      this.focusLater('#errors-title');
    }
  }

  protected status(key: string): SectionStatus {
    return this.statuses().get(key) ?? { errors: 0, todo: 0, edited: false, empty: false };
  }

  /** "02" for the first section after Identity. */
  protected number(index: number): string {
    return String(index + 2).padStart(2, '0');
  }

  private isEmpty(field: { readonly type: string; readonly key: string; readonly label: string; readonly settings?: Readonly<Record<string, unknown>> | null }, value: unknown): boolean {
    return entryOf(this.types, field.type).isEmpty(cleanValue(value), field);
  }

  /** Saves the record, then any new secret values; the record's page opens when everything was stored. */
  protected async save(event?: Event): Promise<void> {
    event?.preventDefault();
    const record = this.baseline();
    if (!record || this.saving()) {
      return;
    }

    if (this.fieldUploads() > 0) {
      this.toasts.show(this.waitText());
      return;
    }

    if (this.conflict()) {
      this.review();
      return;
    }

    const count = this.changes().length;
    if (count === 0) {
      this.toasts.show('There are no changes to save.');
      return;
    }

    this.saving.set(true);
    this.failure.set(null);
    this.placed.set([]);
    this.upgraded.set(null);
    try {
      // A new secret with nothing but its value would be left out of the record, and its value would have nowhere to go.
      const nameless = this.namelessSecrets();
      if (Object.keys(nameless).length > 0) {
        this.placed.set(placeErrors(this.form, nameless));
        this.focusLater('#errors-title');
        return;
      }

      let saved = record;
      let typedSince = false;
      if (this.changes().some((change) => !change.key.startsWith('secret:'))) {
        const sending = this.draft();
        const sent = updateRequest(this.kind(), record, sending, this.types);
        try {
          saved = await this.records.update(this.kind(), this.id(), sent);
        } catch (error) {
          this.refused(error, record);
          return;
        }

        // What was typed while the save was on its way stays, as changes to the saved record.
        const later = this.draft();
        typedSince = JSON.stringify(updateRequest(this.kind(), record, later, this.types)) !== JSON.stringify(sent);
        this.load(saved);
        if (typedSince) {
          this.draft.set(typedOnto(this.draft(), sending, later));
        }
      }

      if (await this.storeSecrets(saved)) {
        this.toasts.show(`Saved ${count === 1 ? '1 change' : `${count} changes`} to ${saved.name}.${typedSince ? ' What you typed since isn’t saved yet.' : ''}`);
        if (!typedSince) {
          await this.router.navigate(this.recordLink());
        }
      } else {
        this.savedAt.set(formatTime(new Date(saved.updatedAt)));
        this.focusLater('#notstored-title');
      }
    } finally {
      this.saving.set(false);
    }
  }

  /** The new secret values whose secrets have nothing else in them yet, so a save would leave them out; by path. */
  private namelessSecrets(): Record<string, string[]> {
    const problems: Record<string, string[]> = {};
    for (const secret of this.secrets.unsent()) {
      const value = this.draft().values[secret.fieldKey];
      const item = (Array.isArray(value) ? value : [value]).find((i) => member(i, 'id')?.toLowerCase() === secret.valueId.toLowerCase());
      if (item !== undefined && cleanValue(item) === null) {
        const at = Array.isArray(value) ? `values.${secret.fieldKey}[${secret.valueId}].name` : `values.${secret.fieldKey}.name`;
        problems[at] = ['Name this secret, so its new value has somewhere to be stored.'];
      }
    }

    return problems;
  }

  /** A refused save: problems go on their fields, anything else is said at the top. The edits stay. */
  private refused(error: unknown, record: RecordResponse): void {
    const problems = validationErrors(error);
    if (problems) {
      this.placed.set(placeErrors(this.form, problems));
      this.focusLater('#errors-title');
      return;
    }

    const conflict = conflictOf(error);
    if (conflict?.stamp) {
      void this.conflictWith(record);
      return;
    }

    this.failure.set({ title: `${record.name} wasn’t saved`, text: conflict ? conflict.title : actionFailure(error, 'edit records') });
    this.focusLater('#failure-title');
  }

  /**
   * Someone else saved first: the record is read again to learn who and when (spec 2, section 3), and the page says so,
   * keeping every edit. Saving from here shows their changes first.
   */
  private async conflictWith(record: RecordResponse): Promise<void> {
    try {
      this.conflict.set(await this.records.get(this.kind(), record.id));
      this.conflictNotice.set(true);
      this.focusLater('#conflict-title');
    } catch (error) {
      this.failure.set({ title: `${record.name} wasn’t saved`, text: `Someone else saved this record while you were editing, and it couldn’t be read again: ${actionFailure(error, 'read records')}` });
      this.focusLater('#failure-title');
    }
  }

  /** "Review their changes". */
  protected review(): void {
    this.reviewing.set(true);
    this.focusLater('#review-title');
  }

  /** "Back to editing" from the review. */
  protected backToEditing(): void {
    this.reviewing.set(false);
    this.focusLater('#edit-title');
  }

  /**
   * "Save with these choices": the record someone else saved becomes the starting point, with the person's chosen
   * values on it, and that is saved with their stamp.
   */
  protected async saveChoices(choices: ReadonlyMap<string, Side>): Promise<void> {
    const theirs = this.conflict();
    if (!theirs) {
      return;
    }

    const theirsDraft = recordDraft(theirs, this.types);
    const merged = merge(this.start(), this.draft(), theirsDraft, choices);
    this.baseline.set(theirs);
    this.start.set(theirsDraft);
    this.draft.set(merged);
    this.placed.set([]);
    this.conflict.set(null);
    this.conflictNotice.set(false);
    this.reviewing.set(false);
    await this.save();
  }

  /** Sends each new secret value; true when every one was stored. One that fails stays on the page with the reason. */
  private async storeSecrets(record: RecordResponse): Promise<boolean> {
    let all = true;
    for (const secret of this.secrets.unsent()) {
      try {
        await this.secretValues.store(record.id, secret.fieldKey, secret.valueId, secret.value);
        this.secrets.stored(secret.fieldKey, secret.valueId);
      } catch (error) {
        this.secrets.failed(secret.fieldKey, secret.valueId, actionFailure(error, 'store secret values'));
        all = false;
      }
    }

    return all;
  }

  /** "Try again" for the secret values that weren't stored. */
  retrySecrets(): void {
    const record = this.baseline();
    if (!record || this.saving()) {
      return;
    }

    this.saving.set(true);
    void this.storeSecrets(record).then((all) => {
      this.saving.set(false);
      if (all) {
        this.savedAt.set(null);
        this.toasts.show('Stored the new secret value.');
      }
    });
  }

  /** "Discard the new value": forgets the secret values that weren't stored. */
  protected discardUnstored(): void {
    for (const secret of this.notStored()) {
      this.secrets.discard(secret.fieldKey, secret.valueId);
    }

    this.savedAt.set(null);
  }

  /** Goes to a section (the outline, the changes list): scrolls to it and puts focus on its title. */
  protected jump(key: string): void {
    const section = this.document.getElementById(`es-${key}`);
    section?.scrollIntoView?.({ block: 'start' });
    this.document.getElementById(`eh-${key}`)?.focus({ preventScroll: true });
  }

  /** Goes to a changed field's first input, or to its section when it has none. */
  protected goToChange(event: Event, change: Change): void {
    event.preventDefault();
    const key = change.key.startsWith('secret:') ? change.key.slice('secret:'.length).split('/')[0]! : change.key;
    const input = this.document.getElementById(`w-${key}`)?.querySelector<HTMLElement>('input, select, textarea, [contenteditable="true"], button');
    if (input) {
      input.focus();
    } else {
      this.jump(this.sections().find((section) => section.items.some((item) => item.field.key === key))?.key ?? IDENTITY.key);
    }
  }

  /** Goes to the input a problem is about (or to its field or section when it has no input of its own). */
  protected goToError(event: Event, shown: ShownError): void {
    event.preventDefault();
    const before = this.document.activeElement;
    shown.error.fieldTree().focusBoundControl();
    if (this.document.activeElement === before) {
      this.jump(shown.name.section ?? IDENTITY.key);
    }
  }

  /** Every field key the record has: a field added here needs a key of its own. */
  protected readonly fieldKeys = computed(() => {
    const record = this.baseline();
    return new Set([...(record?.layout.flatMap((s) => s.fields.map((f) => f.key)) ?? []), ...this.draft().extraFields.map((f) => f.key), ...Object.keys(this.draft().values)]);
  });

  /** Every section key the record has, its own sections with no fields included. */
  protected readonly sectionKeys = computed(() => new Set([...(this.baseline()?.layout.map((s) => s.key) ?? []), ...this.draft().extraSections.map((s) => s.key)]));

  /** Fields added on this page, which can be taken off again before saving. */
  protected readonly removable = computed(() => {
    const saved = new Set(this.baseline()?.extraFields.map((field) => field.key) ?? []);
    return (key: string) => !saved.has(key) && this.draft().extraFields.some((field) => field.key === key);
  });

  /** "Add field to this record" added a field (and maybe its section): it joins the draft, empty, and takes focus. */
  protected fieldAdded(added: AddedField): void {
    this.draft.update((draft) => ({
      ...draft,
      extraSections: added.section ? [...draft.extraSections, added.section] : draft.extraSections,
      extraFields: [...draft.extraFields, added.field],
      values: { ...draft.values, [added.field.key]: emptyValue(added.field, this.types) },
    }));
    this.focusSoon(`#w-${added.field.key} app-field-editor :is(input, select, textarea, [contenteditable="true"], button)`);
  }

  /** Takes off a field added on this page, and its section when that was added with it and is now empty. */
  protected removeField(key: string): void {
    const savedSections = new Set(this.baseline()?.extraSections.map((section) => section.key) ?? []);
    this.draft.update((draft) => {
      const field = draft.extraFields.find((f) => f.key === key);
      const extraFields = draft.extraFields.filter((f) => f.key !== key);
      const values = { ...draft.values };
      delete values[key];
      const extraSections = draft.extraSections.filter(
        (section) => savedSections.has(section.key) || section.key !== field?.section || extraFields.some((f) => f.section === section.key),
      );
      return { ...draft, extraFields, extraSections, values };
    });
    this.focusLater('.addfield');
  }

  /** "Go to the first required field" (a new record's notice). */
  protected goToFirstRequired(): void {
    const first = this.toFill()[0];
    const input = first && this.document.getElementById(`w-${first.field.key}`)?.querySelector<HTMLElement>('input, select, textarea, [contenteditable="true"], button');
    if (input) {
      input.focus();
    } else if (first) {
      this.jump(this.sections().find((section) => section.items.includes(first))?.key ?? IDENTITY.key);
    }
  }

  /** The save bar's "3 errors to fix": the list at the top. */
  protected goToSummary(event: Event): void {
    event.preventDefault();
    this.document.getElementById('err-summary')?.scrollIntoView?.({ block: 'start' });
    this.document.getElementById('errors-title')?.focus({ preventScroll: true });
  }

  /** Goes to a secret whose value wasn't stored. */
  protected goToSecret(fieldKey: string): void {
    const field = this.document.getElementById(`w-${fieldKey}`);
    const failed = field?.querySelector<HTMLElement>('.cardfield.is-failed input[id$="-value"]');
    if (failed) {
      failed.focus();
    } else {
      field?.scrollIntoView?.({ block: 'start' });
    }
  }

  private focusLater(selector: string): void {
    afterNextRender(() => this.host.nativeElement.querySelector<HTMLElement>(selector)?.focus(), { injector: this.injector });
  }

  /** Puts focus on an element once it is on the page (a new field's editor loads first). */
  private focusSoon(selector: string): void {
    afterNextRender(() => this.focusWhenThere(selector, 20), { injector: this.injector });
  }

  private focusWhenThere(selector: string, tries: number): void {
    const target = this.host.nativeElement.querySelector<HTMLElement>(selector);
    if (target) {
      target.focus();
    } else if (tries > 0) {
      setTimeout(() => this.focusWhenThere(selector, tries - 1), 25);
    }
  }
}

/** The saved record's draft with what changed between `sent` and `later` (typed while the save was on its way) put back. */
function typedOnto(saved: RecordDraft, sent: RecordDraft, later: RecordDraft): RecordDraft {
  const result = copyDraft(saved);
  for (const column of COLUMNS) {
    if (sent[column] !== later[column]) {
      result[column] = later[column];
    }
  }

  for (const key of new Set([...Object.keys(sent.values), ...Object.keys(later.values)])) {
    if (!sameValue(sent.values[key], later.values[key])) {
      result.values[key] = copyDraft(later.values[key]);
    }
  }

  if (JSON.stringify([sent.extraFields, sent.extraSections]) !== JSON.stringify([later.extraFields, later.extraSections])) {
    result.extraFields = copyDraft(later.extraFields);
    result.extraSections = copyDraft(later.extraSections);
  }

  return result;
}
