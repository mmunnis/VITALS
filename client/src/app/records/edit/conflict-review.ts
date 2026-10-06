import { ChangeDetectionStrategy, Component, ElementRef, Injector, afterNextRender, computed, effect, inject, input, output, signal, untracked } from '@angular/core';
import { initials } from '../../fields/editors/contact';
import { Icon } from '../../shared/icon';
import type { ChangedBy, Difference, Side } from './conflict';
import { type DiffPart, wordDiff } from './summaries';

/** "Five": counts as words, as the sample writes them. */
const WORDS: Readonly<Record<number, string>> = { 1: 'One field differs', 2: 'Two fields differ', 3: 'Three fields differ', 4: 'Four fields differ', 5: 'Five fields differ', 6: 'Six fields differ', 7: 'Seven fields differ', 8: 'Eight fields differ', 9: 'Nine fields differ', 10: 'Ten fields differ' };

interface Group {
  readonly changedBy: ChangedBy;
  readonly title: string;
  readonly text: string;
  readonly items: readonly Difference[];
}

/**
 * "Review their changes" (spec 2, section 3; the approved sample): someone else saved the record while the person was
 * editing, and this sets theirs beside the person's own, field by field. Fields both changed need a choice; fields only
 * one of them changed start with that one's value, and either can be switched. The words that differ are marked.
 * "Save with these choices" hands the choices to the edit page, which saves; nothing is saved before that.
 */
