import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { CLOCK, daysFrom, relativeDays, severityOf } from './dates';

/**
 * The days tag of a certificate, secret or watched date: a small stamped plate with its rating above the days left
 * ("WARNING 28d"), red up to 7 days or when past, amber up to 30. Screen readers hear "expires in 28 days".
 */
@Component({
  selector: 'app-expiry-tag',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <span class="dtag" [class.dtag--crit]="severity() === 'crit'" [class.dtag--warn]="severity() === 'warn'" aria-hidden="true">
      <span class="dtag__k">{{ rating() }}</span><span class="dtag__v">{{ shown() }}<small>d</small></span>
    </span>
    <span class="sr-only">{{ spoken() }}</span>
  `,
})
export class ExpiryTag {
  private readonly now = inject(CLOCK);

  /** The expiry date, "2026-10-31". */
  readonly expiresOn = input.required<string>();

  protected readonly days = computed(() => daysFrom(this.now(), this.expiresOn()));
  protected readonly severity = computed(() => severityOf(this.days()));
  protected readonly shown = computed(() => Math.abs(this.days()));
  protected readonly rating = computed(() =>
    this.days() < 0 ? 'Expired' : ({ crit: 'Critical', warn: 'Warning', upcoming: 'Upcoming', ok: 'OK' } as const)[this.severity()],
  );
  protected readonly spoken = computed(() =>
    this.days() < 0 ? `, expired ${relativeDays(this.days())}` : `, expires ${relativeDays(this.days())}`,
  );
}
