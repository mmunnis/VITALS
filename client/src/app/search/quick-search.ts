import { DOCUMENT, NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, Injector, PendingTasks, afterNextRender, computed, effect, inject, signal, viewChild } from '@angular/core';
import { Router } from '@angular/router';
import type { QuickSearchResponse } from '../api/types';
import { Icon } from '../shared/icon';
import { loadFailure } from '../shared/problems';
import { type HitView, type HostView, type KeyPlate, hitView, hostView, keyPlate } from './search-hits';
import { closeSpellings, MAX_QUERY } from './search-text';
import { SearchService } from './search.service';

/** Fewer characters ask for nothing (spec 4b: "after 2 characters"). */
export const MIN_QUICK = 2;

/** How long typing must pause before quick results are asked for, in milliseconds (spec 4b: "a short delay"). */
export const QUICK_DELAY_MS = 120;

/** One row of the dropdown: a hit (or a host), or the last row, which opens the Search page. */
interface Option {
  readonly id: string;
  readonly view: HitView;
  readonly plate: KeyPlate;
  readonly host: HostView | null;
  /** What a screen reader hears for the row. */
  readonly spoken: string;
}

interface Group {
  readonly key: 'records' | 'knowledge' | 'hosts' | 'attachments';
  readonly title: string;
  readonly total: number;
  readonly options: readonly Option[];
}

const ALL_ID = 'qr-all';

/** Fields where a keystroke is typing, so "/" and Ctrl K are left alone. */
function typingIn(target: EventTarget | null): boolean {
  const element = target as HTMLElement | null;
  if (!element || typeof element.tagName !== 'string') {
    return false;
  }

  const tag = element.tagName.toLowerCase();
  const type = (element as HTMLInputElement).type?.toLowerCase() ?? '';
  return (
    element.isContentEditable ||
    tag === 'textarea' ||
    tag === 'select' ||
    (tag === 'input' && !['checkbox', 'radio', 'button', 'submit', 'reset', 'range', 'color', 'file', 'image'].includes(type))
  );
}

/**
 * The top bar's search box (sub-project 4 spec 4b; the approved sample quick-results.html): a combobox whose listbox
 * holds up to three systems and components, knowledge entries, hosts and attachments, and always, last, a row that opens
 * the Search page. "/" or Ctrl K (⌘ K) focuses it from anywhere except while typing in a field or with a dialog open.
 * After 2 characters and a short pause it asks for quick results, dropping answers to older queries. The arrow keys move
 * through the rows, Enter opens the one selected, or the Search page when none is; Escape closes the list, then clears
 * the box. On a phone the box opens a full-screen sheet, a modal dialog with a box of its own, Cancel, and the results
 * (the page behind can't be reached; Escape or Cancel closes it). Results' text is shown as text, never as HTML.
 */
