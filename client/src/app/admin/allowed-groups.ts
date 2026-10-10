import { ChangeDetectionStrategy, Component, ElementRef, Injector, afterNextRender, inject, input, output } from '@angular/core';
import { Icon } from '../shared/icon';

/** An allowed group as the page edits it: its object ID, a name of the Administrator's own, its problem, and whether it was just added. */
export interface GroupRow {
  readonly id: string;
  readonly name: string;
  readonly problem: string | null;
  readonly isNew: boolean;
}

/**
 * The allowed groups (the admin sample's 03): a row per group with its Object ID and an optional name, Remove, and Add a
 * group, or, with none, that anyone with an active VITALS account can sign in with Microsoft. Each ID is checked when it
 * is left (the page says what is wrong under it); read-only when the configuration sets them.
 */
@Component({
  selector: 'app-allowed-groups',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (groups().length === 0) {
      <div class="gempty">
        <span><strong>No groups.</strong> Anyone with an active VITALS account can sign in with Microsoft.</span>
        @if (!locked()) {
          <button class="btn btn--sm" type="button" (click)="add()"><app-icon name="plus" size="xs" />Add a group</button>
        }
      </div>
    } @else {
      <table class="gtab">
        <thead>
          <tr>
            <th scope="col" class="col-gid">Object ID</th>
            <th scope="col">Name <span class="muted">(for you; optional)</span></th>
            @if (!locked()) {
              <th scope="col"><span class="sr-only">Remove</span></th>
            }
          </tr>
        </thead>
        <tbody>
          @for (group of groups(); track $index; let i = $index) {
            <tr [class.is-new]="group.isNew">
              <td class="gt-id" data-label="Object ID">
                <input class="input mono" spellcheck="false" autocomplete="off" maxlength="36" [attr.data-g]="i" [value]="group.id" [readOnly]="locked()" [attr.aria-label]="'Group ' + (i + 1) + ' object ID'" [attr.aria-invalid]="group.problem ? 'true' : null" [attr.aria-describedby]="group.problem ? 'g-err-' + i : null" (input)="edit(i, 'id', $event)" (change)="checked.emit(i)" />
                @if (group.problem) {
                  <p class="ferror" [id]="'g-err-' + i"><app-icon name="alert" size="xs" /><span>{{ group.problem }}</span></p>
                }
              </td>
              <td class="gt-name" data-label="Name">
                <input class="input" autocomplete="off" maxlength="80" placeholder="No name" [value]="group.name" [readOnly]="locked()" [attr.aria-label]="'Group ' + (i + 1) + ' name'" (input)="edit(i, 'name', $event)" />
              </td>
              @if (!locked()) {
                <td class="gt-x"><button class="btn btn--icon btn--quiet" type="button" [attr.aria-label]="'Remove ' + (group.name || group.id || 'this group')" (click)="remove(i)"><app-icon name="trash" /></button></td>
              }
            </tr>
          }
        </tbody>
      </table>
      @if (!locked()) {
        <div class="actions"><button class="btn btn--sm" type="button" (click)="add()"><app-icon name="plus" size="xs" />Add a group</button></div>
      }
    }
  `,
  styles: `
    :host { --gid-w: 340px; display: flex; flex-direction: column; gap: var(--s-2); }
    .gtab { width: 100%; border-collapse: collapse; }
    .gtab th { text-align: left; padding: 0 var(--s-2) var(--s-2) 0; font: 600 var(--fs-xs)/1.2 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; color: var(--c-steel); white-space: nowrap; }
    .gtab th .muted { text-transform: none; letter-spacing: 0; font-family: var(--f-body); font-weight: 400; }
    .gtab td { padding: 0 var(--s-2) var(--s-2) 0; vertical-align: top; }
    .gtab td:last-child, .gtab th:last-child { padding-right: 0; }
    .gtab .gt-x { width: var(--control-h); }
    .gtab .col-gid { width: var(--gid-w); }
    .gtab .input { height: var(--control-h); }
    .gtab .ferror { margin-top: var(--s-1); font-size: var(--fs-xs); }
    .gtab tr.is-new td:first-child .input { border-color: var(--c-go); }
    .gempty { display: flex; align-items: center; gap: var(--s-3); flex-wrap: wrap; padding: var(--s-3) var(--s-4); border: var(--line) dashed var(--c-hairline-strong); border-radius: var(--r-1); color: var(--c-steel); font-size: var(--fs-sm); }
    .gempty strong { color: var(--c-ink); font-weight: 600; }
    @media (max-width: 760px) {
      .gtab, .gtab tbody, .gtab tr, .gtab td { display: block; width: 100% !important; }
      .gtab thead { display: none; }
      .gtab tr { display: grid !important; grid-template-columns: minmax(0, 1fr) auto; gap: var(--s-1) var(--s-2); padding: var(--s-2) 0; border-bottom: var(--line) solid var(--c-hairline); }
      .gtab td { padding: 0; }
      .gtab td.gt-name { grid-column: 1; grid-row: 2; }
      .gtab td.gt-x { grid-column: 2; grid-row: 1 / span 2; align-self: center; width: auto !important; }
      .gtab td[data-label]::before { content: attr(data-label); display: block; margin-bottom: var(--s-0); font: 600 var(--fs-2xs)/1.2 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; color: var(--c-steel); }
    }
  `,
})
export class AllowedGroups {
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);

  readonly groups = input.required<readonly GroupRow[]>();
  readonly locked = input(false);

  readonly groupsChange = output<readonly GroupRow[]>();
  /** A group's ID was left: the page checks it. */
  readonly checked = output<number>();
  /** A group was removed: the page says so. */
  readonly removed = output<GroupRow>();

  protected edit(index: number, part: 'id' | 'name', event: Event): void {
    const value = (event.target as HTMLInputElement).value;
    this.groupsChange.emit(this.groups().map((g, i) => (i === index ? { ...g, [part]: value, problem: part === 'id' ? null : g.problem } : g)));
  }

  protected add(): void {
    this.groupsChange.emit([...this.groups(), { id: '', name: '', problem: null, isNew: true }]);
    afterNextRender(() => [...this.host.nativeElement.querySelectorAll<HTMLInputElement>('input[data-g]')].at(-1)?.focus(), { injector: this.injector });
  }

  protected remove(index: number): void {
    const removed = this.groups()[index]!;
    this.groupsChange.emit(this.groups().filter((_, i) => i !== index));
    this.removed.emit(removed);
    afterNextRender(() => this.host.nativeElement.querySelector<HTMLButtonElement>('.gt-x button, .actions button, .gempty button')?.focus(), { injector: this.injector });
  }
}
