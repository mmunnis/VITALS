import { ChangeDetectionStrategy, Component, ElementRef, computed, inject, input, output } from '@angular/core';
import type { TemplateEditor } from '../../api/types';
import { AuthService } from '../../auth/auth.service';
import { CLOCK } from '../../shared/dates';
import { Icon } from '../../shared/icon';
import { templateCode } from '../../shared/template-codes';
import { dayWords, timeOf } from '../admin-words';
import { RevPair } from './rev-pair';
import { byWho, publishedWords, records } from './template-words';

/** The editor's three views (the admin screens spec 4.6). */
export type TemplateView = 'fields' | 'preview' | 'records';

const VIEWS: readonly { readonly view: TemplateView; readonly name: string }[] = [
  { view: 'fields', name: 'Fields' },
  { view: 'preview', name: 'Preview' },
  { view: 'records', name: 'Records' },
];

/**
 * The template's head (the editor sample's plate): the revision pair with its captions, what it is for and its code,
 * its name, who published its version and when, how many records use it and how many are behind, who started its
 * draft; Name and description; and the view selector (Fields, Preview, Records), a tab list the arrow keys move along.
 */
@Component({
  selector: 'app-template-head',
  imports: [Icon, RevPair],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @let t = editor().template;
    <app-rev-pair [current]="t.currentVersion" [draft]="draftVersion()" [captions]="true" [filled]="filled()" />
    <div class="thead__txt">
      <p class="eyebrow">Template for {{ t.appliesTo === 'system' ? 'systems' : 'components' }} · {{ code() }}</p>
      <h1 id="t-title" tabindex="-1" data-focus>{{ t.name }}</h1>
      <p class="thead__meta">
        @if (t.currentVersion > 0) {
          <span>Version {{ t.currentVersion }} {{ published() }}</span>
          <span>{{ uses() }}</span>
        } @else {
          <span>Not published yet: nobody can choose it until you publish version 1</span>
        }
        @if (started(); as started) {
          <span>Draft started {{ started.when }} by <b>{{ started.by }}</b></span>
        }
      </p>
    </div>
    <div class="thead__end">
      @if (!t.isArchived) {
        <button class="btn btn--quiet" type="button" (click)="rename.emit()"><app-icon name="edit" />Name and description</button>
      }
      <div class="vsel" role="tablist" aria-label="View">
        <span class="vsel__k" aria-hidden="true">View</span>
        @for (v of views; track v.view) {
          <button type="button" role="tab" [id]="'tab-' + v.view" aria-controls="view" [attr.aria-selected]="view() === v.view" [tabIndex]="view() === v.view ? 0 : -1" (click)="viewChange.emit(v.view)" (keydown)="key($event)">
            {{ v.name }}
            @if (v.view === 'records') {
              <span class="count">{{ total() }}</span>
            }
          </button>
        }
      </div>
    </div>
  `,
  styles: `
    :host { display: flex; align-items: center; gap: var(--s-3) var(--s-5); flex-wrap: wrap; padding: var(--s-3) var(--s-4); background: var(--c-raised); border: var(--line-2) solid var(--c-plate-edge); border-radius: var(--r-2); box-shadow: var(--sh-1); }
    .thead__txt { min-width: 0; flex: 1 1 320px; display: flex; flex-direction: column; gap: var(--s-1); }
    h1 { font: 700 var(--fs-2xl)/1 var(--f-label); letter-spacing: 0.005em; }
    h1:focus { outline: none; }
    .thead__meta { display: flex; flex-wrap: wrap; gap: var(--s-1) var(--s-3); align-items: center; font-size: var(--fs-sm); color: var(--c-steel); }
    .thead__meta b { color: var(--c-ink); font-weight: 600; }
    .thead__end { display: flex; align-items: center; gap: var(--s-2); flex-wrap: wrap; margin-left: auto; }
    .vsel { display: inline-flex; align-items: stretch; height: var(--control-h); border: var(--line) solid var(--c-steel); border-radius: var(--r-1); background: var(--c-raised); overflow: hidden; }
    .vsel__k { display: flex; align-items: center; padding: 0 var(--s-2); background: var(--c-block); color: var(--c-on-block); font: 700 var(--fs-3xs)/1 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; }
    [role='tab'] { display: inline-flex; align-items: center; gap: var(--s-2); padding: 0 var(--s-3); border: 0; background: transparent; color: var(--c-steel); font-size: var(--fs-md); font-weight: 500; white-space: nowrap; }
    [role='tab'] + [role='tab'] { border-left: var(--line) solid var(--c-hairline); }
    [role='tab']::before { content: ''; width: var(--lamp); height: var(--lamp); flex: none; border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); }
    [role='tab']:hover { color: var(--c-ink); background: var(--c-row-hover); }
    [role='tab'][aria-selected='true'] { color: var(--c-ink); font-weight: 600; }
    [role='tab'][aria-selected='true']::before { background: var(--c-amber); border-color: var(--c-amber-line); }
    [role='tab']:focus-visible { outline-offset: calc(-1 * var(--line-2)); }
    @media (max-width: 760px) {
      :host { padding: var(--s-3); }
      .thead__end { width: 100%; margin-left: 0; }
      .vsel { width: 100%; }
      [role='tab'] { flex: 1 1 auto; justify-content: center; }
    }
    @media (max-width: 520px) { h1 { font-size: var(--fs-xl); } }
    @media (forced-colors: active) {
      .vsel__k { border: var(--line) solid; }
      [role='tab'][aria-selected='true'] { outline: var(--line-2) solid; outline-offset: calc(-1 * var(--line-2) - var(--s-0)); }
      [role='tab'][aria-selected='true']::before { forced-color-adjust: none; background: Highlight; border-color: Highlight; }
    }
  `,
})
export class TemplateHead {
  private readonly auth = inject(AuthService);
  private readonly now = inject(CLOCK);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  readonly editor = input.required<TemplateEditor>();
  readonly view = input.required<TemplateView>();
  /** Plays the draft's slot filling in: the version was just published. */
  readonly filled = input(false);

  readonly viewChange = output<TemplateView>();
  readonly rename = output();

  protected readonly views = VIEWS;
  protected readonly code = computed(() => templateCode(this.editor().template.id, this.editor().template.name));
  protected readonly draftVersion = computed(() => (this.editor().draft ? this.editor().draft!.baseVersion + 1 : null));
  protected readonly total = computed(() => this.editor().template.records.reduce((sum, r) => sum + r.records, 0));

  /** "published Jun 12, 2026 by Sam Whitaker". */
  protected readonly published = computed(() => {
    const words = publishedWords(this.editor().template, this.auth.user()?.displayName, this.now());
    return words.charAt(0).toLowerCase() + words.slice(1);
  });

  /** "7 systems use it, 2 on an older version". */
  protected readonly uses = computed(() => {
    const t = this.editor().template;
    const total = this.total();
    const older = t.records.filter((r) => r.version < t.currentVersion).reduce((sum, r) => sum + r.records, 0);
    if (total === 0) {
      return `No ${t.appliesTo === 'system' ? 'system' : 'component'} uses it yet`;
    }

    return `${records(total, t.appliesTo)} use${total === 1 ? 's' : ''} it${older > 0 ? `, ${older} on an older version` : ''}`;
  });

  protected readonly started = computed(() => {
    const draft = this.editor().draft;
    if (!draft) {
      return null;
    }

    const at = new Date(draft.createdAt);
    const day = dayWords(at, this.now());
    return { when: day === 'today' ? `today at ${timeOf(at)}` : day, by: byWho(draft.createdBy, this.auth.user()?.displayName) };
  });

  /** Left and right move along the views, Home and End to the first and last (the ARIA tabs pattern). */
  protected key(event: KeyboardEvent): void {
    const index = VIEWS.findIndex((v) => v.view === this.view());
    const next = event.key === 'ArrowRight' ? (index + 1) % VIEWS.length : event.key === 'ArrowLeft' ? (index + VIEWS.length - 1) % VIEWS.length : event.key === 'Home' ? 0 : event.key === 'End' ? VIEWS.length - 1 : -1;
    if (next < 0) {
      return;
    }

    event.preventDefault();
    this.viewChange.emit(VIEWS[next]!.view);
    queueMicrotask(() => this.host.nativeElement.querySelector<HTMLElement>(`#tab-${VIEWS[next]!.view}`)?.focus());
  }
}
