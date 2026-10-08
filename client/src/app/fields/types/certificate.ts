import { DOCUMENT } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { CLOCK, daysFrom, formatDay, isoDay } from '../../shared/dates';
import { ExpiryTag } from '../../shared/expiry-tag';
import { fieldReminderLine } from '../../reminders/reminder-view';
import { Icon } from '../../shared/icon';
import type { FieldShape } from '../field-type';
import { RecordContext } from '../record-context';
import { asArray, member, uniqueId } from '../values';

/** "Oct 15, 2026 (12 days)", "Oct 3, 2026 (today)", "Sep 30, 2026 (expired)". A malformed date is shown as it is. */
export function expiresText(now: Date, day: string): string {
  if (!/^\d{4}-\d{2}-\d{2}$/.test(day)) {
    return day;
  }

  const days = daysFrom(now, day);
  return `${formatDay(day)} (${days < 0 ? 'expired' : days === 0 ? 'today' : days === 1 ? '1 day' : `${days} days`})`;
}

interface CertificateCard {
  readonly nameId: string;
  readonly subject: string;
  readonly issuer: string | null;
  readonly thumbprint: string | null;
  readonly installedOn: string | null;
  readonly expiresOn: string | null;
  readonly expires: string | null;
  readonly renewalNotes: string | null;
  readonly reminder: string | null;
}

/**
 * Certificates as plates: subject, issuer, thumbprint, where installed, expiry with its days tag, renewal notes, and on a
 * record page where its reminder stands (sub-project 5b).
 */
@Component({
  selector: 'app-certificate-display',
  imports: [ExpiryTag, Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @for (cert of cards(); track $index) {
      <article class="cs" [attr.aria-labelledby]="cert.nameId">
        <span class="cs__icon" aria-hidden="true"><app-icon name="cert" size="md" /></span>
        <div>
          <div class="cs__top"><span class="kind">Certificate</span><span class="cs__name" [id]="cert.nameId">{{ cert.subject }}</span></div>
          <dl class="cs__meta">
            @if (cert.issuer) {
              <div><dt class="label">Issuer</dt><dd>{{ cert.issuer }}</dd></div>
            }
            @if (cert.thumbprint) {
              <div><dt class="label">Thumbprint</dt><dd class="mono">{{ cert.thumbprint }}</dd></div>
            }
            @if (cert.installedOn) {
              <div><dt class="label">Installed on</dt><dd>{{ cert.installedOn }}</dd></div>
            }
            @if (cert.expires) {
              <div><dt class="label">Expires</dt><dd>{{ cert.expires }}</dd></div>
            }
            @if (cert.renewalNotes) {
              <div class="span-3"><dt class="label">Renewal</dt><dd class="pre-line">{{ cert.renewalNotes }}</dd></div>
            }
            @if (cert.reminder) {
              <div class="span-3"><dt class="label">Reminders</dt><dd>{{ cert.reminder }} · <button class="linkbtn" type="button" (click)="seeReminders()">See its reminders</button></dd></div>
            }
          </dl>
        </div>
        @if (cert.expiresOn) {
          <span class="cs__tag"><app-expiry-tag [expiresOn]="cert.expiresOn" /></span>
        }
      </article>
    }
  `,
  styles: `:host { display: block; }`,
})
export class CertificateDisplay {
  private readonly now = inject(CLOCK);
  private readonly context = inject(RecordContext, { optional: true });
  private readonly document = inject(DOCUMENT);

  /** One certificate, or a list's certificates. */
  readonly value = input<unknown>();
  readonly field = input.required<FieldShape>();

  protected readonly cards = computed<CertificateCard[]>(() =>
    (Array.isArray(this.value()) ? asArray(this.value()) : [this.value()])
      .filter((item) => member(item, 'subject') !== null)
      .map((item) => {
        const expiresOn = member(item, 'expiresOn');
        return {
          nameId: uniqueId('cert-name'),
          subject: member(item, 'subject')!,
          issuer: member(item, 'issuer'),
          thumbprint: member(item, 'thumbprint'),
          installedOn: member(item, 'installedOn'),
          expiresOn: expiresOn && /^\d{4}-\d{2}-\d{2}$/.test(expiresOn) ? expiresOn : null,
          expires: expiresOn ? expiresText(this.now(), expiresOn) : null,
          renewalNotes: member(item, 'renewalNotes'),
          reminder: fieldReminderLine(this.context?.reminders?.() ?? [], member(item, 'id'), isoDay(this.now())),
        };
      }),
  );

  /** Goes to the record's Reminders section and its heading. */
  protected seeReminders(): void {
    const section = this.document.getElementById('sec-panel-reminders');
    section?.scrollIntoView?.({ block: 'start' });
    section?.querySelector<HTMLElement>('.rsec__title')?.focus({ preventScroll: true });
  }
}
