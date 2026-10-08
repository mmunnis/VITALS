import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, Injector, afterNextRender, computed, inject, signal, viewChild } from '@angular/core';
import { RouterLink } from '@angular/router';
import type { ReminderSettings, ReminderSettingsRequest, SmtpSecurity, TestEmailResult } from '../api/types';
import type { Change } from '../records/edit/edit-model';
import { LeaveDialog } from '../records/edit/leave-dialog';
import { clockTime } from '../reminders/reminder-view';
import { RemindersService } from '../reminders/reminders.service';
import { CLOCK } from '../shared/dates';
import { Icon } from '../shared/icon';
import { actionFailure, loadFailure, validationErrors } from '../shared/problems';
import { UnsavedChanges, type UnsavedWork } from '../shared/unsaved-changes';
import { ReminderStatus } from './reminder-status';
import { ReminderWindows } from './reminder-windows';

/** The relay's password in the form: kept as saved, removed, or replaced with what was typed. */
type PasswordChoice = { readonly kind: 'keep' } | { readonly kind: 'remove' } | { readonly kind: 'set'; readonly value: string };

/** What the form holds; compared with the saved settings to know whether anything changed. */
interface ReminderForm {
  readonly enabled: boolean;
  readonly host: string;
  readonly port: string;
  readonly security: SmtpSecurity;
  readonly userName: string;
  readonly password: PasswordChoice;
  readonly senderName: string;
  readonly senderAddress: string;
  readonly publicBaseUrl: string;
  readonly runAt: string;
  readonly windows: readonly number[];
  readonly repeat: string;
}

type Part = Exclude<keyof ReminderForm, 'password'> | 'password';

/** Each setting: its part of the form, the name the API and the configuration use, and how the leave dialog lists it. */
const PARTS: readonly (Change & { readonly part: Part; readonly name: string; readonly config: string })[] = [
  { part: 'enabled', name: 'enabled', config: 'Reminders:Enabled', key: 'enabled', section: 'Sending', label: 'Send reminder emails' },
  { part: 'host', name: 'smtp.host', config: 'Reminders:Smtp:Host', key: 'host', section: 'Mail relay', label: 'Host' },
  { part: 'port', name: 'smtp.port', config: 'Reminders:Smtp:Port', key: 'port', section: 'Mail relay', label: 'Port' },
  { part: 'security', name: 'smtp.security', config: 'Reminders:Smtp:Security', key: 'security', section: 'Mail relay', label: 'Security' },
  { part: 'userName', name: 'smtp.userName', config: 'Reminders:Smtp:UserName', key: 'userName', section: 'Mail relay', label: 'User name' },
  { part: 'password', name: 'smtp.password', config: 'Reminders:Smtp:Password', key: 'password', section: 'Mail relay', label: 'Password' },
  { part: 'senderName', name: 'senderName', config: 'Reminders:SenderName', key: 'senderName', section: 'Sender and links', label: 'Sender name' },
  { part: 'senderAddress', name: 'senderAddress', config: 'Reminders:SenderAddress', key: 'senderAddress', section: 'Sender and links', label: 'Sender address' },
  { part: 'publicBaseUrl', name: 'publicBaseUrl', config: 'Reminders:PublicBaseUrl', key: 'publicBaseUrl', section: 'Sender and links', label: 'Public address of VITALS' },
  { part: 'runAt', name: 'runAt', config: 'Reminders:RunAt', key: 'runAt', section: 'When', label: 'Send each day at' },
  { part: 'windows', name: 'windows', config: 'Reminders:Windows', key: 'windows', section: 'When', label: 'Reminder windows' },
  { part: 'repeat', name: 'overdueRepeatDays', config: 'Reminders:OverdueRepeatDays', key: 'repeat', section: 'When', label: 'Overdue reviews' },
];

const SECURITIES: readonly { readonly value: SmtpSecurity; readonly label: string; readonly help: string }[] = [
  { value: 'none', label: 'None', help: 'Plain text. Only for a relay on the same network; usually port 25.' },
  { value: 'startTls', label: 'STARTTLS', help: 'Starts plain, then switches to encryption; usually port 587.' },
  { value: 'tls', label: 'TLS', help: 'Encrypted from the first byte; usually port 465.' },
];

