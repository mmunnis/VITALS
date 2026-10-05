import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { CLOCK, daysFrom, formatDay, relativeDays } from '../../shared/dates';
import type { FieldShape } from '../field-type';
import { settingsOf, text } from '../values';

/** A calendar day: "Jun 30, 2027". A watched date also says how far away it is. */
@Component({
  selector: 'app-date-display',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <span class="date">{{ shown() }}</span>
    @if (distance(); as distance) {
      <span class="muted"> · {{ distance }}</span>
    }
  `,
})
export class DateDisplay {
  private readonly now = inject(CLOCK);

  readonly value = input<unknown>();
  readonly field = input.required<FieldShape>();

  private readonly day = computed(() => {
    const value = text(this.value());
    return value && /^\d{4}-\d{2}-\d{2}$/.test(value) ? value : null;
  });

  protected readonly shown = computed(() => {
    const day = this.day();
    return day ? formatDay(day) : (text(this.value()) ?? '');
  });

  protected readonly distance = computed(() => {
    const day = this.day();
    return day && settingsOf(this.field())['watch'] === true ? relativeDays(daysFrom(this.now(), day)) : null;
  });
}