@Component({
  selector: 'app-quick-search',
  imports: [Icon, NgTemplateOutlet],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '(document:keydown)': 'shortcut($event)', '(document:mousedown)': 'outside($event)' },
  styles: `:host { display: contents; }`,
  template: `
    <form class="gsearch" role="search" aria-label="Search VITALS" #form (submit)="$event.preventDefault()">
      <div class="gsearch__bar">
        <div class="gsearch__field">
          <app-icon name="search" />
          <label class="sr-only" for="gq">Search VITALS</label>
          <input
            #box
            id="gq"
            type="search"
            role="combobox"
            aria-autocomplete="list"
            [attr.aria-controls]="sheet() ? null : 'qr-list'"
            aria-describedby="gq-hint"
            aria-keyshortcuts="/ Control+K"
            autocomplete="off"
            spellcheck="false"
            [attr.maxlength]="maxQuery"
            [placeholder]="phone() ? 'Search' : wide"
            [value]="query()"
            [attr.aria-expanded]="!sheet() && expanded()"
            [attr.aria-activedescendant]="sheet() ? null : activeId()"
            (input)="typed($event)"
            (keydown)="key($event)"
            (focus)="focused()"
            (click)="tapped()"
            (blur)="blurred($event)"
          />
          <span class="kbd" aria-hidden="true">/</span>
        </div>
      </div>
      @if (shown() && !sheet()) {
        <ng-container *ngTemplateOutlet="results" />
      }
      <p class="sr-only" id="gq-hint">{{ hint }}</p>
      <!-- Silent while the sheet is open (the page behind it is inert); says "Opening …" once it has closed. -->
      <p class="sr-only" aria-live="polite">{{ live() }}</p>
    </form>

    <!-- On a phone the box opens this sheet: a modal dialog, so nothing behind it can be reached until it closes. It is
         always drawn (and hidden while closed), so a tap can open it and put the focus in its box at once. -->
    <dialog class="gsheet" #sheetDialog aria-label="Search VITALS" (cancel)="sheetCancel($event)" (close)="sheetClosed()">
      <form class="gsearch is-sheet" role="search" aria-label="Search VITALS" (submit)="$event.preventDefault()">
        <div class="gsearch__bar">
          <div class="gsearch__field">
            <app-icon name="search" />
            <label class="sr-only" for="gq-sheet">Search VITALS</label>
            <input
              #sheetBox
              id="gq-sheet"
              type="search"
              role="combobox"
              aria-autocomplete="list"
              aria-controls="qr-list"
              aria-describedby="gq-sheet-hint"
              autocomplete="off"
              spellcheck="false"
              [attr.maxlength]="maxQuery"
              [placeholder]="wide"
              [value]="query()"
              [attr.aria-expanded]="sheet() && expanded()"
              [attr.aria-activedescendant]="sheet() ? activeId() : null"
              (input)="typed($event)"
              (keydown)="key($event)"
            />
          </div>
          <button class="btn btn--quiet gsearch__cancel" type="button" (click)="cancel()">Cancel</button>
        </div>
        @if (shown() && sheet()) {
          <ng-container *ngTemplateOutlet="results" />
        }
        <p class="sr-only" id="gq-sheet-hint">{{ hint }}</p>
        <p class="sr-only" aria-live="polite">{{ sheet() ? live() : '' }}</p>
      </form>
    </dialog>

    <ng-template #results>
      <!-- A click in the list must not take focus from the box first (that would close it). -->
      <div class="qr" [class.is-close-all]="closeOnly()" (mousedown)="$event.preventDefault()">
        @if (tooShort()) {
          <div class="qr__tips">
            <strong>Search all of VITALS</strong>
            <span>Systems and components by name or alias, host names and IP addresses, KB numbers, and the words in knowledge entries and attached files.</span>
            <span>Type at least 2 characters.</span>
          </div>
        } @else {
          <div class="results__strip" aria-hidden="true">
            <span>{{ strip() }}</span>
            <span>↑ ↓ to move · Enter to open · Esc to close</span>
          </div>
          @if (answer()?.rebuilding) {
            <p class="qr__note">Search is being rebuilt; results may be incomplete.</p>
          }
          @if (closeOnly()) {
            <p class="qr__close">
              <span>No exact match for “{{ searched() }}”. Showing close spellings@if (closeWords().length > 0) {: <b>{{ closeWords().join(', ') }}</b>}.</span>
            </p>
          }
          @if (failure(); as failure) {
            <div class="qr__empty" role="alert">
              <span class="slot slot--err" aria-hidden="true"><app-icon name="alert" /></span>
              <div><strong>The search didn’t work</strong><p>{{ failure }}</p><p><button class="linkbtn" type="button" (click)="retry()">Try again</button></p></div>
            </div>
          } @else if (total() === 0) {
            <div class="qr__empty">
              <span class="slot" aria-hidden="true">?</span>
              <div>
                <strong>Nothing matches “{{ searched() }}”</strong>
                <p>Check the spelling, or try the start of a name. Search looks at names and aliases, host names, IP addresses, KB numbers, knowledge entries and the text inside attached files.</p>
                <p>Archived records aren’t included here.</p>
              </div>
            </div>
          }
          <div class="qr__list" role="listbox" id="qr-list" [attr.aria-label]="'Quick results for ' + searched()">
            @for (group of groups(); track group.key) {
              <div class="ogroup" role="group" [attr.aria-labelledby]="'qr-g-' + group.key">
                <div class="ogroup__k" [id]="'qr-g-' + group.key">
                  {{ group.title }} <span class="count">{{ group.options.length }}</span>
                  @if (group.total > group.options.length) {
                    <span class="ogroup__of">of {{ group.total }}</span>
                  }
                </div>
                @for (option of group.options; track option.id) {
                  @let view = option.view;
                  <div
                    class="opt"
                    role="option"
                    tabindex="-1"
                    [id]="option.id"
                    [class.is-active]="activeId() === option.id"
                    [attr.aria-selected]="activeId() === option.id"
                    [attr.aria-label]="option.spoken"
                    (click)="choose(option)"
                    (keydown.enter)="choose(option)"
                    (mousemove)="hover(option.id)"
                  >
                    @switch (option.plate.kind) {
                      @case ('host') {
                        <span class="okey okey--host" aria-hidden="true"><app-icon name="server" /></span>
                      }
                      @case ('kb') {
                        <span class="okey okey--kb" aria-hidden="true"><span>KB</span><span>{{ option.plate.text }}</span></span>
                      }
                      @case ('file') {
                        <span class="ftype" [class.ftype--img]="option.plate.picture" aria-hidden="true">{{ option.plate.text }}</span>
                      }
                      @case ('sys') {
                        <span class="okey okey--sys" aria-hidden="true">{{ option.plate.text }}</span>
                      }
                      @default {
                        <span class="okey okey--comp" aria-hidden="true">{{ option.plate.text }}</span>
                      }
                    }
                    <span class="opt__main">
                      @if (option.host; as host) {
                        <span class="opt__host">@for (run of host.host; track $index) {@if (run.mark) {<mark [class.is-close]="run.close">{{ run.text }}</mark>} @else {{{ run.text }}}}</span>
                        <span class="opt__sub"
                          >{{ host.before }} @if (host.aliasOf) {<span class="mono">{{ host.aliasOf }}</span>, a server in }@for (name of host.place; track $index) {@if (!$first) { › }<b>{{ name }}</b>}@for (part of host.after; track $index) { · {{ part }}}</span
                        >
                      } @else {
                        <span [class.opt__host]="view.mono" [class.opt__name]="!view.mono">
                          @for (run of view.title; track $index) {@if (run.mark) {<mark [class.is-close]="run.close">{{ run.text }}</mark>} @else {{{ run.text }}}}
                          @if (view.hit.kind !== 'system') {
                            {{ ' ' }}<span class="sub">· {{ view.hit.record.kind === 'component' && view.hit.kind === 'component' ? (view.hit.record.parentComponentName ?? view.hit.record.systemName) : view.hit.record.name }}</span>
                          }
                        </span>
                        <span class="opt__sub">
                          @if (view.lead) {
                            {{ view.lead }}{{ ' ' }}<b>@for (run of view.snippet; track $index) {@if (run.mark) {<mark [class.is-close]="run.close">{{ run.text }}</mark>} @else {{{ run.text }}}}</b>
                          } @else {
                            @for (run of view.short; track $index) {@if (run.mark) {<mark [class.is-close]="run.close">{{ run.text }}</mark>} @else {{{ run.text }}}}
                          }
                        </span>
                      }
                    </span>
                    <span class="opt__end">
                      <span class="why" [class.why--close]="view.close">
                        @if (view.hit.exact) {
                          <span class="why__x">Exact</span>
                        }
                        <span class="why__v">{{ view.whyShort }}</span>
                      </span>
                    </span>
                  </div>
                }
              </div>
            }
            <div
              class="qr__all"
              role="option"
              tabindex="-1"
              [id]="allId"
              [class.is-active]="activeId() === allId"
              [attr.aria-selected]="activeId() === allId"
              (click)="seeAll()"
              (keydown.enter)="seeAll()"
              (mousemove)="hover(allId)"
            >
              <app-icon name="arrow" />
              <span class="qr__all-q">{{ allText() }}</span>
              @if (activeId() === null || activeId() === allId) {
                <span class="kbd" aria-hidden="true">Enter</span>
              }
            </div>
          </div>
        }
      </div>
    </ng-template>
  `,
})
export class QuickSearch {
  private readonly search = inject(SearchService);
  private readonly router = inject(Router);
  private readonly injector = inject(Injector);
  private readonly pending = inject(PendingTasks);
  private readonly document = inject(DOCUMENT);
  private readonly box = viewChild.required<ElementRef<HTMLInputElement>>('box');
  private readonly sheetBox = viewChild.required<ElementRef<HTMLInputElement>>('sheetBox');
  private readonly sheetDialog = viewChild.required<ElementRef<HTMLDialogElement>>('sheetDialog');
  private readonly form = viewChild.required<ElementRef<HTMLFormElement>>('form');

