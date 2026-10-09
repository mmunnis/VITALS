import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, ElementRef, Injector, afterNextRender, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { Title } from '@angular/platform-browser';
import { Router, RouterLink } from '@angular/router';
import type { TemplateReview } from '../../api/types';
import { AuthService } from '../../auth/auth.service';
import { FIELD_TYPE_REGISTRY } from '../../fields/field-type';
import { provideFieldTypes } from '../../fields/field-types';
import { CLOCK } from '../../shared/dates';
import { Handover } from '../../shared/handover';
import { Icon } from '../../shared/icon';
import { LookupsService } from '../../shared/lookups.service';
import { conflictOf, isNotFound, loadFailure } from '../../shared/problems';
import { ToastService } from '../../shared/toast.service';
import { dayWords, timeOf } from '../admin-words';
import { firstName } from '../users-words';
import { ChangeTable } from './change-table';
import { RevPair } from './rev-pair';
import { mergeRows, reviewChanges } from './review-model';
import { byWho, unitOf } from './template-words';
import { TemplatesApi } from './templates-api';

/** What the template's page is told after a publish (`Handover`, `published`): from which version to which. */
export interface PublishedVersion {
  readonly from: number;
  readonly to: number;
}

/**
 * Review and publish (`/admin/templates/{id}/publish`; the admin screens spec 4.4 and the approved sample publish.html):
 * the template change notice of the draft against the version it starts from: what it adds, removes and changes, and
 * what each does to the records that use the template (none loses a value). Publish makes the next version; the
 * template's page then opens on its Records view. When someone else published since the draft was started, the notice
 * says so, shows what their version changed, and offers to bring it into the draft (theirs merged in, the draft's own
 * changes winning); the draft then reviews and publishes as the version after theirs.
 */
@Component({
  selector: 'app-publish-page',
  imports: [ChangeTable, Icon, RevPair, RouterLink],
  providers: [provideFieldTypes()],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './publish-page.html',
  styleUrl: './publish-page.css',
})
export class PublishPage {
  private readonly api = inject(TemplatesApi);
  private readonly router = inject(Router);
  private readonly toasts = inject(ToastService);
  private readonly handover = inject(Handover);
  private readonly lookups = inject(LookupsService);
  private readonly auth = inject(AuthService);
  private readonly now = inject(CLOCK);
  private readonly types = inject(FIELD_TYPE_REGISTRY);
  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  /** The template's id, from the route. */
  readonly id = input.required<string>();

  protected readonly review = signal<TemplateReview | null>(null);
  protected readonly failure = signal<string | null>(null);
  protected readonly missing = signal(false);
  protected readonly publishing = signal(false);
  protected readonly bringing = signal(false);
  /** Publish was refused because of the newer version (the notice says nothing was published). */
  protected readonly refused = signal(false);
  /** Someone saved the draft after this review was read: it was read again. */
  protected readonly stale = signal(false);
  /** The version just brought into the draft, and who published it. */
  protected readonly rebased = signal<{ readonly version: number; readonly who: string } | null>(null);
  /** Why the last action failed, said by the save bar. */
  protected readonly actionFailure = signal<string | null>(null);

  protected readonly unit = computed(() => unitOf(this.review()?.template.appliesTo ?? 'system'));
  protected readonly total = computed(() => this.review()?.template.records.reduce((sum, r) => sum + r.records, 0) ?? 0);
  protected readonly changes = computed(() => {
    const review = this.review();
    return review ? reviewChanges(review, { linkLabel: (code) => this.lookups.label('LinkType', code), types: this.types }) : null;
  });

  protected readonly newer = computed(() => this.review()?.newer ?? null);
  protected readonly newerRows = computed(() => {
    const review = this.review();
    return review?.newer ? mergeRows(review, review.newer, { linkLabel: (code) => this.lookups.label('LinkType', code), types: this.types }, this.publisher()) : [];
  });

  /** "Sam", or "you" when the newer version is yours. */
  protected readonly publisher = computed(() => {
    const newer = this.newer();
    if (!newer) {
      return '';
    }

    return newer.publishedBy === this.auth.user()?.displayName ? 'you' : firstName(newer.publishedBy);
  });

  /** "Sam Whitaker published version 4 at 14:20", "… on Oct 2". */
  protected readonly newerHeading = computed(() => {
    const newer = this.newer();
    if (!newer) {
      return '';
    }

    const at = new Date(newer.publishedAt);
    const day = dayWords(at, this.now());
    const by = byWho(newer.publishedBy, this.auth.user()?.displayName);
    return `${by.charAt(0).toUpperCase()}${by.slice(1)} published version ${newer.version} ${day === 'today' ? `at ${timeOf(at)}` : `on ${day}`}, after you started this draft`;
  });

