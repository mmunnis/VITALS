import { ChangeDetectionStrategy, Component, computed, inject, input, resource } from '@angular/core';
import { AuditService } from '../audit/audit.service';
import { CLOCK } from '../shared/dates';
import { debounced } from '../shared/debounced';
import { Icon } from '../shared/icon';

const day = new Intl.DateTimeFormat('en-US', { month: 'short', day: 'numeric', year: 'numeric' });
const month = new Intl.DateTimeFormat('en-US', { month: 'short', year: 'numeric' });

/**
 * What "Keep sign-in activity for" keeps (the admin-additions sample; choices 8 and 9): before a shorter period is
 * saved, a warning that tonight's clean-up removes the activity before a day (about how many events, from
 * `GET audit/retention`) and that it can't be brought back; for a longer one, that nothing already removed comes back.
 * Then two bars against the same time: changes, kept forever, and sign-in activity, kept for the period.
 */
@Component({
  selector: 'app-keep-activity',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div aria-live="polite">
      @if (days(); as d) {
        @if (d < saved()) {
          <p class="fieldnote"><app-icon name="alert" size="xs" /><span>When you save, tonight’s clean-up removes the sign-in activity from before <b>{{ back(d) }}</b>{{ removes() === null ? '' : ': about ' + removes()!.toLocaleString('en-US') + ' ' + (removes() === 1 ? 'event' : 'events') }}. It can’t be brought back. Changes aren’t affected.</span></p>
        } @else if (d > saved()) {
          <p class="fieldnote fieldnote--plain"><app-icon name="info" size="xs" /><span>Nothing already removed comes back: activity from before {{ back(saved()) }} is gone. From now on, the clean-up keeps {{ d.toLocaleString('en-US') }} days.</span></p>
        }
      }
    </div>
    <div class="keep" role="img" [attr.aria-label]="description()">
      <div class="keep__row" aria-hidden="true">
        <span class="keep__k">Changes</span><span class="keep__bar"><i [style.--keep]="1"></i></span>
        <span class="keep__v"><b>Kept forever</b>@if (first()) {<small>Back to {{ first() }}</small>}</span>
      </div>
      <div class="keep__row" aria-hidden="true">
        <span class="keep__k">Sign-in activity</span><span class="keep__bar" [class.is-new]="changed()"><i [style.--keep]="share()"></i></span>
        <span class="keep__v"><b>{{ shown().toLocaleString('en-US') }} days</b><small>{{ shown() >= span() ? 'Everything so far: the log is ' + span() + (span() === 1 ? ' day old' : ' days old') : 'Back to ' + back(shown()) + (changed() ? ', once saved' : '') }}</small></span>
      </div>
      <div class="keep__axis" aria-hidden="true"><span></span><span><span>{{ start() }}</span><span>Today</span></span><span></span></div>
      <p class="keep__key" aria-hidden="true"><span><i></i>Kept</span><span><i class="gone"></i>Removed, or not yet recorded</span></p>
    </div>
  `,
  styles: `
    :host { display: flex; flex-direction: column; gap: var(--s-3); }
    .fieldnote { display: flex; gap: var(--s-2); align-items: flex-start; padding: var(--s-2) var(--s-3); border: var(--line) solid var(--c-amber-line); border-left-width: var(--line-3); border-radius: var(--r-1); background: var(--c-amber-soft); font-size: var(--fs-sm); }
    .fieldnote--plain { border-color: var(--c-hairline-strong); background: var(--c-panel); }
    .fieldnote b { font-weight: 600; }
    .keep { display: flex; flex-direction: column; gap: var(--s-2); padding: var(--s-3) var(--s-4); border: var(--line) solid var(--c-hairline); border-radius: var(--r-1); background: var(--c-panel); }
    .keep__row, .keep__axis { display: grid; grid-template-columns: var(--keep-k) minmax(0, 1fr) var(--keep-v); gap: var(--s-3); align-items: center; font-size: var(--fs-sm); }
    .keep__k { font: 600 var(--fs-xs)/1.2 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; }
    .keep__bar { position: relative; height: var(--keep-h); border: var(--line) solid var(--c-steel); border-radius: var(--r-1); overflow: hidden; background-color: var(--c-raised); background-image: repeating-linear-gradient(-45deg, var(--c-hairline-strong) 0 var(--line), transparent var(--line) var(--hatch)); }
    .keep__bar i { position: absolute; right: 0; top: 0; bottom: 0; width: calc(var(--keep, 1) * 100%); background: var(--c-block); transition: width var(--dur) var(--ease); }
    .keep__bar.is-new i { background: var(--c-amber); }
    .keep__v { line-height: 1.3; }
    .keep__v b { font-weight: 600; }
    .keep__v small { display: block; font-size: var(--fs-xs); color: var(--c-steel); }
    .keep__axis { font: 400 var(--fs-mono-sm)/1.2 var(--f-mono); color: var(--c-steel); }
    .keep__axis span:nth-child(2) { display: flex; justify-content: space-between; }
    .keep__key { display: flex; flex-wrap: wrap; gap: var(--s-1) var(--s-3); font-size: var(--fs-xs); color: var(--c-steel); }
    .keep__key span { display: inline-flex; align-items: center; gap: var(--s-1); }
    .keep__key i { width: var(--s-3); height: var(--s-2); border: var(--line) solid var(--c-steel); background: var(--c-block); }
    .keep__key i.gone { background-color: var(--c-raised); background-image: repeating-linear-gradient(-45deg, var(--c-hairline-strong) 0 var(--line), transparent var(--line) var(--s-1)); }
    @media (max-width: 760px) { .keep__row, .keep__axis { grid-template-columns: minmax(0, 1fr); gap: var(--s-1); } .keep__axis span:first-child, .keep__axis span:last-child { display: none; } }
    @media (prefers-reduced-motion: reduce) { .keep__bar i { transition: none; } }
    @media (forced-colors: active) { .keep__bar i, .keep__key i { forced-color-adjust: none; background: CanvasText; } }
  `,
})
export class KeepActivity {
  private readonly audit = inject(AuditService);
  private readonly now = inject(CLOCK);

  /** The period as typed, when it is one Settings takes; null otherwise. */
  readonly days = input<number | null>(null);
  /** The period saved now. */
  readonly saved = input(365);

  protected readonly shown = computed(() => this.days() ?? this.saved());
  protected readonly changed = computed(() => this.days() !== null && this.days() !== this.saved());

  /** What a shorter period would remove: asked once typing pauses. */
  private readonly asked = debounced(computed(() => (this.days() !== null && this.days()! < this.saved() ? this.days() : null)), 300);
  private readonly retention = resource({ params: () => ({ days: this.asked() ?? undefined }), loader: ({ params }) => this.audit.retention(params.days) });

  protected readonly removes = computed(() => (this.retention.hasValue() && this.retention.value().days === this.days() ? this.retention.value().removes : null));
  private readonly firstAt = computed(() => (this.retention.hasValue() && this.retention.value().firstAt ? new Date(this.retention.value().firstAt!) : null));
  protected readonly first = computed(() => (this.firstAt() ? day.format(this.firstAt()!) : null));
  protected readonly start = computed(() => month.format(this.firstAt() ?? this.now()));

  /** How many days the log goes back. */
  protected readonly span = computed(() => Math.max(1, Math.round((this.now().getTime() - (this.firstAt() ?? this.now()).getTime()) / 86_400_000)));
  protected readonly share = computed(() => Math.min(this.shown() / this.span(), 1));

  protected readonly description = computed(
    () =>
      `Changes are kept forever${this.first() ? `, back to ${this.first()}` : ''}. Sign-in activity is kept for ${this.shown().toLocaleString('en-US')} days${this.shown() >= this.span() ? ', which is everything so far.' : `, back to ${this.back(this.shown())}.`}`,
  );

  /** The day some days ago: "Oct 10, 2025". */
  protected back(days: number): string {
    const now = this.now();
    return day.format(new Date(now.getFullYear(), now.getMonth(), now.getDate() - days));
  }
}