  protected readonly maxQuery = MAX_QUERY;
  protected readonly allId = ALL_ID;
  protected readonly wide = 'Search systems, hosts, problems…';
  protected readonly hint = 'Quick results appear after 2 characters. Enter opens the Search page. Slash or Control K comes back here from anywhere.';

  protected readonly query = signal('');
  /** The query the answer (or failure) is for. */
  protected readonly searched = signal('');
  protected readonly answer = signal<QuickSearchResponse | null>(null);
  protected readonly failure = signal<string | null>(null);
  /** The list is open (once answered), until Escape, Tab, a choice or the focus leaving. */
  private readonly listOpen = signal(false);
  protected readonly activeId = signal<string | null>(null);
  protected readonly live = signal('');

  /** A phone (the sample's 700 px): the box opens the full-screen sheet. */
  protected readonly phone = signal(false);
  /** The sheet is open: a modal dialog with its own box and the results. */
  protected readonly sheet = signal(false);
  /** Set while the sheet closes, so the focus coming back to the top bar's box doesn't open it again. */
  private closing = false;

  private timer: ReturnType<typeof setTimeout> | undefined;
  private sequence = 0;

  /** The answer shown is for what is in the box (not for text since changed). */
  private readonly current = computed(() => this.searched() === this.query().trim());