  protected readonly newerWhen = computed(() => {
    const newer = this.newer();
    if (!newer) {
      return '';
    }

    const at = new Date(newer.publishedAt);
    const day = dayWords(at, this.now());
    return `Published ${day === 'today' ? `today at ${timeOf(at)}` : day}`;
  });

  /** "Vended System · draft by Marcus Lee, started Oct 1 from v3". */
  protected readonly strip = computed(() => {
    const review = this.review();
    const draft = review?.template.draft;
    if (!review || !draft) {
      return '';
    }

    const day = dayWords(new Date(draft.createdAt), this.now());
    return `${review.template.name} · draft by ${draft.createdBy}, started ${day}${review.fromVersion > 0 ? ` from v${review.fromVersion}` : ''}`;
  });

  /** Publishing is held back: someone else published since, or the draft has problems. */
  protected readonly blocked = computed(() => !!this.newer() || (this.review()?.problems.length ?? 0) > 0);

  constructor() {
    effect(() => {
      const id = this.id();
      untracked(() => void this.load(id));
    });
    const title = inject(Title);
    effect(() => {
      const name = this.review()?.template.name;
      title.setTitle(name ? `Review and publish · ${name} · VITALS` : 'Review and publish · VITALS');
    });
  }

  private async load(id: string): Promise<void> {
    try {
      this.review.set(await this.api.review(id));
      this.failure.set(null);
    } catch (error) {
      this.missing.set(isNotFound(error));
      this.failure.set(loadFailure(error));
    }
  }

  protected async reload(): Promise<void> {
    this.failure.set(null);
    await this.load(this.id());
  }

  protected async publish(): Promise<void> {
    const review = this.review();
    if (!review || this.publishing()) {
      return;
    }

    if (this.blocked()) {
      this.focus(this.newer() ? '#conflict-n' : '#problems-n');
      return;
    }

    this.publishing.set(true);
    this.actionFailure.set(null);
    try {
      await this.api.publish(this.id(), review.concurrencyStamp);
      this.handover.give(this.id(), 'published', { from: review.fromVersion, to: review.toVersion } satisfies PublishedVersion);
      void this.router.navigate(['/admin/templates', this.id()], { queryParams: { view: 'records' } });
    } catch (error) {
      await this.publishRefused(error);
    } finally {
      this.publishing.set(false);
    }
  }

  private async publishRefused(error: unknown): Promise<void> {
    const conflict = conflictOf(error);
    const invalid = error instanceof HttpErrorResponse && error.status === 400;
    if (!conflict && !invalid) {
      this.actionFailure.set(loadFailure(error));
      return;
    }

    await this.load(this.id());
    if (conflict?.stamp) {
      this.stale.set(true);
      this.focus('#stale-n');
    } else if (this.newer()) {
      this.refused.set(true);
      this.focus('#conflict-n');
    } else if (invalid) {
      this.focus('#problems-n');
    } else {
      this.actionFailure.set(conflict!.title);
    }
  }

  /** Brings the version published meanwhile into the draft, then reviews the draft again. */
  protected async bringIn(): Promise<void> {
    const review = this.review();
    const newer = this.newer();
    if (!review || !newer || this.bringing()) {
      return;
    }

    this.bringing.set(true);
    this.actionFailure.set(null);
    try {
      await this.api.bringIn(this.id(), review.concurrencyStamp, newer.version);
      const who = this.publisher();
      await this.load(this.id());
      this.refused.set(false);
      this.stale.set(false);
      this.rebased.set({ version: newer.version, who });
      this.toasts.show(`Version ${newer.version} brought into your draft. It publishes as version ${newer.version + 1}.`);
      this.focus('#rebased-n');
    } catch (error) {
      if (conflictOf(error)) {
        await this.load(this.id());
        this.focus(this.newer() ? '#conflict-n' : '#pr-title');
      } else {
        this.actionFailure.set(loadFailure(error));
      }
    } finally {
      this.bringing.set(false);
    }
  }

  protected seeTheirs(event: Event): void {
    event.preventDefault();
    this.focus('#h-newer');
  }

  private focus(selector: string): void {
    afterNextRender(
      () => {
        const target = this.host.nativeElement.querySelector<HTMLElement>(selector);
        target?.scrollIntoView?.({ block: 'start' });
        target?.focus({ preventScroll: true });
      },
      { injector: this.injector },
    );
  }
}
