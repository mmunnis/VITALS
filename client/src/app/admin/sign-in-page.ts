import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, Injector, afterNextRender, computed, inject, signal, viewChild } from '@angular/core';
import { RouterLink } from '@angular/router';
import type { AuthMode, SignInSettings, SignInSettingsRequest } from '../api/types';
import { AuthService } from '../auth/auth.service';
import type { Change } from '../records/edit/edit-model';
import { LeaveDialog } from '../records/edit/leave-dialog';
import { Icon } from '../shared/icon';
import { actionFailure, loadFailure, validationErrors } from '../shared/problems';
import { ToastService } from '../shared/toast.service';
import { UnsavedChanges, type UnsavedWork } from '../shared/unsaved-changes';
import { AdminIcon } from './admin-icon';
import { longDate, who } from './admin-words';
import { AllowedGroups, type GroupRow } from './allowed-groups';
import { SignInEffect } from './sign-in-effect';
import { SignInModes } from './sign-in-modes';
import { SignInSettingsService } from './sign-in-settings.service';
import { SignInStatusPlate } from './sign-in-status';
import { SignInTestButton } from './sign-in-test';
import { MODE_NAMES, groupProblem, idProblem, isEntraId } from './sign-in-words';

/** The client secret in the form: the saved one kept, or a new one pasted. */
type SecretChoice = { readonly kind: 'keep' } | { readonly kind: 'replace'; readonly value: string };

/** What the form holds; compared with the saved settings to know what changed. */
interface SignInForm {
  readonly mode: AuthMode;
  readonly tenantId: string;
  readonly tenantName: string;
  readonly clientId: string;
  readonly secret: SecretChoice;
  readonly groups: readonly GroupRow[];
}

/** Each setting: the API's name for it (errors and Configured), and how the save bar and the leave dialog name it. */
const PARTS: readonly (Change & { readonly part: keyof SignInForm; readonly name: string })[] = [
  { part: 'mode', name: 'mode', key: 'mode', section: 'Sign-in mode', label: 'Sign-in mode' },
  { part: 'tenantId', name: 'tenantId', key: 'tenantId', section: 'Microsoft Entra ID', label: 'Tenant ID' },
  { part: 'tenantName', name: 'tenantName', key: 'tenantName', section: 'Microsoft Entra ID', label: 'Tenant name' },
  { part: 'clientId', name: 'clientId', key: 'clientId', section: 'Microsoft Entra ID', label: 'Client ID' },
  { part: 'secret', name: 'clientSecret', key: 'secret', section: 'Microsoft Entra ID', label: 'Client secret' },
  { part: 'groups', name: 'allowedGroups', key: 'groups', section: 'Allowed groups', label: 'Allowed groups' },
];

function formOf(settings: SignInSettings): SignInForm {
  return {
    mode: settings.mode,
    tenantId: settings.tenantId ?? '',
    tenantName: settings.tenantName ?? '',
    clientId: settings.clientId ?? '',
    secret: { kind: 'keep' },
    groups: settings.allowedGroups.map((g) => ({ id: g.id, name: g.name ?? '', problem: null, isNew: false })),
  };
}

function same(a: SignInForm, b: SignInForm, part: keyof SignInForm): boolean {
  switch (part) {
    case 'secret':
      return !(a.secret.kind === 'replace' && a.secret.value.trim()) && !(b.secret.kind === 'replace' && b.secret.value.trim());
    case 'groups':
      return JSON.stringify(a.groups.map((g) => [g.id.trim().toLowerCase(), g.name.trim()])) === JSON.stringify(b.groups.map((g) => [g.id.trim().toLowerCase(), g.name.trim()]));
    case 'mode':
      return a.mode === b.mode;
    default:
      return a[part].trim().toLowerCase() === b[part].trim().toLowerCase();
  }
}