  protected readonly tooShort = computed(() => this.query().trim().length < MIN_QUICK);

  protected readonly groups = computed<Group[]>(() => {
    const answer = this.answer();
    const q = this.searched();
    if (!answer) {
      return [];
    }

    const options = (key: Group['key'], hits: QuickSearchResponse['records']): Option[] =>
      hits.map((hit, index) => {
        const view = hitView(hit, q);
        return { id: `qr-${key}-${index}`, view, plate: keyPlate(hit), host: null, spoken: view.spoken };
      });
    const groups: Group[] = [
      { key: 'records', title: 'Systems and components', total: answer.recordsTotal, options: options('records', answer.records) },
      { key: 'knowledge', title: 'Knowledge entries', total: answer.knowledgeTotal, options: options('knowledge', answer.knowledge) },
      {
        key: 'hosts',
        title: 'Hosts',
        total: answer.hosts.length,
        options: answer.hosts.map((found, index) => {
          const host = hostView(found, q);
          return { id: `qr-hosts-${index}`, view: hitView(found.hit, q), plate: keyPlate(found.hit, true), host, spoken: host.spoken };
        }),
      },
      { key: 'attachments', title: 'Attachments', total: answer.attachmentsTotal, options: options('attachments', answer.attachments) },
    ];
    // A group with an exact match (a KB number, a host name) comes first, as exact matches do everywhere.
    const shown = groups.filter((group) => group.options.length > 0);
    return [...shown.filter((group) => group.options.some((option) => option.view.hit.exact)), ...shown.filter((group) => !group.options.some((option) => option.view.hit.exact))];
  });

  private readonly options = computed(() => this.groups().flatMap((group) => group.options));

  /** Every result is there; the Search page shows as many (archived ones aside). */
  protected readonly total = computed(() => {
    const answer = this.answer();
    return answer ? Math.max(answer.total, answer.records.length + answer.knowledge.length + answer.hosts.length + answer.attachments.length) : 0;
  });

