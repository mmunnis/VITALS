import { NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, ElementRef, Injector, type TemplateRef, afterNextRender, computed, inject, input, output, signal } from '@angular/core';
import type { PublishedField, Schemas, TemplateDefinition } from '../../api/types';
import { Icon } from '../../shared/icon';
import { ToastService } from '../../shared/toast.service';
import { type DraftSection, type PlacedProblem, isCoreSection, sectionMark } from './draft-model';
import { FieldRow } from './field-row';
import { GoneRow } from './gone-row';

type FieldDefinition = Schemas['FieldDefinitionResponse'];

/**
 * A section of the draft (the editor sample's): Move up and Move down, its number and title (renamed in place), core
 * or new or renamed, how many fields; Remove, only when it is empty and not a core section; then its fields, the ones
 * the draft removed still in place, hatched, with Put back; and Add field.
 */
@Component({
  selector: 'app-template-section',
  imports: [FieldRow, GoneRow, Icon, NgTemplateOutlet],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @let s = section();
    <div class="tsec__head">
      <span class="tsec__mv">
        <button class="btn btn--sm btn--icon" type="button" data-smv="-1" [attr.aria-label]="'Move section ' + name() + ' up'" [disabled]="first() || !editable()" (click)="move.emit(-1)"><app-icon name="up" size="xs" /></button>
        <button class="btn btn--sm btn--icon" type="button" data-smv="1" [attr.aria-label]="'Move section ' + name() + ' down'" [disabled]="last() || !editable()" (click)="move.emit(1)"><app-icon name="dn" size="xs" /></button>
      </span>
      <div class="tsec__title">
        <span class="rsec__no" aria-hidden="true">{{ number() }}</span>
        @if (renaming()) {
          <label class="sr-only" [for]="'st-' + s.key">Section title</label>
          <input class="input" [id]="'st-' + s.key" autocomplete="off" maxlength="100" [value]="s.title" (input)="rename.emit($any($event.target).value)" (keydown.enter)="done($event)" (keydown.escape)="done($event)" [attr.aria-invalid]="titleProblem() ? 'true' : null" [attr.aria-describedby]="titleProblem() ? 'se-' + s.key : null" />
          <h2 class="sr-only" [id]="'sh-' + s.key">{{ name() }}</h2>
        } @else {
          <h2 class="rsec__title" [id]="'sh-' + s.key" tabindex="-1">{{ name() }}</h2>
        }
        @if (core()) {
          <span class="coretag" title="Every template has this section. It can be renamed and moved, not removed."><app-icon name="lock" />Core</span>
        }
        @if (mark() === 'new') {
          <span class="addmark">New</span>
        } @else if (mark() === 'renamed') {
          <span class="edited">Renamed</span>
        }
        <span class="count" title="Fields">{{ s.fields.length }}</span>
      </div>
      @if (editable()) {
        <span class="tsec__end">
          <button class="btn btn--sm btn--quiet" type="button" data-rename [attr.aria-expanded]="renaming()" (click)="toggleRename()">
            <app-icon [name]="renaming() ? 'check' : 'edit'" size="xs" /><span class="btxt">{{ renaming() ? 'Done' : 'Rename' }}</span><span class="sr-only"> section {{ name() }}</span>
          </button>
          @if (!core()) {
            <button class="btn btn--sm btn--quiet" type="button" [attr.aria-disabled]="s.fields.length > 0 || gone().length > 0 ? 'true' : null" (click)="tryRemove()">
              <app-icon name="trash" size="xs" /><span class="btxt">Remove</span><span class="sr-only"> section {{ name() }}</span>
            </button>
          }
        </span>
      }
    </div>
    @if (titleProblem(); as problem) {
      <div class="tsec__err"><p class="ferror" [id]="'se-' + s.key"><app-icon name="alert" size="xs" /><span>{{ problem }}</span></p></div>
    }
    @if (s.fields.length > 0 || gone().length > 0) {
      <ol class="flist" [attr.aria-label]="'Fields in ' + name()">
        @for (f of s.fields; track f.id; let i = $index, isFirst = $first, isLast = $last) {
          <li [class.has-panel]="f.id === selected()">
            <app-field-row
              [field]="f"
              [sectionKey]="s.key"
              [base]="base()"
              [published]="published()"
              [first]="isFirst"
              [last]="isLast"
              [selected]="f.id === selected()"
              [editable]="editable()"
              [problems]="problemsOf(f.id)"
              [class.is-drag]="f.id === dragging()"
              (choose)="choose.emit(f.id)"
              (move)="moveField.emit({ id: f.id, by: $event })"
              (grab)="grab.emit({ id: f.id, event: $event })"
            />
            @if (f.id === selected() && panel(); as panel) {
              <ng-container *ngTemplateOutlet="panel" />
            }
          </li>
        }
        @for (g of gone(); track g.key) {
          <li><app-gone-row [field]="g" [editable]="editable()" (putBack)="putBack.emit(g)" /></li>
        }
      </ol>
    } @else {
      <p class="tsec__empty">No fields yet. Add one, or remove this section.</p>
    }
    @if (editable()) {
      <div class="tsec__add"><button class="addfield" type="button" (click)="addField.emit()"><app-icon name="plus" />Add field to {{ name() }}</button></div>
    }
  `,
  styleUrl: './template-section.css',
  host: { class: 'tsec', '[class.is-err]': '!!titleProblem()', '[class.is-new]': "mark() === 'new'", '[id]': "'sec-' + section().key", '[attr.aria-labelledby]': "'sh-' + section().key", role: 'region' },
})
export class TemplateSection {
  private readonly toasts = inject(ToastService);
  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  readonly section = input.required<DraftSection>();
  /** "01", "02"… */
  readonly number = input.required<string>();
  readonly first = input(false);
  readonly last = input(false);
  readonly base = input<TemplateDefinition | null>(null);
  readonly published = input<readonly PublishedField[]>([]);
  readonly gone = input<readonly FieldDefinition[]>([]);
  readonly editable = input(true);
  /** The field whose settings are open. */
  readonly selected = input<string | null>(null);
  readonly dragging = input<string | null>(null);
  /** On a narrow screen the chosen field's settings open under its row: what to show there. */
  readonly panel = input<TemplateRef<unknown> | null>(null);
  readonly problems = input<readonly PlacedProblem[]>([]);

  readonly move = output<-1 | 1>();
  readonly rename = output<string>();
  readonly remove = output();
  readonly addField = output();
  readonly choose = output<string>();
  readonly moveField = output<{ readonly id: string; readonly by: -1 | 1 }>();
  readonly grab = output<{ readonly id: string; readonly event: PointerEvent }>();
  readonly putBack = output<FieldDefinition>();

  protected readonly renaming = signal(false);
  protected readonly name = computed(() => this.section().title || 'Untitled section');
  protected readonly core = computed(() => isCoreSection(this.section().key));
  protected readonly mark = computed(() => sectionMark(this.section(), this.base()));
  protected readonly titleProblem = computed(() => this.problems().find((p) => p.section === this.section().key)?.message ?? null);

  protected problemsOf(id: string): PlacedProblem[] {
    return this.problems().filter((p) => p.field === id);
  }

  /** Opens the title for renaming (its text chosen), or closes it. */
  toggleRename(open = !this.renaming()): void {
    this.renaming.set(open);
    afterNextRender(
      () => {
        const element = this.host.nativeElement;
        if (open) {
          const box = element.querySelector<HTMLInputElement>(`#st-${this.section().key}`);
          box?.focus();
          box?.select();
        } else {
          element.querySelector<HTMLElement>('[data-rename]')?.focus();
        }
      },
      { injector: this.injector },
    );
  }

  protected done(event: Event): void {
    event.preventDefault();
    this.toggleRename(false);
  }

  protected tryRemove(): void {
    const count = this.section().fields.length;
    if (count > 0) {
      this.toasts.show(`Move or remove its ${count === 1 ? 'field' : `${count} fields`} first: a section is removed only when it’s empty.`);
      return;
    }

    if (this.gone().length > 0) {
      this.toasts.show('Its removed fields stay in it, with Put back, until you publish. Remove the section after publishing, or put them back and move them.');
      return;
    }

    this.remove.emit();
  }
}