function formOf(settings: ReminderSettings): ReminderForm {
  return {
    enabled: settings.enabled,
    host: settings.smtp.host ?? '',
    port: String(settings.smtp.port),
    security: settings.smtp.security,
    userName: settings.smtp.userName ?? '',
    password: { kind: 'keep' },
    senderName: settings.senderName,
    senderAddress: settings.senderAddress ?? '',
    publicBaseUrl: settings.publicBaseUrl ?? '',
    runAt: settings.runAt,
    windows: settings.windows,
    repeat: String(settings.overdueRepeatDays),
  };
}

function same(a: ReminderForm, b: ReminderForm, part: Part): boolean {
  if (part === 'windows') {
    return a.windows.join() === b.windows.join();
  }

  if (part === 'password') {
    const changes = (p: PasswordChoice) => p.kind === 'remove' || (p.kind === 'set' && p.value.length > 0);
    return !changes(a.password) && !changes(b.password);
  }

  return String(a[part]).trim() === String(b[part]).trim();
}

/**
 * The Reminder settings page (sub-project 5 spec 3 "5b"; the approved sample reminders-admin.html), for Administrators:
 * on or off, the mail relay (its password only ever "set" or not, with Change and Remove), the sender and the public
 * address, the run time, the windows and the overdue repeat, and Send a test email (to the Administrator's own address,
 * through the relay on the page, saved or not), with how reminders stand beside them. Settings the server's
 * configuration sets are read-only and say so. Saving sends every setting with the version read; unsaved changes are
 * protected as the Export theme page's are.
 */
