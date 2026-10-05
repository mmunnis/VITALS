import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { FieldValue } from '../fields/field-value';
import { asArray, member } from '../fields/values';
import { CLOCK, daysFrom, severityOf } from '../shared/dates';
import { Icon } from '../shared/icon';
import { LookupsService } from '../shared/lookups.service';
import { type ShownSection, listOf } from './record-layout';
import { WATCH_DAYS } from './record-plate';

/**
 * One section of the record page: its number and title, its fields in their groups, record-only fields marked "This
 * record only", and a line that offers the empty fields ("2 empty fields hidden · Show").
 */
@Component({
  selector: 'app-record-section',
  imports: [FieldValue, Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @let s = section();
    <section class="rsec" [id]="'sec-' + s.key" [attr.aria-labelledby]="'h-' + s.key">
      <div class="rsec__head">
        <span class="rsec__no">{{ number() }}</span>
        <h2 class="rsec__title" [id]="'h-' + s.key" tabindex="-1">{{ s.title }}</h2>
        @if (s.local) {
          <span class="local" title="This section was added to this record only."><app-icon name="link" size="xs" />This record only</span>
        }
        @if (servers(); as servers) {
          <span class="rsec__end">{{ servers }}</span>
        } @else if (expiring(); as expiring) {
          <span class="rsec__end">
            <span class="stag" [class.stag--crit]="expiring.critical" [class.stag--warn]="!expiring.critical"><span>{{ expiring.text }}</span></span>
          </span>
        }
      </div>
      <div class="rsec__body rsec__body--flush">
        @for (group of s.groups; track $index) {
          @switch (group.kind) {
            @case ('lead') {
              <div class="rsec__group"><div class="prose"><app-field-value [field]="group.field.field" [value]="group.field.value" /></div></div>
            }
            @case ('grid') {
              <div class="rsec__group">
                <dl class="fields">
                  @for (item of group.fields; track item.field.key) {
                    <div [class.span-2]="item.layout !== 'inline'" [class.field--local]="item.local">
                      <dt>
                        <span class="label">{{ item.field.label }}</span>
                        @if (item.local) {
                          <span class="local" title="This field was added to this record only. It is not part of the template.">This record only</span>
                        }
                      </dt>
                      <dd><app-field-value [field]="item.field" [value]="item.value" /></dd>
                    </div>
                  }
                </dl>
              </div>
            }
            @case ('block') {
              <div class="rsec__block">
                @if (group.heading || group.field.local) {
                  <h3 class="rsec__block-head label">
                    {{ group.heading ?? group.field.field.label }}
                    @if (group.field.local) {
                      <span class="local">This record only</span>
                    }
                  </h3>
                }
                <app-field-value [field]="group.field.field" [value]="group.field.value" />
              </div>
            }
          }
        }
        @if (s.empty.length > 0) {
          <div class="rsec__group">
            <dl class="fields" [id]="'empty-' + s.key" [hidden]="!showEmpty()">
              @for (item of s.empty; track item.field.key) {
                <div><dt class="label">{{ item.field.label }}</dt><dd class="muted">Empty</dd></div>
              }
            </dl>
            <p class="empty-line">
              <span>{{ emptyText() }}</span> ·
              <button class="linkbtn" type="button" [attr.aria-expanded]="showEmpty()" [attr.aria-controls]="'empty-' + s.key" (click)="showEmpty.set(!showEmpty())">
                {{ showEmpty() ? 'Hide' : 'Show' }}
              </button>
            </p>
          </div>
        }
      </div>
    </section>
  `,
})
export class RecordSection {
  private readonly lookups = inject(LookupsService);
  private readonly now = inject(CLOCK);

  readonly section = input.required<ShownSection>();

  /** "01", "02"… */
  readonly number = input.required<string>();

  protected readonly showEmpty = signal(false);

  /** For a section of servers: "5 servers in 3 environments", "1 server in Production". */
  protected readonly servers = computed(() => {
    const servers = this.shownValues('server');
    if (servers.length === 0) {
      return null;
    }

    const environments = [...new Set(servers.map((s) => member(s, 'environment')).filter((e): e is string => e !== null))];
    const count = servers.length === 1 ? '1 server' : `${servers.length} servers`;
    return environments.length === 1
      ? `${count} in ${this.lookups.label('Environment', environments[0])}`
      : environments.length > 1
        ? `${count} in ${environments.length} environments`
        : count;
  });

  /** For a section of certificates and secrets: how many have expired or expire within 30 days, coloured by the soonest. */
  protected readonly expiring = computed(() => {
    const days = [...this.shownValues('certificate'), ...this.shownValues('secret')]
      .map((item) => member(item, 'expiresOn'))
      .filter((date): date is string => date !== null && /^\d{4}-\d{2}-\d{2}$/.test(date))
      .map((date) => daysFrom(this.now(), date))
      .filter((d) => d <= WATCH_DAYS);
    if (days.length === 0) {
      return null;
    }

    return {
      text: `${days.length} ${days.length === 1 ? 'expires' : 'expire'} within ${WATCH_DAYS} days`,
      critical: severityOf(Math.min(...days)) === 'crit',
    };
  });

  /** The items of the section's lists of one type. */
  private shownValues(itemType: string): unknown[] {
    return this.section()
      .groups.flatMap((g) => (g.kind === 'block' ? [g.field] : []))
      .filter((f) => listOf(f.field, itemType))
      .flatMap((f) => [...asArray(f.value)]);
  }

  protected readonly emptyText = computed(() => {
    const count = this.section().empty.length;
    return `${count === 1 ? '1 empty field' : `${count} empty fields`} ${this.showEmpty() ? 'shown' : 'hidden'}`;
  });
}
