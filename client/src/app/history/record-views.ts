import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { RouterLink } from '@angular/router';

/**
 * A record's two views under its plate (choice 1): Record, the page everyone knows, and History, with how many saves it
 * has once they are counted. The chosen view's lamp is lit, as the theme switch's is.
 */
@Component({
  selector: 'app-record-views',
  imports: [RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <nav class="rview" [attr.aria-label]="'Views of ' + name()">
      <a [routerLink]="base()" [attr.aria-current]="view() === 'record' ? 'page' : null">Record</a>
      <a [routerLink]="history()" [attr.aria-current]="view() === 'history' ? 'page' : null">
        History
        @if (count() !== null) {
          <span class="count">{{ count()!.toLocaleString('en-US') }}</span>
        }
      </a>
      @if (note()) {
        <span class="rview__note">{{ note() }}</span>
      }
    </nav>
  `,
  styles: `
    .rview { display: flex; align-items: stretch; gap: var(--s-6); border-bottom: var(--line) solid var(--c-hairline-strong); overflow-x: auto; scrollbar-width: none; }
    a { display: inline-flex; align-items: center; gap: var(--s-2); padding: var(--s-2) 0 var(--s-3); color: var(--c-steel); text-decoration: none; white-space: nowrap; font: 700 var(--fs-lg)/1 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; }
    a::before { content: ""; width: var(--lamp); height: var(--lamp); flex: none; border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); }
    a:hover { color: var(--c-ink); }
    a[aria-current="page"] { color: var(--c-ink); box-shadow: inset 0 calc(-1 * var(--line-3)) 0 var(--c-ink); }
    a[aria-current="page"]::before { background: var(--c-amber); border-color: var(--c-amber-line); }
    .count { font-size: var(--fs-3xs); padding: var(--s-0) var(--s-1); min-width: 0; letter-spacing: 0; }
    .rview__note { margin-left: auto; align-self: center; font-size: var(--fs-sm); color: var(--c-steel); white-space: nowrap; }
    @media (max-width: 900px) { .rview { gap: var(--s-5); } .rview__note { display: none; } }
    @media (max-width: 520px) { .rview { gap: var(--s-4); } a { font-size: var(--fs-md); } }
    @media (forced-colors: active) { a[aria-current="page"] { outline: var(--line-2) solid Highlight; outline-offset: calc(-1 * var(--line-2)); } }
  `,
})
export class RecordViews {
  readonly kind = input.required<'system' | 'component'>();
  readonly recordId = input.required<string>();
  readonly name = input.required<string>();
  readonly view = input.required<'record' | 'history'>();

  /** How many saves the history has; null until it is known. */
  readonly count = input<number | null>(null);

  /** What the history covers, beside the views. */
  readonly note = input<string | null>(null);

  protected readonly base = computed(() => [this.kind() === 'system' ? '/systems' : '/components', this.recordId()]);
  protected readonly history = computed(() => [...this.base(), 'history']);
}
