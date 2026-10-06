import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { NgTemplateOutlet } from '@angular/common';
import { type FieldTree, FormField } from '@angular/forms/signals';
import { Icon } from '../../shared/icon';
import { LookupsService } from '../../shared/lookups.service';
import { DEFAULT_COLUMNS, type ServerColumn, serverColumns } from '../types/server';
import { member } from '../values';
import { FieldErrorsView, FieldMarksView, part as partOf } from './editor-base';
import { HostList } from './host-list';
import { ItemActions, ItemsEditorBase } from './items';

/** The text columns of the server table, with the classes the samples size them by. */
const TEXT_COLUMNS: Readonly<Record<'host' | 'ips' | 'role' | 'url', { readonly css: string; readonly mono: boolean }>> = {
  host: { css: 'col-host', mono: true },
  ips: { css: 'col-ip', mono: true },
  role: { css: 'col-role', mono: false },
  url: { css: 'col-url', mono: true },
};

/** The table's columns after the environment, in the order the samples put them. */
const ORDER: readonly ServerColumn[] = ['host', 'aliases', 'platform', 'ips', 'role', 'url'];

/** "host, DNS aliases, platform and environment": parts named as the column note says them. */
const SPOKEN: Readonly<Record<ServerColumn, string>> = {
  host: 'host',
  aliases: 'DNS aliases',
  platform: 'platform',
  ips: 'IP',
  role: 'role',
  environment: 'environment',
  url: 'URL',
  notes: 'notes',
};

function sentence(words: readonly string[]): string {
  return words.length <= 1 ? (words[0] ?? '') : `${words.slice(0, -1).join(', ')} and ${words.at(-1)}`;
}

/**
 * Servers, as the samples' editable table: environment, host name and the other parts the template chooses (spec 2
 * section 3a: by default IP addresses, several separated by commas, role and URL; a database server's DNS aliases, as
 * host-name chips, and its platform, Physical or Virtual) on one row, moved with the arrows. A server's notes open under
 * its row. A template that leaves parts out says which. A single server field is one row.
 */
