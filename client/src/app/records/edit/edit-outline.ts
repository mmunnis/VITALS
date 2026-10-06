import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { Icon } from '../../shared/icon';

/** Where a section stands: its problems, its required fields still empty, whether it changed, whether it is empty. */
export interface SectionStatus {
  readonly errors: number;
  readonly todo: number;
  readonly edited: boolean;
  readonly empty: boolean;
}

/** An entry of the outline. */
export interface OutlineEntry {
  readonly key: string;
  readonly number: string;
  readonly title: string;
  readonly local: boolean;
  readonly status: SectionStatus;
}

/**
 * The edit page's outline (the sample's "Sections" panel): each section with where it stands, problems first ("2
 * errors"), then required fields still to fill, then "Edited", "Empty" or "OK"; and how many required fields are
 * filled. Choosing a section goes to it.
 */
@Component({
  selector: 'app-edit-outline',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <aside class="outline panel" aria-labelledby="outline-title">
      <div class="panel__head"><h2 class="panel__title" id="outline-title">Sections</h2></div>
      <ol>
        @for (entry of entries(); track entry.key) {
          <li>
            <a [href]="'#es-' + entry.key" (click)="go($event, entry.key)">
              <span class="rsec__no">{{ entry.number }}</span>
              <span [class.outline__local]="entry.local">{{ entry.title }}</span>
              @let s = entry.status;
              @if (s.errors > 0) {
                <span class="st st--err"><app-icon name="alert" size="xs" />{{ s.errors }} {{ s.errors === 1 ? 'error' : 'errors' }}</span>
              } @else if (s.todo > 0) {
                <span class="st st--todo">{{ s.todo }} to fill</span>
              } @else if (s.edited) {
                <span class="st st--edit">Edited</span>
              } @else if (s.empty) {
                <span class="st muted">Empty</span>
              } @else {
                <span class="st st--ok"><app-icon name="check" size="xs" />OK</span>
              }
            </a>
          </li>
        }
      </ol>
      <div class="panel__foot"><span>Required fields: {{ filled() }} of {{ required() }} filled</span></div>
    </aside>
  `,
})
export class EditOutline {
  readonly entries = input.required<readonly OutlineEntry[]>();
  readonly required = input.required<number>();
  readonly filled = input.required<number>();

  /** A section was chosen (its key); the page scrolls to it and puts focus on its title. */
  readonly jump = output<string>();

  protected go(event: Event, key: string): void {
    event.preventDefault();
    this.jump.emit(key);
  }
}