@Component({
  selector: 'app-reminder-settings-page',
  imports: [Icon, LeaveDialog, ReminderStatus, ReminderWindows, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '(window:beforeunload)': 'beforeUnload($event)' },
  templateUrl: './reminder-settings-page.html',
  styles: `
    .spage { display: grid; grid-template-columns: minmax(0, var(--settings-form-w)) minmax(0, 1fr); gap: var(--s-6); align-items: start; }
    .sform { display: flex; flex-direction: column; gap: var(--s-5); min-width: 0; }
    .sside { position: sticky; top: calc(var(--topbar-h) + var(--s-4)); display: flex; flex-direction: column; gap: var(--s-5); min-width: 0; }
    .cfg { display: inline-flex; align-items: center; gap: var(--s-1); padding: var(--s-0) var(--s-1); border: var(--line) solid var(--c-plate-edge); border-radius: var(--r-1); background: var(--c-panel); font: 600 var(--fs-2xs)/1 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; }
    .cfgkey { font: 400 var(--fs-mono-sm)/1.4 var(--f-mono); color: var(--c-steel); overflow-wrap: anywhere; }
    .is-cfg .input { background: var(--c-panel); border-style: dashed; }
    .fgrid--port { grid-template-columns: minmax(0, 1fr) var(--port-w); }
    .rplates { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: var(--s-2); }
    .rplate { position: relative; display: flex; flex-direction: column; gap: var(--s-0); padding: var(--s-2) var(--s-3); border: var(--line) solid var(--c-steel); border-radius: var(--r-1); background: var(--c-raised); cursor: pointer; }
    .rplate input { position: absolute; opacity: 0; inset: 0; width: 100%; height: 100%; margin: 0; cursor: pointer; }
    .rplate b { display: flex; justify-content: space-between; gap: var(--s-2); font-size: var(--fs-md); font-weight: 600; }
    .rplate b::after { content: ''; width: var(--lamp); height: var(--lamp); border: var(--line) solid var(--c-steel); border-radius: var(--r-1); align-self: center; }
    .rplate small { font-size: var(--fs-xs); color: var(--c-steel); line-height: 1.35; }
    .rplate:has(input:checked) { border-color: var(--c-link); box-shadow: inset 0 0 0 var(--line) var(--c-link); background: var(--c-link-soft); }
    .rplate:has(input:checked) b::after { background: var(--c-amber); border-color: var(--c-amber-line); }
    .rplate:has(input:focus-visible) { outline: var(--line-2) solid var(--c-focus); outline-offset: var(--s-0); }
    .rplate:has(input:disabled) { cursor: default; border-style: dashed; }
    .pwset { display: flex; align-items: center; gap: var(--s-2); flex-wrap: wrap; min-height: var(--control-h); }
    .pw__state { display: inline-flex; align-items: center; gap: var(--s-2); height: var(--control-h); padding: 0 var(--s-3); border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); background: var(--c-panel); }
    .pwset .input { flex: 1 1 10rem; }
    .input--time { max-width: var(--time-w); }
    .inline-num { display: inline-flex; align-items: center; gap: var(--s-2); flex-wrap: wrap; font-size: var(--fs-md); }
    .inline-num .input { width: var(--wadd-w); text-align: right; font-variant-numeric: tabular-nums; }
    .testres { display: grid; grid-template-columns: auto minmax(0, 1fr); gap: var(--s-1) var(--s-3); padding: var(--s-3) var(--s-4); border: var(--line) solid var(--c-hairline-strong); border-left-width: var(--s-1); border-radius: var(--r-1); font-size: var(--fs-sm); }
    .testres strong { font-size: var(--fs-md); }
    .testres p + p { margin-top: var(--s-1); }
    .testres.is-ok { border-color: var(--c-go); background: var(--c-go-soft); }
    .testres.is-ok app-icon { color: var(--c-go); }
    .testres.is-fail { border-color: var(--c-red); background: var(--c-red-soft); }
    .testres.is-fail app-icon { color: var(--c-red); }
    .said { font: 400 var(--fs-mono-sm)/1.5 var(--f-mono); color: var(--c-ink); background: var(--c-raised); border: var(--line) solid var(--c-hairline); border-radius: var(--r-1); padding: var(--s-1) var(--s-2); overflow-wrap: anywhere; }
    @media (max-width: 1100px) { .spage { grid-template-columns: minmax(0, 1fr); } .sside { position: static; order: -1; } }
    @media (max-width: 700px) { .rplates { grid-template-columns: minmax(0, 1fr); } }
  `,
})
export class ReminderSettingsPage implements UnsavedWork {
  private readonly reminders = inject(RemindersService);
  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly leaveDialog = viewChild(LeaveDialog);
  private readonly now = inject(CLOCK);

  protected readonly securities = SECURITIES;
  protected readonly saved = signal<ReminderSettings | null>(null);
  private readonly savedForm = computed(() => (this.saved() ? formOf(this.saved()!) : null));
  protected readonly form = signal<ReminderForm | null>(null);
  protected readonly loadError = signal<string | null>(null);
  protected readonly saveError = signal<string | null>(null);
  protected readonly savedNote = signal(false);
  protected readonly stale = signal(false);
  protected readonly saving = signal(false);
  protected readonly testing = signal(false);
  protected readonly test = signal<TestEmailResult | null>(null);
  protected readonly testedAt = signal('');
  protected readonly testError = signal<string | null>(null);
  protected readonly errors = signal<Readonly<Record<string, string>>>({});

  /** The settings the server's configuration sets, by their API name. */
  protected readonly configured = computed(() => new Set(this.saved()?.configured ?? []));
  protected readonly configuredCount = computed(() => this.configured().size);

  protected readonly changes = computed<readonly Change[]>(() => {
    const form = this.form();
    const savedForm = this.savedForm();
    return form && savedForm ? PARTS.filter(({ part }) => !same(form, savedForm, part)) : [];
  });
  protected readonly dirty = computed(() => this.changes().length > 0);