@Component({
  selector: 'app-conflict-review',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="review" aria-labelledby="review-title">
      <div class="review-head">
        <span class="notice__who" aria-hidden="true">{{ who() }}</span>
        <div>
          <p class="eyebrow">{{ recordName() }} · Someone else saved first</p>
          <h1 id="review-title" tabindex="-1" data-focus>Review changes</h1>
          <p>
            <strong>{{ by() }}</strong> saved {{ recordName() }} at {{ at() }}. You started editing at {{ startedAt() }}. {{ count() }} between their saved
            record and your form. Pick one value for each; nothing is saved until you choose “Save with these choices”.
          </p>
          <div class="keyline">
            <span><span class="cmpk">Theirs</span>Saved by {{ by() }} at {{ at() }}</span>
            <span><span class="cmpk cmpk--yours">Yours</span>Your form, not saved yet</span>
          </div>
        </div>
      </div>

      @for (group of groups(); track group.changedBy) {
        <section class="cmpgroup" [class.cmpgroup--decide]="group.changedBy === 'both'" [attr.aria-labelledby]="'cg-' + group.changedBy">
          <div class="cmpgroup__head">
            <h2 [id]="'cg-' + group.changedBy">{{ group.title }}</h2>
            <span class="cmpgroup__end">
              @if (group.changedBy === 'both') {
                {{ chosenCount() }} of {{ group.items.length }} chosen
              } @else if (group.changedBy === 'theirs') {
                Their values are used
              } @else {
                Your values are kept
              }
            </span>
            <p>{{ group.text }}</p>
          </div>
          @for (difference of group.items; track difference.key) {
            <fieldset class="cmp" [class.is-missing]="missing(difference)" [id]="'cmp-' + difference.key" [attr.aria-describedby]="missing(difference) ? 'cmp-' + difference.key + '-err' : null">
              <legend>
                <span class="cmp__field">{{ difference.label }}</span>
                <span class="cmp__where">{{ where(difference) }}</span>
              </legend>
              <div class="cmp__opts">
                @for (side of sides; track side) {
                  <label class="cmp__opt">
                    <input type="radio" [name]="'cmp-' + difference.key" [checked]="choices().get(difference.key) === side" (change)="choose(difference, side)" />
                    <span class="cmp__head">
                      <span class="cmpk" [class.cmpk--yours]="side === 'mine'">{{ side === 'mine' ? 'Yours' : 'Theirs' }}</span>
                      {{ headOf(difference, side) }}
                    </span>
                    <span class="cmp__val">
                      @let lines = side === 'mine' ? difference.mine : difference.theirs;
                      @if (lines.length === 0) {
                        <span class="muted">Empty</span>
                      }
                      @for (line of lines; track $index; let i = $index) {
                        <span>
                          @for (part of partsOf(difference, side, i); track $index) {
                            <span [class.diff]="part.changed">{{ part.text }}</span>
                          }
                          @if (added(difference, side, i)) {
                            {{ ' ' }}<span class="addmark">Added</span>
                          }
                        </span>
                      }
                    </span>
                    <span class="cmp__foot">
                      <span class="cmp__lamp" aria-hidden="true"></span>{{ side === 'mine' ? 'Keep yours' : 'Use theirs' }}<span class="cmp__state">Will be saved</span>
                    </span>
                  </label>
                }
              </div>
              @if (missing(difference)) {
                <p class="ferror cmp__err" [id]="'cmp-' + difference.key + '-err'"><app-icon name="alert" size="xs" /><span>Choose the value to keep.</span></p>
              }
            </fieldset>
          }
        </section>
      }

      <div class="savebar" role="region" aria-label="Save">
        <div class="savebar__status">
          @if (undecided() > 0) {
            <span class="dirty">{{ undecided() === 1 ? '1 field needs' : undecided() + ' fields need' }} your choice</span>
            <span class="muted">{{ preset() === 1 ? '1 more is' : preset() + ' more are' }} set for you</span>
          } @else {
            <span class="dirty">Every field has a value</span>
            <span class="muted">{{ differences().length === 1 ? '1 field' : differences().length + ' fields' }} to save</span>
          }
        </div>
        <div class="actions">
          <button class="btn" type="button" (click)="back.emit()">Back to editing</button>
          <button class="btn btn--primary" type="button" (click)="save()">Save with these choices</button>
        </div>
      </div>
    </section>
  `,
})
export class ConflictReview {
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);

  readonly recordName = input.required<string>();
  readonly differences = input.required<readonly Difference[]>();

  /** Who saved first, and when ("2:14 PM"); when the person started editing. */
  readonly by = input.required<string>();
  readonly at = input.required<string>();
  readonly startedAt = input.required<string>();

  readonly back = output<void>();
  readonly saved = output<ReadonlyMap<string, Side>>();

  protected readonly sides: readonly Side[] = ['theirs', 'mine'];
  protected readonly choices = signal<ReadonlyMap<string, Side>>(new Map());
  private readonly attempted = signal(false);

  protected readonly who = computed(() => initials(this.by()));
  protected readonly count = computed(() => WORDS[this.differences().length] ?? `${this.differences().length} fields differ`);

  protected readonly groups = computed<Group[]>(() => {
    const by = this.by();
    const groups: Group[] = [
      { changedBy: 'both', title: 'Changed by both of you', text: 'They and you changed these fields differently. Choose the value to keep.', items: [] },
      { changedBy: 'theirs', title: `Changed only by ${by}`, text: 'You didn’t touch these. Choose yours only to undo their change.', items: [] },
      { changedBy: 'mine', title: 'Changed only by you', text: 'They didn’t touch these fields.', items: [] },
    ];
    return groups.map((group) => ({ ...group, items: this.differences().filter((d) => d.changedBy === group.changedBy) })).filter((group) => group.items.length > 0);
  });

  protected readonly chosenCount = computed(() => this.differences().filter((d) => d.changedBy === 'both' && this.choices().has(d.key)).length);
  protected readonly undecided = computed(() => this.differences().filter((d) => !this.choices().has(d.key)).length);
  protected readonly preset = computed(() => this.differences().filter((d) => d.changedBy !== 'both').length);

  constructor() {
    // Each new set of differences starts from its defaults: theirs where only they changed, yours where only you did.
    effect(() => {
      const differences = this.differences();
      untracked(() => {
        this.choices.set(new Map(differences.filter((d) => d.changedBy !== 'both').map((d) => [d.key, d.changedBy === 'mine' ? 'mine' : 'theirs'] as const)));
        this.attempted.set(false);
      });
    });
  }

  protected where(difference: Difference): string {
    const before = difference.base.length === 1 && difference.base[0]!.length <= 80 ? difference.base[0] : difference.base.length === 0 ? 'empty' : null;
    return difference.changedBy === 'both' && before ? `${difference.section} · before either change: ${before}` : difference.section;
  }

  protected headOf(difference: Difference, side: Side): string {
    if (side === 'mine') {
      return difference.changedBy === 'theirs' ? 'Unchanged' : 'Not saved yet';
    }

    return difference.changedBy === 'mine' ? 'Unchanged' : `${this.by()} · ${this.at()}`;
  }

  /** A line of one side, with the words the other side doesn't have marked. */
  protected partsOf(difference: Difference, side: Side, index: number): DiffPart[] {
    const lines = side === 'mine' ? difference.mine : difference.theirs;
    const other = side === 'mine' ? difference.theirs : difference.mine;
    const line = lines[index]!;
    if (other.length === lines.length) {
      return wordDiff(line, other[index]!);
    }

    return [{ text: line, changed: !other.includes(line) }];
  }

  /** A line only this side has that wasn't there before: an item they (or you) added. */
  protected added(difference: Difference, side: Side, index: number): boolean {
    const lines = side === 'mine' ? difference.mine : difference.theirs;
    const other = side === 'mine' ? difference.theirs : difference.mine;
    return other.length !== lines.length && !other.includes(lines[index]!) && !difference.base.includes(lines[index]!);
  }

  protected choose(difference: Difference, side: Side): void {
    this.choices.update((choices) => new Map(choices).set(difference.key, side));
  }

  protected missing(difference: Difference): boolean {
    return this.attempted() && !this.choices().has(difference.key);
  }

  protected save(): void {
    this.attempted.set(true);
    const first = this.differences().find((d) => !this.choices().has(d.key));
    if (first) {
      afterNextRender(() => this.host.nativeElement.querySelector<HTMLInputElement>(`#cmp-${first.key} input`)?.focus(), { injector: this.injector });
      return;
    }

    this.saved.emit(this.choices());
  }
}