/**
 * The Sign-in page (`/admin/sign-in`, the SSO spec 3.2 and the approved sample admin-sign-in.html), for Administrators:
 * the mode as three plates (with what saving a new one does, or why SSO only can't be saved yet), Microsoft Entra ID
 * (tenant, a name for it, client ID, a secret never shown again, the redirect URI to copy), the allowed groups, and Test
 * the connection, beside how sign-in stands. Settings the server's configuration sets are read-only and say so. Saving
 * sends everything with the version read; unsaved changes are protected as the other settings pages' are.
 */
@Component({
  selector: 'app-sign-in-page',
  imports: [AdminIcon, AllowedGroups, Icon, LeaveDialog, RouterLink, SignInEffect, SignInModes, SignInStatusPlate, SignInTestButton],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '(window:beforeunload)': 'beforeUnload($event)' },
  templateUrl: './sign-in-page.html',
  styles: `
    :host { --guid-w: 380px; display: block; }
    .spage { display: grid; grid-template-columns: minmax(0, var(--settings-form-w)) minmax(0, 1fr); gap: var(--s-6); align-items: start; }
    .sform { display: flex; flex-direction: column; gap: var(--s-5); min-width: 0; }
    .sside { position: sticky; top: calc(var(--topbar-h) + var(--s-4)); min-width: 0; }
    .cfg, .viewonly { display: inline-flex; align-items: center; gap: var(--s-1); padding: var(--s-0) var(--s-1); border: var(--line) dashed var(--c-steel); border-radius: var(--r-1); color: var(--c-steel); font: 600 var(--fs-2xs)/1 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; }
    .cfg { border-style: solid; border-color: var(--c-plate-edge); background: var(--c-panel); color: var(--c-ink); }
    .cfgkey { font: 400 var(--fs-mono-sm)/1.4 var(--f-mono); color: var(--c-steel); overflow-wrap: anywhere; }
    .is-cfg .input { background: var(--c-panel); border-style: dashed; }
    .input--guid { max-width: var(--guid-w); }
    .pwset { display: flex; align-items: center; gap: var(--s-2); flex-wrap: wrap; min-height: var(--control-h); }
    .pwset .input { flex: 1 1 14rem; }
    .pwset .help { width: 100%; }
    .pw__state { display: inline-flex; align-items: center; gap: var(--s-2); height: var(--control-h); padding: 0 var(--s-3); border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); background: var(--c-panel); }
    .pw__when { font-size: var(--fs-sm); color: var(--c-steel); }
    .copyval { display: flex; min-width: 0; }
    .copyval .input { border-top-right-radius: 0; border-bottom-right-radius: 0; background: var(--c-panel); color: var(--c-ink); }
    .copyval .btn { border-radius: 0 var(--r-1) var(--r-1) 0; border-left: 0; height: auto; flex: none; }
    @media (max-width: 1100px) { .spage { grid-template-columns: minmax(0, 1fr); } .sside { position: static; order: -1; } }
    @media (max-width: 520px) {
      .copyval { flex-direction: column; }
      .copyval .input { border-radius: var(--r-1) var(--r-1) 0 0; }
      .copyval .btn { border-left: var(--line) solid var(--c-steel); border-top: 0; border-radius: 0 0 var(--r-1) var(--r-1); height: var(--control-h); }
    }
  `,
})
export class SignInPage implements UnsavedWork {
  private readonly settings = inject(SignInSettingsService);
  private readonly auth = inject(AuthService);
  private readonly toasts = inject(ToastService);
  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly leaveDialog = viewChild(LeaveDialog);
  private readonly effect = viewChild(SignInEffect);

  protected readonly saved = signal<SignInSettings | null>(null);
  private readonly savedForm = computed(() => (this.saved() ? formOf(this.saved()!) : null));
  protected readonly form = signal<SignInForm | null>(null);
  protected readonly loadError = signal<string | null>(null);
  protected readonly saveError = signal<string | null>(null);
  protected readonly stale = signal(false);
  protected readonly saving = signal(false);
  protected readonly errors = signal<Readonly<Record<string, string>>>({});