@Component({
  selector: 'app-server-editor',
  imports: [FieldErrorsView, FieldMarksView, FormField, HostList, Icon, ItemActions, NgTemplateOutlet],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="subfield" [class.is-local]="marks()?.local">
      @if (!ariaLabel() && !field().alone) {
        <div class="subfield__k"><span class="flabel">{{ field().label }}<app-field-marks [marks]="marks()" /></span></div>
      }
      @if (custom()) {
        <p class="colnote"><app-icon name="template" size="xs" /><span>{{ columnNote() }}</span></p>
      }
      @if (nodes().length === 0) {
        <div class="emptybox">
          <span>No servers yet. Add the production servers first; the on-call panel shows the first production URL.</span>
          <button class="btn btn--sm" type="button" data-add (click)="add()"><app-icon name="plus" size="xs" />Add server</button>
        </div>
      } @else {
        <table class="etable">
          <caption class="sr-only">{{ ariaLabel() ?? field().label }}</caption>
          <thead>
            <tr>
              @if (shows('environment')) {
                <th class="col-env" scope="col">{{ labelOf('environment') }}</th>
              }
              @for (column of shown(); track column) {
                @switch (column) {
                  @case ('host') {
                    <th [class]="custom() ? 'col-host2' : 'col-host'" scope="col">{{ labelOf('host') }} <span class="req" aria-hidden="true">*</span><span class="sr-only">(required)</span></th>
                  }
                  @case ('aliases') {
                    <th class="col-aliases" scope="col">{{ labelOf('aliases') }}</th>
                  }
                  @case ('platform') {
                    <th class="col-plat" scope="col">{{ labelOf('platform') }}</th>
                  }
                  @case ('ips') {
                    <th class="col-ip" scope="col">{{ labelOf('ips') }}</th>
                  }
                  @default {
                    <th scope="col">{{ labelOf(column) }}</th>
                  }
                }
              }
              <th class="col-act" scope="col"><span class="sr-only">{{ shows('notes') ? 'Notes, order and remove' : 'Order and remove' }}</span></th>
            </tr>
          </thead>
          @for (row of rows(); track row.key; let i = $index) {
            @let node = row.node;
            <tbody>
              <tr [id]="id + '-' + i">
                @if (shows('environment')) {
                  <td class="col-env" [attr.data-label]="labelOf('environment')">
                    <span class="select select--block">
                      <select [formField]="text(node, 'environment')" [attr.aria-label]="labelOf('environment') + ', row ' + (i + 1)" [attr.aria-invalid]="partErrors(node, 'environment').length > 0 || null" [id]="inputId(i, 'environment')" [attr.aria-describedby]="partErrors(node, 'environment').length > 0 ? inputId(i, 'environment') + '-err' : null">
                        <option value="">—</option>
                        @for (environment of environments(node); track environment.code) {
                          <option [value]="environment.code">{{ environment.label }}</option>
                        }
                      </select>
                      <app-icon name="down" size="xs" />
                    </span>
                    <app-field-errors [for]="inputId(i, 'environment') + '-err'" [errors]="partErrors(node, 'environment')" />
                  </td>
                }
                @for (column of shown(); track column) {
                  @switch (column) {
                    @case ('aliases') {
                      <td class="col-aliases" [attr.data-label]="labelOf('aliases')">
                        <app-host-list [control]="part(node, 'aliases')" [label]="labelOf('aliases') + ', row ' + (i + 1)" [id]="inputId(i, 'aliases')" />
                      </td>
                    }
                    @case ('platform') {
                      <td class="col-plat" [attr.data-label]="labelOf('platform')">
                        <fieldset class="lampsel" [attr.aria-describedby]="partErrors(node, 'platform').length > 0 ? inputId(i, 'platform') + '-err' : null">
                          <legend>{{ labelOf('platform') }}, row {{ i + 1 }}</legend>
                          <label><input type="radio" [formField]="text(node, 'platform')" [value]="'physical'" [id]="inputId(i, 'platform')" />Physical</label>
                          <label><input type="radio" [formField]="text(node, 'platform')" [value]="'virtual'" />Virtual</label>
                        </fieldset>
                        <app-field-errors [for]="inputId(i, 'platform') + '-err'" [errors]="partErrors(node, 'platform')" />
                      </td>
                    }
                    @default {
                      <td [class]="column === 'host' && custom() ? 'col-host2' : cssOf(column)" [attr.data-label]="labelOf(column)">
                        <input class="input" [class.mono]="monoOf(column)" [id]="inputId(i, column)" [formField]="text(node, column)" [attr.aria-label]="labelOf(column) + ', row ' + (i + 1)" [attr.aria-invalid]="partErrors(node, column).length > 0 || null" [attr.aria-describedby]="partErrors(node, column).length > 0 ? inputId(i, column) + '-err' : null" autocomplete="off" />
                        <app-field-errors [for]="inputId(i, column) + '-err'" [errors]="partErrors(node, column)" />
                      </td>
                    }
                  }
                }
                <td class="col-act">
                  @if (isList()) {
                    <app-item-actions [index]="i" [count]="nodes().length" [what]="'row ' + (i + 1)" [bin]="true" (moved)="move(i, $event)" (removed)="remove(i)">
                      @if (shows('notes')) {
                        <ng-container *ngTemplateOutlet="notesButton; context: { $implicit: node, i }" />
                      }
                    </app-item-actions>
                  } @else if (shows('notes')) {
                    <ng-container *ngTemplateOutlet="notesButton; context: { $implicit: node, i }" />
                  }
                </td>
              </tr>
              @if (shows('notes') && notesShown(node)) {
                <tr class="etable__notes">
                  <td [attr.colspan]="width()" [attr.data-label]="labelOf('notes')">
                    <textarea class="textarea" rows="2" [id]="inputId(i, 'notes')" [formField]="text(node, 'notes')" [attr.aria-label]="labelOf('notes') + ', row ' + (i + 1)" [attr.aria-invalid]="partErrors(node, 'notes').length > 0 || null" [attr.aria-describedby]="partErrors(node, 'notes').length > 0 ? inputId(i, 'notes') + '-err' : null"></textarea>
                    <app-field-errors [for]="inputId(i, 'notes') + '-err'" [errors]="partErrors(node, 'notes')" />
                  </td>
                </tr>
              }
            </tbody>
          }
        </table>
        @if (isList()) {
          <div><button class="btn btn--sm" type="button" data-add (click)="add()"><app-icon name="plus" size="xs" />Add server</button></div>
        }
      }
      <app-field-errors [for]="id + '-err'" [errors]="errors()" />
    </div>

    <ng-template #notesButton let-node let-i="i">
      <button class="btn btn--icon btn--quiet" type="button" [attr.aria-label]="labelOf('notes') + ', row ' + (i + 1)" [attr.aria-expanded]="notesShown(node)" [attr.aria-controls]="notesShown(node) ? inputId(i, 'notes') : null" (click)="toggleNotes(node, i)">
        <app-icon name="edit" />
      </button>
    </ng-template>
  `,
})
export class ServerEditor extends ItemsEditorBase {
  private readonly lookups = inject(LookupsService);

  protected readonly itemType = 'server';
  protected readonly firstPart = 'host';
  private readonly openNotes = signal<ReadonlySet<FieldTree<unknown>>>(new Set());

  /** The parts the template chooses (the server type's `columns` setting). */
  private readonly columns = computed(() => serverColumns(this.field()));

  /** The table's columns after the environment, in the samples' order. */
  protected readonly shown = computed(() => ORDER.filter((column) => this.columns().includes(column)));

  /** True when the template chose its own columns rather than the default set. */
  protected readonly custom = computed(() => this.columns().length !== DEFAULT_COLUMNS.length || this.columns().some((c) => !DEFAULT_COLUMNS.includes(c)));

  /** How many cells a row has: the environment, the chosen parts and the actions. */
  protected readonly width = computed(() => (this.shows('environment') ? 1 : 0) + this.shown().length + 1);

  /** "This template asks for host, DNS aliases, platform and environment. IP, role and URL aren't used here." */
  protected readonly columnNote = computed(() => {
    const asked = [...this.shown(), ...(this.shows('environment') ? ['environment' as const] : [])].map((c) => SPOKEN[c]);
    const unused = (['ips', 'role', 'url'] as const).filter((c) => !this.columns().includes(c)).map((c) => SPOKEN[c]);
    return `This template asks for ${sentence(asked)}.${unused.length > 0 ? ` ${sentence(unused).charAt(0).toUpperCase()}${sentence(unused).slice(1)} ${unused.length === 1 ? 'isn’t' : 'aren’t'} used here.` : ''}`;
  });

  protected shows(column: ServerColumn): boolean {
    return this.columns().includes(column);
  }

  protected cssOf(column: ServerColumn): string {
    return column in TEXT_COLUMNS ? TEXT_COLUMNS[column as keyof typeof TEXT_COLUMNS].css : '';
  }

  protected monoOf(column: ServerColumn): boolean {
    return column in TEXT_COLUMNS && TEXT_COLUMNS[column as keyof typeof TEXT_COLUMNS].mono;
  }

  protected part(node: FieldTree<unknown>, key: string): FieldTree<unknown> {
    return partOf(node, key)!;
  }

  /** The active environments to choose from, and the server's own even if it has been retired since. */
  protected environments(node: FieldTree<unknown>): readonly { readonly code: string; readonly label: string }[] {
    const current = member(node().value(), 'environment');
    const offered = this.lookups.values('Environment').filter((environment) => environment.isActive || environment.code === current);
    return current && !offered.some((environment) => environment.code === current) ? [...offered, { code: current, label: current }] : offered;
  }

  protected notesShown(node: FieldTree<unknown>): boolean {
    return this.openNotes().has(node) || member(node().value(), 'notes') !== null || this.partErrors(node, 'notes').length > 0;
  }

  protected toggleNotes(node: FieldTree<unknown>, index: number): void {
    const open = !this.openNotes().has(node);
    this.openNotes.update((nodes) => {
      const next = new Set(nodes);
      if (open) {
        next.add(node);
      } else {
        next.delete(node);
      }

      return next;
    });
    if (open) {
      this.focusLater(`#${this.inputId(index, 'notes')}`);
    }
  }
}