  constructor() {
    inject(DestroyRef).onDestroy(inject(UnsavedChanges).register(this));
    void this.load();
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

  async load(): Promise<void> {
    this.loadError.set(null);
    this.saveError.set(null);
    this.stale.set(false);
    try {
      this.adopt(await this.reminders.settings());
    } catch (error) {
      this.loadError.set(loadFailure(error));
      this.focusNotice();
    }
  }

  protected locked(name: string): boolean {
    return this.configured().has(name);
  }

  protected configKey(name: string): string {
    return PARTS.find((p) => p.name === name)?.config ?? name;
  }

  protected value(event: Event): string {
    return (event.target as HTMLInputElement).value;
  }

  protected set<K extends keyof ReminderForm>(key: K, value: ReminderForm[K]): void {
    this.form.update((form) => (form ? { ...form, [key]: value } : form));
    const name = PARTS.find((p) => p.part === key)?.name ?? key;
    this.errors.update((errors) => ({ ...errors, [name]: '' }));
    this.savedNote.set(false);
  }

  protected toggle(): void {
    if (!this.locked('enabled')) {
      this.set('enabled', !this.form()!.enabled);
    }
  }

  protected changePassword(): void {
    this.set('password', { kind: 'set', value: '' });
    afterNextRender(() => this.host.nativeElement.querySelector<HTMLInputElement>('#pw-new')?.focus(), { injector: this.injector });
  }

  protected discard(): void {
    const saved = this.saved();
    if (saved) {
      this.adopt(saved);
    }
  }

  /** The request the form makes: everything on the page, the password only when it changes. */
  private request(form: ReminderForm, version: number | null): ReminderSettingsRequest {
    const port = Number(form.port.trim());
    const repeat = Number(form.repeat.trim());
    return {
      enabled: form.enabled,
      smtp: {
        host: form.host.trim() || null,
        port: Number.isInteger(port) ? port : 0,
        security: form.security,
        userName: form.userName.trim() || null,
        password: form.password.kind === 'remove' ? '' : form.password.kind === 'set' && form.password.value ? form.password.value : null,
      },
      senderName: form.senderName.trim() || null,
      senderAddress: form.senderAddress.trim() || null,
      publicBaseUrl: form.publicBaseUrl.trim() || null,
      runAt: form.runAt || null,
      windows: [...form.windows],
      overdueRepeatDays: Number.isInteger(repeat) ? repeat : 0,
      expectedVersion: version,
    };
  }

  protected async save(event: Event): Promise<void> {
    event.preventDefault();
    const form = this.form();
    const saved = this.saved();
    if (this.saving() || !form || !saved) {
      return;
    }

    this.saving.set(true);
    this.saveError.set(null);
    this.savedNote.set(false);
    try {
      this.adopt(await this.reminders.saveSettings(this.request(form, saved.version)));
      this.savedNote.set(true);
      this.focusNotice();
    } catch (error) {
      this.refused(error);
    } finally {
      this.saving.set(false);
    }
  }

  protected async sendTest(): Promise<void> {
    const form = this.form();
    if (this.testing() || !form) {
      return;
    }

    this.testing.set(true);
    this.test.set(null);
    this.testError.set(null);
    try {
      const result = await this.reminders.testEmail(this.request(form, null));
      this.testedAt.set(clockTime(this.now().toISOString()));
      this.test.set(result);
    } catch (error) {
      const errors = validationErrors(error);
      this.testError.set(errors ? Object.values(errors).flat().join(' ') : actionFailure(error, 'send a test email'));
    } finally {
      this.testing.set(false);
    }
  }

  /** The API refused the save: its reasons go to their fields, and to the notice. */
  private refused(error: unknown): void {
    const errors = validationErrors(error);
    if (errors) {
      this.errors.set(Object.fromEntries(Object.entries(errors).map(([key, messages]) => [key.replace(/\[\d+\]$/, ''), messages[0] ?? ''])));
      this.saveError.set(Object.values(errors).flat().join(' '));
    } else {
      this.stale.set(error instanceof HttpErrorResponse && error.status === 409);
      this.saveError.set(actionFailure(error, 'change the reminder settings'));
    }

    this.focusNotice();
  }

  private adopt(settings: ReminderSettings): void {
    this.saved.set(settings);
    this.form.set(formOf(settings));
    this.errors.set({});
  }

  private focusNotice(): void {
    afterNextRender(() => this.host.nativeElement.querySelector<HTMLElement>('.notices h2')?.focus(), { injector: this.injector });
  }
}