  /** The settings the server's configuration sets, by their API name. */
  protected readonly configured = computed(() => new Set(this.saved()?.configured ?? []));
  protected readonly configuredCount = computed(() => this.configured().size);
  protected readonly allConfigured = computed(() => PARTS.every((p) => this.configured().has(p.name)));

  protected readonly changes = computed<readonly Change[]>(() => {
    const form = this.form();
    const savedForm = this.savedForm();
    return form && savedForm ? PARTS.filter(({ part }) => !same(form, savedForm, part)) : [];
  });
  protected readonly dirty = computed(() => this.changes().length > 0);
  protected readonly changedNames = computed(() => this.changes().map((c) => c.label).join(', '));

  /** Microsoft Entra ID has what Microsoft sign-in needs: the IDs, and a secret (saved, pasted or configured). */
  protected readonly ready = computed(() => {
    const form = this.form();
    const saved = this.saved();
    if (!form || !saved) {
      return false;
    }

    const secret = this.locked('clientSecret') || (form.secret.kind === 'keep' ? saved.clientSecret.set : form.secret.value.trim().length > 0);
    return (this.locked('tenantId') || isEntraId(form.tenantId)) && (this.locked('clientId') || isEntraId(form.clientId)) && secret;
  });

  /** SSO only is chosen, and no active Administrator has signed in with Microsoft: the API would refuse it. */
  protected readonly lockedOut = computed(() => this.effect()?.lockedOut() ?? false);