  /** Every hit shown matched only a close spelling of what was typed. */
  protected readonly closeOnly = computed(() => this.options().length > 0 && this.options().every((option) => option.view.close));
  protected readonly closeWords = computed(() => closeSpellings(this.options().flatMap((option) => [...option.view.title, ...option.view.snippet])).slice(0, 3));

  protected readonly strip = computed(() => {
    const n = this.total();
    return this.failure() ? `Search for “${this.searched()}”` : n > 0 ? `${n} ${n === 1 ? 'result' : 'results'} for “${this.searched()}”` : `No results for “${this.searched()}”`;
  });

  protected readonly allText = computed(() => {
    const n = this.total();
    return n > 0 || this.failure() ? `See all ${n > 0 ? `${n} ` : ''}${n === 1 ? 'result' : 'results'} for “${this.searched()}”` : 'Search again, including archived records';
  });

  /** The dropdown shows: on a phone's sheet always (with tips under 2 characters), elsewhere once a search is answered. */
  protected readonly shown = computed(() => (this.sheet() && this.tooShort()) || (this.listOpen() && !this.tooShort() && (this.answer() !== null || this.failure() !== null)));
  protected readonly expanded = computed(() => this.shown() && !this.tooShort());

  constructor() {
    const phone = typeof matchMedia === 'function' ? matchMedia('(max-width: 700px)') : null;
    if (phone) {
      this.phone.set(phone.matches);
      const changed = (event: MediaQueryListEvent) => {
        this.phone.set(event.matches);
        // A window that grows wider than a phone closes the sheet; the list goes back under the top bar's box. One that
        // narrows to a phone closes the list, which the sheet shows from the next tap.
        if (!event.matches && this.sheet()) {
          this.closeSheet();
        } else if (event.matches && !this.sheet()) {
          this.close();
        }
      };
      phone.addEventListener('change', changed);
      inject(DestroyRef).onDestroy(() => phone.removeEventListener('change', changed));
    }

    inject(DestroyRef).onDestroy(() => {
      clearTimeout(this.timer);
      this.document.body.classList.remove('is-searching');
    });
    // The page behind a phone's sheet doesn't scroll.
    effect(() => this.document.body.classList.toggle('is-searching', this.sheet()));
  }

  /**
   * "/" and Ctrl K (⌘ K) put the focus in the box, except while typing in a field or with a dialog open. While the
   * phone's sheet is open, Tab goes round its controls.
   */
  protected shortcut(event: KeyboardEvent): void {
    if (event.key === 'Tab' && this.sheet()) {
      this.trapTab(event);
      return;
    }

    if (event.defaultPrevented || event.isComposing || typingIn(event.target) || this.document.querySelector('dialog[open]')) {
      return;
    }

    const slash = event.key === '/' && !event.ctrlKey && !event.metaKey && !event.altKey;
    // The key's place too, so Ctrl K works with any keyboard layout (Cyrillic, Greek).
    const k = (event.key === 'k' || event.key === 'K' || event.code === 'KeyK') && (event.ctrlKey || event.metaKey) && !event.altKey && !event.shiftKey;
    if (slash || k) {
      // On a phone's Search page the top bar's box is left out; that page's own box takes the focus.
      const box = this.box().nativeElement;
      const target = box.getClientRects().length > 0 || !this.document.getElementById('q') ? box : this.document.getElementById('q') as HTMLInputElement;
      event.preventDefault();
      target.focus();
      target.select();
      if (target === box) {
        this.tapped();
      }
    }
  }

  protected outside(event: MouseEvent): void {
    const target = event.target as Node;
    if (!this.form().nativeElement.contains(target) && !this.sheetDialog().nativeElement.contains(target)) {
      this.close();
    }
  }

