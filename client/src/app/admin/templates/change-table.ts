import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { Icon } from '../../shared/icon';
import type { ReviewRow } from './review-model';

const MARKS = { add: { symbol: '+', said: 'Added' }, del: { symbol: '−', said: 'Removed' }, chg: { symbol: 'Δ', said: 'Changed' } } as const;

/**
 * One table of the publish review (the template change notice's shape, from the record's "Review template update"):
 * each field's mark, name, type and place, what changed on it (before, struck, and after), and what that does.
 */
@Component({
  selector: 'app-change-table',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="rsec" [attr.aria-labelledby]="'h-' + name()">
      <div class="rsec__head">
        <h2 class="rsec__title" [id]="'h-' + name()" tabindex="-1">{{ title() }}</h2>
        <span class="count">{{ rows().length }}</span>
        @if (end(); as end) {
          <span class="rsec__end"><ng-content select="[end]" />{{ end }}</span>
        }
      </div>
      <div class="rsec__body rsec__body--flush">
        <table class="chg">
          <colgroup><col class="c-mark" /><col class="c-field" /><col /></colgroup>
          <thead>
            <tr><th scope="col"><span class="sr-only">Change</span></th><th scope="col">{{ fieldHead() }}</th><th scope="col">{{ effectHead() }}</th></tr>
          </thead>
          <tbody>
            @for (row of rows(); track row.key) {
              <tr>
                <td [class]="'mk mk--' + row.mark"><span class="mkblk" aria-hidden="true">{{ marks[row.mark].symbol }}</span><span class="sr-only">{{ marks[row.mark].said }}</span></td>
                <th scope="row">
                  <span class="chg__name">{{ row.label }}</span>
                  <span class="chg__meta">
                    <span class="tcode">{{ row.code }}</span>{{ row.meta.join(' · ') }}
                    @if (row.keyStays) {
                      {{ row.meta.length > 0 ? '·' : '' }} key <span class="mono">{{ row.key }}</span> stays
                    }
                  </span>
                  @if (row.attributes.length > 0) {
                    <dl class="attrs">
                      @for (a of row.attributes; track a.name) {
                        <dt class="label">{{ a.name }}</dt>
                        <dd>
                          <del>{{ a.before }}</del><app-icon name="arrow" size="xs" /><ins>@for (part of a.after; track $index) {@if (part.fresh) {<span class="diff">{{ part.text }}</span>} @else {{{ part.text }}}}</ins>
                        </dd>
                      }
                    </dl>
                  }
                </th>
                <td class="chg__eff">
                  @for (e of row.effects; track $index) {
                    <div class="effect">
                      <span [class]="'effect__k effect__k--' + e.kind">
                        @switch (e.kind) {
                          @case ('keep') {
                            <app-icon name="check" size="xs" />
                          }
                          @case ('move') {
                            <app-icon name="arrow" size="xs" />
                          }
                          @case ('fix') {
                            <app-icon name="alert" size="xs" />
                          }
                        }
                        {{ e.label }}
                      </span>
                      @if (e.text || e.value) {
                        <span>
                          {{ e.text }}
                          @if (e.value) {
                            <span class="val">{{ e.value }}</span>
                          }
                        </span>
                      }
                    </div>
                  }
                </td>
              </tr>
            }
          </tbody>
        </table>
      </div>
    </section>
  `,
  styles: `
    :host { display: block; }
    .chg col.c-field { width: calc(var(--col-chg-field) + var(--s-9) + var(--s-6)); }
    .chg .chg__eff .effect + .effect { margin-top: var(--s-2); }
    .rsec__title:focus { outline: none; }
  `,
})
export class ChangeTable {
  /** The table's name, for its heading's id ("added"). */
  readonly name = input.required<string>();
  readonly title = input.required<string>();
  readonly fieldHead = input.required<string>();
  readonly effectHead = input.required<string>();
  readonly rows = input.required<readonly ReviewRow[]>();
  /** What the head says at its end ("Operations, after License and contract"). */
  readonly end = input<string | null>(null);

  protected readonly marks = MARKS;
}
