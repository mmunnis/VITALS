import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, Injector, PendingTasks, afterNextRender, computed, inject, input, output, signal, viewChild } from '@angular/core';
import type { RecordLookupItem } from '../api/types';
import { Icon } from './icon';
import { loadFailure } from './problems';
import { type LookupGroupKey, MIN_LOOKUP, RecordLookup, hostPlace, keyOf, kindOf, lookupGroups, placeOf } from './record-lookup';
import { uniqueId } from '../fields/values';

/** A piece of text with the part that matched marked. */
interface Marked {
  readonly before: string;
  readonly mark: string;
  readonly after: string;
}

/** Marks the first place `q` appears in `text` (ignoring case), or, with `prefix`, only when the text starts with it. */
export function marked(text: string, q: string, prefix = false): Marked {
  const at = text.toLowerCase().indexOf(q.trim().toLowerCase());
  if (q.trim() === '' || at < 0 || (prefix && at !== 0)) {
    return { before: text, mark: '', after: '' };
  }

  return { before: text.slice(0, at), mark: text.slice(at, at + q.trim().length), after: text.slice(at + q.trim().length) };
}

/** One result as the picker shows it. */
interface Option {
  readonly id: string;
  readonly item: RecordLookupItem;
  /** "Depends on" when this record is already linked to it that way. */
  readonly linked: string | null;
  readonly label: string;
}

const HINT = 'Systems and components by name or alias, databases by name, servers by host name.';

/** The groups' names in what the screen reader hears: "2 components or databases, 1 host name". */
const ONE: Readonly<Record<LookupGroupKey, string>> = { systems: 'system', components: 'component or database', hosts: 'host name' };
const MANY: Readonly<Record<LookupGroupKey, string>> = { systems: 'systems', components: 'components or databases', hosts: 'host names' };

/**
 * The record picker (spec 2 section 3, "2c"; the approved sample record-picker.html): a search box (a combobox) whose
 * results (a listbox) are grouped as systems, components and databases, and host names, each saying what it is and
 * where it sits. Up and down move through the results, Enter chooses, Escape closes them (or clears the box). The record
 * itself is left out (spec 2 section 9), whether found by name or by a host name; records already linked are tagged
 * with how. Two characters at least; each
 * search waits for typing to pause, and an answer to an older search is dropped.
 */
