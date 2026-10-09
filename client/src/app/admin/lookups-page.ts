import { HttpClient, HttpErrorResponse, httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, Injector, afterNextRender, computed, effect, inject, input, linkedSignal, signal, untracked, viewChild } from '@angular/core';
import { Title } from '@angular/platform-browser';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { type LookupList, type LookupUsage, type ReplaceLookupsRequest, apiBase } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { LeaveDialog } from '../records/edit/leave-dialog';
import { CLOCK } from '../shared/dates';
import { Icon } from '../shared/icon';
import { LookupsService } from '../shared/lookups.service';
import { actionFailure, loadFailure, validationErrors } from '../shared/problems';
import { ToastService } from '../shared/toast.service';
import { UnsavedChanges, type UnsavedWork } from '../shared/unsaved-changes';
import { CycleField } from './cycle-field';
import { LinkReads } from './link-reads';
import { LookupCats } from './lookup-cats';
import { LookupCode } from './lookup-code';
import { LookupIntro } from './lookup-intro';
import { LookupOrder } from './lookup-order';
import { LOOKUP_LISTS, type LookupRow, cycleImpact, lookupChanges, plural, rowsOf, savedWords, useWords } from './lookups-words';

/** Where new rows' keys start, apart from the saved rows'. */
const NEW_KEYS = 100_000;

/**
 * Lookups (`/admin/lookups/{list}`, the admin screens spec 3.3 and the lookups sample): one of the four lists as a
 * register, each value with its place (moved by buttons, the keyboard or dragging), its fixed code, its label, a
 * class's review cycle and what changing it does, a link type's inverse label and how it reads, how much it is used,
 * and whether it is offered. Unused values can be deleted. The whole list is saved at once with the version read;
 * someone else's save in between is a conflict to reload. Unsaved changes are listed in the save bar, and leaving asks.
 */