  /** "Added Sep 30, 2026 by you", or where it comes from. */
  protected readonly secretWhen = computed(() => {
    const secret = this.saved()?.clientSecret;
    if (this.locked('clientSecret')) {
      return 'In the server’s configuration';
    }

    return secret?.changedAt ? `Added ${longDate(new Date(secret.changedAt))} by ${who({ byId: secret.changedById ?? null, byName: secret.changedByName ?? '' }, this.auth.user()?.id)}` : '';
  });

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
      this.adopt(await this.settings.get());
    } catch (error) {
      this.loadError.set(loadFailure(error));
      this.focusNotice();
    }
  }

  protected locked(name: string): boolean {
    return this.configured().has(name);
  }

  protected value(event: Event): string {
    return (event.target as HTMLInputElement).value;
  }

  protected set<K extends keyof SignInForm>(key: K, value: SignInForm[K]): void {
    this.form.update((form) => (form ? { ...form, [key]: value } : form));
    const name = PARTS.find((p) => p.part === key)?.name ?? key;
    this.errors.update((errors) => ({ ...errors, [name]: '' }));
  }

  /** A tenant or client ID that isn't one is said when it is left. */
  protected checkId(field: 'tenantId' | 'clientId'): void {
    const problem = idProblem(this.form()?.[field] ?? '', field);
    this.errors.update((errors) => ({ ...errors, [field]: problem ?? '' }));
  }

  protected checkGroup(index: number): void {
    this.form.update((form) => {
      if (!form) {
        return form;
      }

      const others = form.groups.filter((_, i) => i !== index).map((g) => g.id);
      return { ...form, groups: form.groups.map((g, i) => (i === index ? { ...g, problem: groupProblem(g.id, others) } : g)) };
    });
  }

  protected groupRemoved(group: GroupRow): void {
    this.toasts.show(`Removed ${group.name || 'the group'}. It leaves the list when you save.`);
  }

  protected replaceSecret(): void {
    this.set('secret', { kind: 'replace', value: '' });
    afterNextRender(() => this.host.nativeElement.querySelector<HTMLInputElement>('#secret-new')?.focus(), { injector: this.injector });
  }

  protected keepSecret(): void {
    this.set('secret', { kind: 'keep' });
  }

  protected async copyRedirect(uri: string): Promise<void> {
    try {
      await navigator.clipboard.writeText(uri);
      this.toasts.show('Copied the redirect URI.');
    } catch {
      this.toasts.show('Couldn’t copy. Select the text and copy it instead.');
    }
  }

  /** The lock-out's way out: sign out, then straight to Microsoft, back to this page. */
  protected async signInWithMicrosoft(): Promise<void> {
    await this.auth.signOut();
    this.auth.startMicrosoft('/admin/sign-in');
  }

  protected jumpToLock(event: Event): void {
    event.preventDefault();
    this.host.nativeElement.querySelector<HTMLElement>('#lock-t')?.focus();
  }

  protected discard(): void {
    const saved = this.saved();
    if (saved) {
      this.adopt(saved);
      this.toasts.show('Changes discarded.');
      this.host.nativeElement.querySelector<HTMLElement>('#page-title')?.focus();
    }
  }

  protected async save(event: Event): Promise<void> {
    event.preventDefault();
    const form = this.form();
    const saved = this.saved();
    if (this.saving() || !form || !saved) {
      return;
    }

    if (this.lockedOut()) {
      this.toasts.show('Not saved. SSO only needs an Administrator who has signed in with Microsoft.');
      this.host.nativeElement.querySelector<HTMLElement>('#lock-t')?.focus();
      return;
    }

    const checked = form.groups.map((g, i) => ({ ...g, problem: groupProblem(g.id, form.groups.filter((_, j) => j !== i).map((o) => o.id)) }));
    if (!this.locked('allowedGroups') && checked.some((g) => g.problem)) {
      this.form.set({ ...form, groups: checked });
      afterNextRender(() => this.host.nativeElement.querySelector<HTMLElement>('app-allowed-groups [aria-invalid="true"]')?.focus(), { injector: this.injector });
      return;
    }

    this.saving.set(true);
    this.saveError.set(null);
    try {
      const modeChanged = form.mode !== saved.mode;
      this.adopt(await this.settings.save(this.request(form, saved.version)));
      this.toasts.show(modeChanged ? `Saved. Sign-in is now ${MODE_NAMES[form.mode]}, on every server, from the next sign-in.` : 'Saved sign-in settings.');
    } catch (error) {
      this.refused(error);
    } finally {
      this.saving.set(false);
    }
  }

  private request(form: SignInForm, version: number): SignInSettingsRequest {
    return {
      mode: form.mode,
      tenantId: form.tenantId.trim() || null,
      tenantName: form.tenantName.trim() || null,
      clientId: form.clientId.trim() || null,
      clientSecret: form.secret.kind === 'replace' && form.secret.value.trim() ? form.secret.value : null,
      allowedGroups: form.groups.map((g) => ({ id: g.id.trim(), name: g.name.trim() || null })),
      expectedVersion: version,
    };
  }

  /** The API refused the save: its reasons go to their fields (a group's to its row), and to the notice. */
  private refused(error: unknown): void {
    const errors = validationErrors(error);
    if (errors) {
      const fields: Record<string, string> = {};
      for (const [key, messages] of Object.entries(errors)) {
        const group = /^allowedGroups\[(\d+)\]\.id$/.exec(key);
        if (group) {
          const index = Number(group[1]);
          this.form.update((form) => (form ? { ...form, groups: form.groups.map((g, i) => (i === index ? { ...g, problem: messages[0] ?? null } : g)) } : form));
        } else {
          fields[key.replace(/\[\d+\].*$/, '')] = messages[0] ?? '';
        }
      }

      this.errors.set(fields);
      this.saveError.set(Object.values(errors).flat().join(' '));
    } else {
      this.stale.set(error instanceof HttpErrorResponse && error.status === 409);
      this.saveError.set(actionFailure(error, 'change the sign-in settings'));
    }

    this.focusNotice();
  }

  private adopt(settings: SignInSettings): void {
    this.saved.set(settings);
    this.form.set(formOf(settings));
    this.errors.set({});
  }

  private focusNotice(): void {
    afterNextRender(() => this.host.nativeElement.querySelector<HTMLElement>('.notices h2')?.focus(), { injector: this.injector });
  }
}