  protected typed(event: Event): void {
    this.query.set((event.target as HTMLInputElement).value);
    // An answer on its way is for older text now: it is dropped, and nothing of the last one can be chosen.
    this.sequence++;
    this.activeId.set(null);
    this.schedule(QUICK_DELAY_MS);
    // Typing in the top bar's box on a phone (after the sheet closed) opens the sheet again.
    if (this.phone() && !this.sheet()) {
      this.openSheet();
    }
  }

  protected focused(): void {
    if (this.phone()) {
      if (!this.closing) {
        this.openSheet();
      }

      return;
    }

    this.reopen();
  }

  /** A tap or click in the top bar's box, which may already have the focus: on a phone it opens the sheet. */
  protected tapped(): void {
    if (this.phone() && !this.sheet() && !this.closing) {
      this.openSheet();
    }
  }

  protected blurred(event: FocusEvent): void {
    if (!this.sheet() && !this.form().nativeElement.contains(event.relatedTarget as Node | null)) {
      this.close();
    }
  }

  /** Cancel, or Escape in the sheet: it closes, and the focus goes back to the top bar's box. */
  protected cancel(): void {
    this.closeSheet();
  }

  /** Escape on the sheet itself (not in its box, which handles its own keys). */
  protected sheetCancel(event: Event): void {
    event.preventDefault();
    this.closeSheet();
  }

  /** Tab and Shift Tab go round the sheet's own controls, never out of it to the browser. */
  private trapTab(event: KeyboardEvent): void {
    const dialog = this.sheetDialog().nativeElement;
    const controls = [...dialog.querySelectorAll<HTMLElement>('input, button, a[href], select, textarea, [tabindex]:not([tabindex="-1"])')].filter(
      (control) => !(control as HTMLButtonElement).disabled && control.getClientRects().length > 0,
    );
    const first = controls[0];
    const last = controls.at(-1);
    const backwards = event.shiftKey;
    if (first && last && this.document.activeElement === (backwards ? first : last)) {
      event.preventDefault();
      (backwards ? last : first).focus();
    }
  }

  /** The dialog closed some other way: the sheet state follows it. */
  protected sheetClosed(): void {
    if (this.sheet()) {
      this.sheet.set(false);
      this.close();
    }
  }

  protected key(event: KeyboardEvent): void {
    // Keys that pick and confirm a conversion (Japanese, Chinese) belong to the input method while it composes.
    if (event.isComposing || event.keyCode === 229) {
      return;
    }

    switch (event.key) {
      case 'ArrowDown':
      case 'ArrowUp':
        event.preventDefault();
        if (!this.shown() && !this.tooShort()) {
          this.reopen();
        }

        this.move(event.key === 'ArrowDown' ? 1 : -1);
        break;
      case 'Enter': {
        event.preventDefault();
        const active = this.activeId();
        const option = this.current() ? this.options().find((o) => o.id === active) : undefined;
        if (this.shown() && option) {
          this.choose(option);
        } else if (this.query().trim()) {
          this.seeAll();
        }

        break;
      }
      case 'Escape':
        event.preventDefault();
        event.stopPropagation();
        if (this.sheet()) {
          this.closeSheet();
        } else if (this.shown() && !this.tooShort()) {
          this.close();
        } else if (this.query()) {
          this.query.set('');
          this.schedule(0);
        } else {
          this.box().nativeElement.blur();
        }

        break;
      case 'Tab':
        if (!this.sheet()) {
          this.close();
        }

        break;
    }
  }

  protected hover(id: string): void {
    if (this.current() && this.activeId() !== id) {
      this.activeId.set(id);
    }
  }

  protected choose(option: Option): void {
    // A row of an answer to older text (the box changed since) opens nothing; the new answer is on its way.
    if (!this.current()) {
      return;
    }

    const link = option.view.link;
    this.leave(`Opening ${option.view.hit.record.name}.`);
    void this.router.navigate([...link.commands], { fragment: link.fragment });
  }

  /** The Search page for what is in the box; with no results, the same search including archived records. */
  protected seeAll(): void {
    const q = this.query().trim();
    if (!q) {
      return;
    }

    const archived = this.searched() === q && this.answer() !== null && this.total() === 0;
    this.leave('');
    void this.router.navigate(['/search'], { queryParams: archived ? { q, archived: 'true' } : { q } });
  }