@Component({
  selector: 'app-lookups-page',
  imports: [CycleField, Icon, LeaveDialog, LinkReads, LookupCats, LookupCode, LookupIntro, LookupOrder, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './lookups-page.html',
  styleUrl: './lookups-page.css',
  host: { '(window:beforeunload)': 'beforeUnload($event)', '(document:pointermove)': 'dragOver($event)', '(document:pointerup)': 'dragEnd()' },
})
export class LookupsPage implements UnsavedWork {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(AuthService);
  private readonly lookups = inject(LookupsService);
  private readonly toasts = inject(ToastService);
  private readonly title = inject(Title);
  private readonly now = inject(CLOCK);
  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly leaveDialog = viewChild(LeaveDialog);

  /** The list's address name, from the route. */
  readonly list = input.required<string>();

  protected readonly info = computed(() => LOOKUP_LISTS.find((list) => list.slug === this.list()) ?? null);
  protected readonly values = httpResource<LookupList>(() => (this.info() ? `${apiBase}/lookups/${this.info()!.category}` : undefined));
  protected readonly usage = httpResource<LookupUsage>(() => (this.info() ? `${apiBase}/lookups/${this.info()!.category}/usage` : undefined));

  protected readonly saved = computed(() => (this.values.hasValue() ? rowsOf(this.values.value().values) : null));
  protected readonly rows = linkedSignal<LookupRow[] | null>(() => this.saved());
  private nextKey = NEW_KEYS;

  protected readonly saving = signal(false);
  protected readonly conflict = signal(false);
  protected readonly problem = signal<string | null>(null);
  protected readonly errors = signal<Readonly<Record<string, string>>>({});
  protected readonly changesOpen = signal(false);
  protected readonly announcement = signal('');
  private readonly dragging = signal<number | null>(null);

  protected readonly failure = computed(() => (this.values.error() ? loadFailure(this.values.error()) : null));
  protected readonly changes = computed(() => {
    const info = this.info();
    const saved = this.saved();
    const rows = this.rows();
    return info && saved && rows ? lookupChanges(saved, rows, info) : [];
  });
  protected readonly dirty = computed(() => this.changes().length > 0);
  protected readonly isClasses = computed(() => this.info()?.category === 'SystemClass');
  protected readonly isLinks = computed(() => this.info()?.category === 'LinkType');
  protected readonly strip = computed(() => (this.usage.hasValue() ? savedWords(this.usage.value().lastChange, this.auth.user()?.id, this.now()) : ''));
  protected readonly count = computed(() => {
    const rows = this.rows() ?? [];
    const off = rows.filter((row) => !row.active).length;
    return `${plural(rows.length, ['value', 'values'])}${off > 0 ? ` · ${off} not offered` : ''}`;
  });
  protected readonly addLabel = computed(() => {
    const one = this.info()?.one ?? 'value';
    return `Add ${/^[aeiou]/.test(one) ? 'an' : 'a'} ${one}`;
  });

  constructor() {
    inject(DestroyRef).onDestroy(inject(UnsavedChanges).register(this));
    // Another list opens in the same page: what was said about the last one goes.
    effect(() => {
      this.list();
      untracked(() => {
        this.conflict.set(false);
        this.problem.set(null);
        this.errors.set({});
        this.changesOpen.set(false);
        this.announcement.set('');
      });
    });
    effect(() => {
      const info = this.info();
      this.title.setTitle(info ? `${info.name} · Lookups · VITALS` : 'Lookups · VITALS');
    });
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

  /** What is saved for a row's code (null for a new row). */
  protected was(row: LookupRow): LookupRow | null {
    return row.isNew ? null : (this.saved()?.find((saved) => saved.code === row.code) ?? null);
  }

  protected changed(row: LookupRow): boolean {
    const was = this.was(row);
    return !!was && (was.label !== row.label || was.days !== row.days || was.inverse !== row.inverse || was.active !== row.active);
  }

  protected uses(row: LookupRow): number {
    if (row.isNew || !this.usage.hasValue()) {
      return 0;
    }

    return this.usage.value().values.find((value) => value.code.toLowerCase() === row.code.toLowerCase())?.uses ?? 0;
  }

  protected useText(row: LookupRow): string | null {
    const info = this.info()!;
    return this.usage.hasValue() ? useWords(this.usage.value().values.find((value) => value.code.toLowerCase() === row.code.toLowerCase()), info) : null;
  }

  protected useQuery(row: LookupRow): Record<string, string> {
    return { [this.info()!.filter!]: row.code, archived: 'true' };
  }

  protected impact(row: LookupRow) {
    const was = this.was(row);
    if (!was || !this.usage.hasValue()) {
      return null;
    }

    return cycleImpact(row.code, row.days, was.days ? Number(was.days) : null, this.usage.value().reviews, this.usage.value().today);
  }

  /** The row's name for its buttons: its label, or its code, or "the new value". */
  protected nameOf(row: LookupRow): string {
    return row.label || row.code || `the new ${this.info()?.one ?? 'value'}`;
  }

  protected error(index: number, field: string): string | null {
    return this.errors()[`values[${index}].${field}`] ?? null;
  }

  protected set(index: number, field: 'code' | 'label' | 'days' | 'inverse', value: string): void {
    if (this.saving()) {
      return;
    }

    this.rows.update((rows) => rows!.map((row, i) => (i === index ? { ...row, [field]: value } : row)));
    this.errors.update((errors) => {
      const name = `values[${index}].${field === 'days' ? 'reviewCycleDays' : field === 'inverse' ? 'inverseLabel' : field}`;
      return errors[name] ? { ...errors, [name]: '' } : errors;
    });
  }

  protected typed(index: number, field: 'code' | 'label' | 'inverse', event: Event): void {
    this.set(index, field, (event.target as HTMLInputElement).value);
  }

  protected move(index: number, by: -1 | 1): void {
    if (this.saving()) {
      return;
    }

    const rows = [...this.rows()!];
    const to = index + by;
    if (to < 0 || to >= rows.length) {
      return;
    }

    const [row] = rows.splice(index, 1);
    rows.splice(to, 0, { ...row!, moved: true });
    this.rows.set(rows);
    this.announce(row!, to, rows.length);
    afterNextRender(
      () => {
        const at = this.host.nativeElement.querySelector(`tbody tr[data-i="${to}"]`);
        const same = at?.querySelector<HTMLButtonElement>(`[data-mv="${by}"]`);
        (same && !same.disabled ? same : at?.querySelector<HTMLButtonElement>(`[data-mv="${-by}"]`))?.focus();
      },
      { injector: this.injector },
    );
  }

  protected dragStart(event: PointerEvent, index: number): void {
    event.preventDefault();
    if (!this.saving()) {
      this.dragging.set(index);
    }
  }

  protected isDragged(index: number): boolean {
    return this.dragging() === index;
  }

  protected dragOver(event: PointerEvent): void {
    const from = this.dragging();
    if (from === null) {
      return;
    }

    const over = document.elementFromPoint(event.clientX, event.clientY)?.closest<HTMLElement>('tbody tr[data-i]');
    const to = over && this.host.nativeElement.contains(over) ? Number(over.dataset['i']) : from;
    if (to !== from) {
      const rows = [...this.rows()!];
      const [row] = rows.splice(from, 1);
      rows.splice(to, 0, { ...row!, moved: true });
      this.rows.set(rows);
      this.dragging.set(to);
    }
  }

  protected dragEnd(): void {
    const at = this.dragging();
    if (at !== null) {
      this.dragging.set(null);
      this.announce(this.rows()![at]!, at, this.rows()!.length);
    }
  }

  protected toggle(index: number): void {
    if (this.saving()) {
      return;
    }

    const row = this.rows()![index]!;
    this.rows.update((rows) => rows!.map((r, i) => (i === index ? { ...r, active: !r.active } : r)));
    this.toasts.show(row.active ? `${this.nameOf(row)} won’t be offered for new records. Records that have it keep it.` : `${this.nameOf(row)} is offered again.`);
  }

  protected remove(index: number): void {
    if (this.saving()) {
      return;
    }

    const row = this.rows()![index]!;
    const rows = this.rows()!.filter((_, i) => i !== index);
    this.rows.set(rows);
    this.toasts.show(row.isNew ? 'Removed the new value.' : `${this.nameOf(row)} will be deleted when you save.`);
    const next = Math.min(index, rows.length - 1);
    this.focus(next >= 0 ? `tbody tr[data-i="${next}"] input` : '.lkadd .addfield');
  }

  protected add(): void {
    if (this.saving()) {
      return;
    }

    const info = this.info()!;
    const row: LookupRow = { key: this.nextKey++, code: '', label: '', days: info.category === 'SystemClass' ? '365' : '', inverse: '', active: true, isNew: true, moved: false };
    this.rows.update((rows) => [...rows!, row]);
    this.focus(`#code-${row.key}`);
  }

  protected discard(): void {
    this.rows.set(this.saved());
    this.errors.set({});
    this.problem.set(null);
    this.toasts.show('Changes discarded.');
  }

  protected reload(): void {
    this.conflict.set(false);
    this.problem.set(null);
    this.errors.set({});
    this.values.reload();
    this.usage.reload();
    this.toasts.show(`Reloaded the ${this.info()!.name.toLowerCase()} as they are now.`);
    this.focus('#lk-title');
  }

  protected async save(event: Event): Promise<void> {
    event.preventDefault();
    const info = this.info();
    const rows = this.rows();
    if (this.saving() || !info || !rows || !this.values.hasValue()) {
      return;
    }

    if (!this.dirty()) {
      this.toasts.show('Nothing to save.');
      return;
    }

    const incomplete = rows.find((row) => row.isNew && (!row.code.trim() || !row.label.trim()));
    if (incomplete) {
      this.toasts.show('A new value needs a code and a label.');
      this.focus(incomplete.code.trim() ? `#label-${incomplete.key}` : `#code-${incomplete.key}`);
      return;
    }

    const request: ReplaceLookupsRequest = {
      values: rows.map((row, i) => ({
        code: row.code.trim(),
        label: row.label.trim(),
        sortOrder: (i + 1) * 10,
        isActive: row.active,
        reviewCycleDays: info.category === 'SystemClass' && row.days ? Number(row.days) : null,
        inverseLabel: info.category === 'LinkType' ? row.inverse.trim() : null,
      })),
      expectedVersion: this.values.value().version,
    };
    const cycles = this.changes().some((change) => change.key.startsWith('days-'));
    this.saving.set(true);
    this.problem.set(null);
    this.errors.set({});
    try {
      const saved = await firstValueFrom(this.http.put<LookupList>(`${apiBase}/lookups/${info.category}`, request));
      this.lookups.refresh(info.category);
      if (this.info() !== info) {
        // Another list was opened while this one saved: it is saved, and this page shows the other.
        this.toasts.show(`${info.name} saved.`);
        return;
      }

      this.values.set(saved);
      this.usage.reload();
      this.toasts.show(`${info.name} saved.${cycles ? ' Review dates have moved.' : ''}`);
    } catch (error) {
      if (this.info() === info) {
        this.refused(error);
      } else {
        this.toasts.show(`The ${info.name.toLowerCase()} weren’t saved: ${actionFailure(error, 'change the lookups')}`);
      }
    } finally {
      this.saving.set(false);
    }
  }

  private refused(error: unknown): void {
    const errors = validationErrors(error);
    if (errors) {
      this.errors.set(Object.fromEntries(Object.entries(errors).map(([path, messages]) => [path, messages[0] ?? ''])));
      this.problem.set(Object.values(errors).flat().join(' '));
    } else if (error instanceof HttpErrorResponse && error.status === 409 && typeof (error.error as { currentVersion?: unknown } | null)?.currentVersion === 'number') {
      this.conflict.set(true);
      this.changesOpen.set(true);
    } else {
      this.problem.set(actionFailure(error, 'change the lookups'));
    }

    this.focus('.lknotice h2');
  }

  private announce(row: LookupRow, at: number, of: number): void {
    this.announcement.set(`Moved ${row.label || row.code} to position ${at + 1} of ${of}.`);
  }

  private focus(selector: string): void {
    afterNextRender(() => this.host.nativeElement.querySelector<HTMLElement>(selector)?.focus(), { injector: this.injector });
  }
}
