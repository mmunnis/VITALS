import { DOCUMENT } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { CLOCK, isoDay } from '../../shared/dates';
import { ExpiryTag } from '../../shared/expiry-tag';
import { fieldReminderLine } from '../../reminders/reminder-view';
import { Icon } from '../../shared/icon';
import type { FieldShape } from '../field-type';
import { RecordContext } from '../record-context';
import { SecretValue } from '../secret-value';
import { asArray, asRecord, member, uniqueId } from '../values';
import { expiresText } from './certificate';

interface SecretCard {
  readonly nameId: string;
  readonly id: string | null;
  readonly name: string;
  readonly usedBy: string | null;
  readonly location: string | null;
  readonly owner: string | null;
  readonly expiresOn: string | null;
  readonly expires: string | null;
  readonly hasStoredValue: boolean;
  readonly reminder: string | null;
}

/**
 * Secrets as plates: name, used by, location, owner, expiry with its days tag, and the value. The value itself is
 * never part of the record; the plate only knows whether one is stored (SecretValue). On a record page it says where its
 * reminder stands (sub-project 5b).
 */
@Component({
  selector: 'app-secret-display',
  imports: [ExpiryTag, Icon, SecretValue],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @for (secret of cards(); track secret.id ?? $index) {
      <article class="cs" [attr.aria-labelledby]="secret.nameId">
        <span class="cs__icon" aria-hidden="true"><app-icon name="key" size="md" /></span>
        <div>
          <div class="cs__top"><span class="kind">Secret</span><span class="cs__name" [id]="secret.nameId">{{ secret.name }}</span></div>
          <dl class="cs__meta">
            @if (secret.usedBy) {
              <div><dt class="label">Used by</dt><dd>{{ secret.usedBy }}</dd></div>
            }
            @if (secret.location) {
              <div><dt class="label">Location</dt><dd class="mono">{{ secret.location }}</dd></div>
            }
            @if (secret.owner) {
              <div><dt class="label">Owner</dt><dd>{{ secret.owner }}</dd></div>
            }
            @if (secret.expires) {
              <div><dt class="label">Expires</dt><dd>{{ secret.expires }}</dd></div>
            }
            @if (secret.reminder) {
              <div class="span-3"><dt class="label">Reminders</dt><dd>{{ secret.reminder }} · <button class="linkbtn" type="button" (click)="seeReminders()">See its reminders</button></dd></div>
            }
            <div class="span-3">
              <dt class="label">Value</dt>
              <dd>
                @if (secret.id; as id) {
                  <app-secret-value [fieldKey]="field().key" [valueId]="id" [name]="secret.name" [hasStoredValue]="secret.hasStoredValue" />
                } @else {
                  <span class="muted">No value stored in VITALS.</span>
                }
              </dd>
            </div>
          </dl>
        </div>
        @if (secret.expiresOn) {
          <span class="cs__tag"><app-expiry-tag [expiresOn]="secret.expiresOn" /></span>
        }
      </article>
    }
  `,
  styles: `:host { display: block; }`,
})
export class SecretDisplay {
  private readonly now = inject(CLOCK);
  private readonly context = inject(RecordContext, { optional: true });
  private readonly document = inject(DOCUMENT);

  /** One secret, or a list's secrets. */
  readonly value = input<unknown>();

  /** The record's field the secrets live in: its key addresses their stored values. */
  readonly field = input.required<FieldShape>();

  protected readonly cards = computed<SecretCard[]>(() =>
    (Array.isArray(this.value()) ? asArray(this.value()) : [this.value()])
      .filter((item) => member(item, 'name') !== null)
      .map((item) => {
        const expiresOn = member(item, 'expiresOn');
        return {
          nameId: uniqueId('secret-name'),
          id: member(item, 'id'),
          name: member(item, 'name')!,
          usedBy: member(item, 'usedBy'),
          location: member(item, 'location'),
          owner: member(item, 'owner'),
          expiresOn: expiresOn && /^\d{4}-\d{2}-\d{2}$/.test(expiresOn) ? expiresOn : null,
          expires: expiresOn ? expiresText(this.now(), expiresOn) : null,
          hasStoredValue: asRecord(item)?.['hasStoredValue'] === true,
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
