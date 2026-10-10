import { HttpClient, HttpErrorResponse, httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, Injector, afterNextRender, computed, inject, linkedSignal, signal, viewChild } from '@angular/core';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { type AdminOverview, type Settings, type UpdateSettingsRequest, apiBase } from '../api/types';
import { LeaveDialog } from '../records/edit/leave-dialog';
import type { Change } from '../records/edit/edit-model';
import { CLOCK } from '../shared/dates';
import { Icon } from '../shared/icon';
import { LookupsService } from '../shared/lookups.service';
import { OrganizationService } from '../shared/organization.service';
import { actionFailure, loadFailure, validationErrors } from '../shared/problems';
import { ToastService } from '../shared/toast.service';
import { UnsavedChanges, type UnsavedWork } from '../shared/unsaved-changes';
import { timeOf } from './admin-words';
import { AuditKeeps } from './audit-keeps';
import { KeepActivity } from './keep-activity';
import { OrgScenes } from './org-scenes';
import { ORGANIZATION_NAME_MAX, addressCheck, cycleCheck, defaultCycleWords, keepCheck } from './settings-words';

interface SettingsForm {
  readonly name: string;
  readonly days: string;
  readonly address: string;
  readonly keep: string;
}

type Field = keyof SettingsForm;

/** The API's names for the form's fields, and how the leave dialog lists them. */
const FIELDS: readonly { readonly field: Field; readonly api: string; readonly section: string; readonly label: string }[] = [
  { field: 'name', api: 'organizationName', section: 'Organization', label: 'Organization name' },
  { field: 'days', api: 'defaultReviewCycleDays', section: 'Reviews', label: 'Default review cycle' },
  { field: 'address', api: 'publicAddress', section: 'Email links', label: 'Public address' },
  { field: 'keep', api: 'signInRetentionDays', section: 'Audit log', label: 'Keep sign-in activity for' },
];

function formOf(settings: Settings): SettingsForm {
  return { name: settings.organizationName ?? '', days: String(settings.defaultReviewCycleDays), address: settings.publicAddress ?? '', keep: String(settings.signInRetentionDays) };
}

/**
 * Settings (`/admin/settings`, the admin screens spec 3.4 and the settings sample): the organization's name (with where
 * it appears, as typed), the default review cycle (with the classes' own), and the public address email links start
 * with (moved here from the reminder settings; read-only when the server's configuration sets it), and how long sign-in
 * activity is kept (sub-project 7: with what a shorter period removes, and what a longer one doesn't bring back). Saved with the
 * version read; someone else's save in between is a conflict to reload. Leaving with unsaved changes asks first.
 */