  protected retry(): void {
    this.schedule(0);
  }

  /** Opens the list again for what is in the box: the answer already there, or a new search. */
  private reopen(): void {
    if (!this.tooShort()) {
      if (this.searched() === this.query().trim() && (this.answer() || this.failure())) {
        this.listOpen.set(true);
      } else {
        this.schedule(0);
      }
    }
  }

  /**
   * The phone's sheet: shown modal at once, within the tap that opened it (so a phone's keyboard comes up), with the
   * focus in its own box and the list for what is typed.
   */
  private openSheet(): void {
    if (this.sheet()) {
      return;
    }

    this.sheet.set(true);
    this.reopen();
    const dialog = this.sheetDialog().nativeElement;
    if (!dialog.open) {
      dialog.showModal();
    }

    const box = this.sheetBox().nativeElement;
    box.value = this.query();
    box.focus();
    box.setSelectionRange(box.value.length, box.value.length);
  }

  /** Closes the sheet; the dialog gives the focus back to the top bar's box, which mustn't open it again. */
  private closeSheet(): void {
    this.close();
    if (!this.sheet()) {
      return;
    }

    this.closing = true;
    this.sheet.set(false);
    const dialog = this.sheetDialog().nativeElement;
    if (dialog.open) {
      dialog.close();
    }

    setTimeout(() => (this.closing = false));
  }

  private leave(live: string): void {
    this.live.set(live);
    if (this.sheet()) {
      this.closeSheet();
    } else {
      this.close();
    }

    this.box().nativeElement.blur();
  }

  private close(): void {
    this.listOpen.set(false);
    this.activeId.set(null);
  }

  /** The box the user types in: the sheet's while it is open, else the top bar's. */
  private typingBox(): HTMLInputElement {
    return (this.sheet() ? this.sheetBox() : this.box()).nativeElement;
  }

  private schedule(ms: number): void {
    clearTimeout(this.timer);
    const q = this.query().trim();
    if (q.length < MIN_QUICK) {
      this.sequence++;
      this.answer.set(null);
      this.failure.set(null);
      this.searched.set('');
      this.close();
      this.live.set('');
      return;
    }

    this.timer = setTimeout(() => void this.pending.run(() => this.run(q)), ms);
  }

  private async run(q: string): Promise<void> {
    const ticket = ++this.sequence;
    try {
      const answer = await this.search.quick(q);
      if (ticket !== this.sequence || q !== this.query().trim()) {
        return;
      }

      this.searched.set(q);
      this.failure.set(null);
      this.answer.set(answer);
      this.activeId.set(null);
      this.listOpen.set(this.sheet() || this.document.activeElement === this.typingBox());
      const n = this.total();
      this.live.set(
        n === 0
          ? `Nothing matches ${q}.`
          : `${n} ${n === 1 ? 'result' : 'results'}: ${this.groups().map((g) => `${g.options.length} ${g.title.toLowerCase()}`).join(', ')}${answer.rebuilding ? '. Search is being rebuilt; results may be incomplete' : ''}. Use the up and down arrows to move through them, or press Enter for the Search page.`,
      );
    } catch (error) {
      if (ticket === this.sequence && q === this.query().trim()) {
        this.searched.set(q);
        this.answer.set(null);
        this.failure.set(loadFailure(error));
        this.listOpen.set(this.sheet() || this.document.activeElement === this.typingBox());
      }
    }
  }

  private move(delta: 1 | -1): void {
    const ids = [...this.options().map((option) => option.id), ALL_ID];
    if (!this.shown() || this.tooShort() || !this.current()) {
      return;
    }

    const index = ids.indexOf(this.activeId() ?? '');
    const id = ids[index < 0 ? (delta > 0 ? 0 : ids.length - 1) : (index + delta + ids.length) % ids.length]!;
    this.activeId.set(id);
    afterNextRender(() => this.document.getElementById(id)?.scrollIntoView?.({ block: 'nearest' }), { injector: this.injector });
  }
}