@Component({
  selector: 'app-record-picker',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="picker" [class.picker--pop]="pop()">
      <div class="qbox">
        <app-icon name="search" />
        <input
          #box
          class="input"
          type="text"
          role="combobox"
          aria-autocomplete="list"
          autocomplete="off"
          spellcheck="false"
          [id]="inputId()"
          [placeholder]="placeholder()"
          [value]="query()"
          [attr.aria-expanded]="expanded()"
          [attr.aria-controls]="listId"
          [attr.aria-activedescendant]="activeId()"
          [attr.aria-labelledby]="labelledBy()"
          [attr.aria-invalid]="invalid() || null"
          [attr.aria-describedby]="hintId + (describedBy() ? ' ' + describedBy() : '')"
          (input)="typed($event)"
          (keydown)="key($event)"
          (focus)="reopen()"
          (blur)="close()"
        />
        @if (query()) {
          <button class="qbox__clear" type="button" aria-label="Clear search" (click)="clear()"><app-icon name="x" size="xs" /></button>
        }
      </div>
      <p class="picker__hint" [class.is-warn]="tooShort()" [id]="hintId">{{ tooShort() ? 'Type at least 2 characters.' : hint() }}</p>
      @if (shown()) {
        <!-- A click on a result must not take focus from the box first (that would close the results). -->
        <div class="results" (mousedown)="$event.preventDefault()">
          @if (failure(); as failure) {
            <div class="results__empty" role="alert">
              <span class="slot slot--err" aria-hidden="true"><app-icon name="alert" /></span>
              <div><strong>The search didn’t work</strong><p>{{ failure }}</p><p><button class="linkbtn" type="button" (click)="search()">Try again</button></p></div>
            </div>
          } @else if (options().length === 0) {
            <div class="results__empty">
              <span class="slot" aria-hidden="true">?</span>
              <div>
                <strong>Nothing matches “{{ searched() }}”</strong>
                <p>The picker looks for:</p>
                <ul>
                  <li>systems and components by name or alias</li>
                  <li>databases by name</li>
                  <li>servers by the start of the host name, a DNS alias or a cluster’s generic host name</li>
                </ul>
                <p class="results__more">Archived records aren’t listed. Check the spelling, or try fewer letters.</p>
              </div>
            </div>
          } @else {
            <div class="results__strip" aria-hidden="true">
              <span>{{ options().length === 1 ? '1 match' : options().length + ' matches' }} for “{{ searched() }}”</span>
              <span>↑ ↓ to move · Enter to choose · Esc to close</span>
            </div>
            <div role="listbox" [id]="listId" [attr.aria-label]="'Records matching ' + searched()">
              @for (group of groups(); track group.key) {
                <div class="ogroup" role="group" [attr.aria-labelledby]="listId + '-' + group.key">
                  <div class="ogroup__k" [id]="listId + '-' + group.key">{{ group.title }} <span class="count">{{ group.options.length }}</span></div>
                  @for (option of group.options; track option.id) {
                    @let item = option.item;
                    @let key = keyOf(item);
                    <div
                      class="opt"
                      role="option"
                      [id]="option.id"
                      [class.is-active]="activeId() === option.id"
                      [attr.aria-selected]="activeId() === option.id"
                      [attr.aria-label]="option.label"
                      tabindex="-1"
                      (click)="choose(option)"
                      (keydown.enter)="choose(option)"
                      (mousemove)="hover(option)"
                    >
                      @if (key.kind === 'host') {
                        <span class="okey okey--host" aria-hidden="true"><app-icon name="server" /></span>
                      } @else {
                        <span class="okey" [class.okey--sys]="key.kind === 'sys'" [class.okey--comp]="key.kind === 'comp'" aria-hidden="true">{{ key.text }}</span>
                      }
                      <span class="opt__main">
                        @if (item.host; as host) {
                          @let name = mark(host.name, true);
                          @let place = placeOf(item);
                          <span class="opt__host">{{ name.before }}@if (name.mark) {<mark>{{ name.mark }}</mark>}{{ name.after }}</span>
                          <span class="opt__sub">{{ hostPlace(item).before }}<b>{{ hostPlace(item).strong }}</b><span class="sr-only"> ({{ place }})</span></span>
                        } @else {
                          @let name = mark(item.name);
                          <span class="opt__name">
                            {{ name.before }}@if (name.mark) {<mark>{{ name.mark }}</mark>}{{ name.after }}
                            @if (item.kind === 'component' && item.systemName) {
                              {{ ' ' }}<span class="sub">· {{ item.systemName }}</span>
                            }
                          </span>
                          @if (item.match === 'alias' && item.alias) {
                            @let alias = mark(item.alias);
                            <span class="opt__sub">Also known as <b>{{ alias.before }}@if (alias.mark) {<mark>{{ alias.mark }}</mark>}{{ alias.after }}</b></span>
                          } @else if (item.shortDescription) {
                            <span class="opt__sub">{{ item.shortDescription }}</span>
                          }
                        }
                      </span>
                      <span class="opt__end">
                        @if (!item.host) {
                          <span class="kind">{{ kindOf(item) }}</span>
                        }
                        @if (option.linked) {
                          <span class="stag stag--quiet"><span>{{ option.linked }}</span></span>
                        }
                      </span>
                    </div>
                  }
                </div>
              }
            </div>
          }
        </div>
      }
      <p class="sr-only" aria-live="polite">{{ live() }}</p>
    </div>
  `,
})
export class RecordPicker {
  private readonly lookup = inject(RecordLookup);
  private readonly injector = inject(Injector);
  private readonly pending = inject(PendingTasks);
  private readonly box = viewChild.required<ElementRef<HTMLInputElement>>('box');

  /** The record the picker is for: left out of the results. */
  readonly exclude = input<string | null>(null);

  /** Records already linked to it, by id, with how ("Depends on"): tagged so. */
  readonly linked = input<ReadonlyMap<string, string>>(new Map());

  readonly placeholder = input('Name, alias, database or host name');
  readonly hint = input(HINT);

  /** The results float over the page (in a field), rather than pushing it down (in a dialog). */
  readonly pop = input(false);

  /** The search box's id, and what labels it. */
  readonly inputId = input<string>(uniqueId('rp'));
  readonly labelledBy = input<string | null>(null);

  /** The field's own messages: the box is marked invalid and described by them. */
  readonly invalid = input(false);
  readonly describedBy = input<string | null>(null);

  /** How long typing must pause before a search, in milliseconds. */
  readonly delay = input(200);

  /** A record was chosen. */
  readonly chosen = output<RecordLookupItem>();

  protected readonly listId = uniqueId('rp-list');
  protected readonly hintId = uniqueId('rp-hint');
  protected readonly keyOf = keyOf;
  protected readonly kindOf = kindOf;
  protected readonly hostPlace = hostPlace;
  protected readonly placeOf = placeOf;

  protected readonly query = signal('');
  /** The text the results are for. */
  protected readonly searched = signal('');
  /** The answer to the last search, the record itself left out. */
  private readonly items = signal<readonly RecordLookupItem[] | null>(null);
  protected readonly failure = signal<string | null>(null);
  private readonly open = signal(false);
  protected readonly activeId = signal<string | null>(null);
  protected readonly live = signal('');

  private timer: ReturnType<typeof setTimeout> | undefined;
  private sequence = 0;

  protected readonly tooShort = computed(() => this.query().trim().length > 0 && this.query().trim().length < MIN_LOOKUP);

  protected readonly options = computed<Option[]>(() =>
    (this.items() ?? []).map((item, index) => {
      const linked = this.linked().get(item.recordId.toLowerCase()) ?? null;
      return { id: `${this.listId}-${index}`, item, linked, label: this.spoken(item, linked) };
    }),
  );

  protected readonly groups = computed(() =>
    lookupGroups(this.options().map((option) => option.item)).map((group) => ({
      ...group,
      options: this.options().filter((option) => group.items.includes(option.item)),
    })),
  );

  /** The results show while the box is open on an answered search (results, none, or a failure). */
  protected readonly shown = computed(() => this.open() && (this.items() !== null || this.failure() !== null));
  protected readonly expanded = computed(() => this.shown() && this.options().length > 0);

  constructor() {
    inject(DestroyRef).onDestroy(() => clearTimeout(this.timer));
  }

  /** Puts focus in the box, with the text it had (or another), searching again. */
  focus(text?: string): void {
    if (text !== undefined) {
      this.query.set(text);
    }

    afterNextRender(
      () => {
        this.box().nativeElement.focus();
        this.schedule(0);
      },
      { injector: this.injector },
    );
  }

  protected mark(text: string, prefix = false) {
    return marked(text, this.searched(), prefix);
  }

  protected typed(event: Event): void {
    this.query.set((event.target as HTMLInputElement).value);
    this.schedule(this.delay());
  }

  protected reopen(): void {
    if (this.items() !== null && this.query().trim() === this.searched()) {
      this.open.set(true);
    }
  }

  protected close(): void {
    this.open.set(false);
    this.activeId.set(null);
  }

  protected clear(): void {
    this.query.set('');
    this.schedule(0);
    this.box().nativeElement.focus();
  }

  protected key(event: KeyboardEvent): void {
    switch (event.key) {
      case 'ArrowDown':
      case 'ArrowUp':
        event.preventDefault();
        if (!this.open()) {
          this.reopen();
        }

        this.move(event.key === 'ArrowDown' ? 1 : -1);
        break;
      case 'Enter': {
        event.preventDefault();
        const active = this.options().find((option) => option.id === this.activeId());
        if (this.shown() && active) {
          this.choose(active);
        }

        break;
      }
      case 'Escape':
        if (this.shown()) {
          event.preventDefault();
          event.stopPropagation();
          this.close();
        } else if (this.query()) {
          event.preventDefault();
          event.stopPropagation();
          this.clear();
        }

        break;
      case 'Tab':
        this.close();
        break;
    }
  }

  protected hover(option: Option): void {
    if (this.activeId() !== option.id) {
      this.activeId.set(option.id);
    }
  }

  protected choose(option: Option): void {
    this.close();
    this.live.set(`Chosen: ${placeOf(option.item)}.`);
    this.chosen.emit(option.item);
  }

  /** Searches for what is in the box now (Try again). */
  protected search(): void {
    void this.pending.run(() => this.run(this.query().trim()));
  }

  private schedule(ms: number): void {
    clearTimeout(this.timer);
    const q = this.query().trim();
    if (q.length < MIN_LOOKUP) {
      this.sequence++;
      this.items.set(null);
      this.failure.set(null);
      this.searched.set('');
      this.close();
      this.live.set(q.length > 0 ? 'Type at least 2 characters.' : '');
      return;
    }

    this.timer = setTimeout(() => void this.pending.run(() => this.run(q)), ms);
  }

  private async run(q: string): Promise<void> {
    const ticket = ++this.sequence;
    try {
      const self = this.exclude()?.toLowerCase();
      const items = (await this.lookup.find(q)).filter((item) => item.recordId.toLowerCase() !== self);
      if (ticket !== this.sequence) {
        return;
      }

      this.searched.set(q);
      this.failure.set(null);
      this.items.set(items);
      this.activeId.set(null);
      this.open.set(true);
      const groups = lookupGroups(items);
      this.live.set(
        items.length === 0
          ? `No matches for ${q}.`
          : `${items.length === 1 ? '1 match' : `${items.length} matches`}: ${groups.map((g) => `${g.items.length} ${(g.items.length === 1 ? ONE : MANY)[g.key]}`).join(', ')}. Use the up and down arrows to move through them.`,
      );
    } catch (error) {
      if (ticket === this.sequence) {
        this.searched.set(q);
        this.items.set(null);
        this.failure.set(loadFailure(error));
        this.open.set(true);
      }
    }
  }

  private move(delta: 1 | -1): void {
    const options = this.options();
    if (options.length === 0) {
      return;
    }

    const index = options.findIndex((option) => option.id === this.activeId());
    const option = options[index < 0 ? (delta > 0 ? 0 : options.length - 1) : (index + delta + options.length) % options.length]!;
    this.activeId.set(option.id);
    afterNextRender(() => document.getElementById(option.id)?.scrollIntoView?.({ block: 'nearest' }), { injector: this.injector });
  }

  /** What a screen reader hears for a result. */
  private spoken(item: RecordLookupItem, linked: string | null): string {
    const host = item.host;
    let label =
      host ? `${host.name}, ${hostPlace(item).before}${hostPlace(item).strong}. Links to ${placeOf(item)}`
      : item.kind === 'component' ? `${item.name}, ${kindOf(item)} in ${item.systemName ?? 'its system'}`
      : `${item.name}, class ${item.classCode ?? 'not set'} ${kindOf(item).toLowerCase()}${item.match === 'alias' && item.alias ? `, also known as ${item.alias}` : ''}`;
    if (linked) {
      label += `. Already linked: ${linked}`;
    }

    return label;
  }
}