@Component({
  selector: 'app-settings-page',
  imports: [AuditKeeps, Icon, KeepActivity, LeaveDialog, OrgScenes, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './settings-page.html',
  styles: `
    :host { --days-w: 112px; }
    .spage { display: grid; grid-template-columns: minmax(0, var(--settings-form-w)) minmax(0, 1fr); gap: var(--s-6); align-items: start; }
    .sform { display: flex; flex-direction: column; gap: var(--s-5); min-width: 0; }
    .sside { position: sticky; top: calc(var(--topbar-h) + var(--s-4)); min-width: 0; display: flex; flex-direction: column; gap: var(--s-4); }
    .affix--days { max-width: calc(var(--days-w) + var(--s-9)); }
    .affix--days .input { text-align: right; font-variant-numeric: tabular-nums; }
    .cyclist { display: flex; flex-wrap: wrap; gap: var(--s-2); align-items: center; font-size: var(--fs-sm); color: var(--c-steel); }
    .cyclist > span { display: inline-flex; align-items: center; gap: var(--s-1); color: var(--c-ink); }
    .cyclist .cls { width: var(--icon-md); height: var(--icon-md); font-size: var(--fs-sm); }
    .linkpv { display: flex; flex-direction: column; gap: var(--s-1); padding: var(--s-2) var(--s-3); border: var(--line) solid var(--c-hairline); border-radius: var(--r-1); background: var(--c-panel); }
    .linkpv__url { font: 400 var(--fs-mono-sm)/1.5 var(--f-mono); overflow-wrap: anywhere; color: var(--c-steel); }
    .linkpv__url b { font-weight: 500; color: var(--c-ink); background: var(--c-mark-bg); box-shadow: inset 0 calc(-1 * var(--line-2)) 0 var(--c-amber); border-radius: var(--r-1); }
    .linkpv__url.is-bad b { background: var(--c-red-soft); box-shadow: inset 0 calc(-1 * var(--line-2)) 0 var(--c-red); }
    .moved, .cfg { display: inline-flex; align-items: center; gap: var(--s-1); padding: var(--s-0) var(--s-1); border: var(--line) dashed var(--c-link); border-radius: var(--r-1); background: var(--c-link-soft); color: var(--c-link); font: 600 var(--fs-2xs)/1 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; }
    .cfg { border-style: solid; border-color: var(--c-plate-edge); background: var(--c-panel); color: var(--c-ink); }
    .fwarn { display: flex; align-items: flex-start; gap: var(--s-1); font-size: var(--fs-sm); font-weight: 600; }
    .savedat { display: inline-flex; align-items: center; gap: var(--s-2); color: var(--c-steel); }
    .savedat::before { content: ''; width: var(--s-3); height: var(--s-3); flex: none; background: var(--c-go); border: var(--line) solid var(--c-go); }
    .notice__slot--line { border-color: currentColor; background: transparent; color: inherit; }
    @media (max-width: 1100px) { .spage { grid-template-columns: minmax(0, 1fr); } .sside { position: static; } }
    @media (forced-colors: active) { .linkpv__url b { forced-color-adjust: none; background: Highlight; color: HighlightText; } .savedat::before { forced-color-adjust: none; background: CanvasText; } }
  `,
  host: { '(window:beforeunload)': 'beforeUnload($event)' },
})
export class SettingsPage implements UnsavedWork {
  private readonly http = inject(HttpClient);
  private readonly lookups = inject(LookupsService);
  private readonly organization = inject(OrganizationService);
  private readonly toasts = inject(ToastService);
  private readonly now = inject(CLOCK);
  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly leaveDialog = viewChild(LeaveDialog);

  protected readonly nameMax = ORGANIZATION_NAME_MAX;
  protected readonly settings = httpResource<Settings>(() => `${apiBase}/settings`);
  /** Whether reminders are on (so the public address is needed), from the overview. */
  private readonly overview = httpResource<AdminOverview>(() => `${apiBase}/admin/overview`);

  private readonly saved = computed(() => (this.settings.hasValue() ? formOf(this.settings.value()) : null));
  protected readonly form = linkedSignal<SettingsForm | null>(() => this.saved());

  protected readonly saving = signal(false);
  protected readonly conflict = signal(false);
  protected readonly problem = signal<string | null>(null);
  /** Problems shown on their fields (after leaving the field, or saving). */
  protected readonly errors = signal<Readonly<Partial<Record<Field, string>>>>({});
  /** "today at 14:36", after a save, until the next change. */
  protected readonly savedAt = signal<string | null>(null);

  protected readonly failure = computed(() => (this.settings.error() ? loadFailure(this.settings.error()) : null));
  protected readonly configured = computed(() => this.settings.hasValue() && this.settings.value().publicAddressConfigured);
  protected readonly remindersOn = computed(() => this.overview.hasValue() && this.overview.value().reminders.enabled);
  protected readonly changes = computed<Change[]>(() => {
    const form = this.form();
    const saved = this.saved();
    return form && saved ? FIELDS.filter(({ field }) => form[field].trim() !== saved[field].trim() || (field === 'name' && form.name !== saved.name)).map(({ field, section, label }) => ({ key: field, section, label })) : [];
  });
  protected readonly dirty = computed(() => this.changes().length > 0);
  protected readonly invalid = computed(() => Object.values(this.errors()).filter((message) => !!message).length);

  protected readonly name = computed(() => this.form()?.name.trim() ?? '');
  protected readonly nameChanged = computed(() => this.name() !== (this.saved()?.name.trim() ?? ''));
  protected readonly address = computed(() => addressCheck(this.form()?.address ?? '', this.remindersOn()));
  protected readonly linkRoot = computed(() => (this.form()?.address.trim() || '…').replace(/\/$/, ''));
  protected readonly classes = computed(() => this.lookups.values('SystemClass'));

  /** "Keep sign-in activity for" as typed, when it is a period it takes; and as saved. */
  protected readonly keepDays = computed(() => {
    const keep = this.form()?.keep ?? '';
    return keepCheck(keep) ? null : Number(keep.trim().replace(/,/g, ''));
  });
  protected readonly keptDays = computed(() => (this.settings.hasValue() ? this.settings.value().signInRetentionDays : null));
  protected readonly cycleHelp = computed(() => defaultCycleWords(this.classes()));

  constructor() {
    inject(DestroyRef).onDestroy(inject(UnsavedChanges).register(this));
  }

  hasUnsavedChanges(): boolean {
    return this.dirty();
  }

  confirmLeave(): Promise<boolean> {
    return this.leaveDialog()?.ask('leave') ?? Promise.resolve(!this.hasUnsavedChanges());
  }

  protected beforeUnload(event: BeforeUnloadEvent): void {
    if (this.hasUnsavedChanges()) {
      event.preventDefault();
      event.returnValue = '';
    }
  }

  protected set(field: Field, event: Event): void {
    if (this.saving()) {
      return;
    }

    const value = (event.target as HTMLInputElement).value;
    this.form.update((form) => (form ? { ...form, [field]: value } : form));
    this.savedAt.set(null);
    if (this.errors()[field]) {
      this.check(field);
    }
  }

  /** Leaving a field checks it, as the sample does. */
  protected check(field: Field): void {
    const form = this.form();
    if (!form) {
      return;
    }

    const message =
      field === 'days' ? cycleCheck(form.days)
      : field === 'keep' ? keepCheck(form.keep)
      : field === 'address' && !this.configured() ? addressCheck(form.address, this.remindersOn()).error
      : null;
    this.errors.update((errors) => ({ ...errors, [field]: message ?? undefined }));
  }

  protected discard(): void {
    this.form.set(this.saved());
    this.errors.set({});
    this.problem.set(null);
    this.toasts.show('Changes discarded.');
    this.focus('#page-title');
  }

  protected reload(): void {
    this.conflict.set(false);
    this.problem.set(null);
    this.errors.set({});
    this.settings.reload();
    this.toasts.show('Reloaded the saved settings.');
    this.focus('#page-title');
  }

  protected async save(event: Event): Promise<void> {
    event.preventDefault();
    const form = this.form();
    if (this.saving() || !form || !this.settings.hasValue()) {
      return;
    }

    this.check('days');
    this.check('address');
    this.check('keep');
    if (this.errors().days || this.errors().address || this.errors().keep) {
      this.focus(this.errors().days ? '#days' : this.errors().address ? '#base' : '#keep');
      return;
    }

    if (!this.dirty()) {
      this.toasts.show('Nothing to save.');
      return;
    }

    const read = this.settings.value();
    const request: UpdateSettingsRequest = {
      defaultReviewCycleDays: Number(form.days.trim()),
      expiryReminderWindows: read.expiryReminderWindows,
      organizationName: form.name.trim() || null,
      publicAddress: this.configured() ? read.publicAddress : form.address.trim() || null,
      signInRetentionDays: Number(form.keep.trim().replace(/,/g, '')),
      expectedVersion: read.version,
    };
    this.saving.set(true);
    this.problem.set(null);
    try {
      const saved = await firstValueFrom(this.http.put<Settings>(`${apiBase}/settings`, request));
      this.settings.set(saved);
      this.organization.saved(saved.organizationName);
      this.savedAt.set(`today at ${timeOf(this.now())}`);
      this.toasts.show(saved.signInRetentionDays !== read.signInRetentionDays ? `Settings saved. Sign-in activity is now kept for ${saved.signInRetentionDays.toLocaleString('en-US')} days.` : 'Settings saved.');
    } catch (error) {
      this.refused(error);
    } finally {
      this.saving.set(false);
    }
  }

  private refused(error: unknown): void {
    const errors = validationErrors(error);
    if (errors) {
      this.errors.set(Object.fromEntries(FIELDS.map(({ field, api }) => [field, errors[api]?.[0]])));
      this.problem.set(Object.values(errors).flat().join(' '));
    } else if (error instanceof HttpErrorResponse && error.status === 409 && typeof (error.error as { currentVersion?: unknown } | null)?.currentVersion === 'number') {
      this.conflict.set(true);
    } else {
      this.problem.set(actionFailure(error, 'change the settings'));
    }

    this.focus('.snotice h2');
  }

  private focus(selector: string): void {
    afterNextRender(() => this.host.nativeElement.querySelector<HTMLElement>(selector)?.focus(), { injector: this.injector });
  }
}
