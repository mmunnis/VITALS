import { ChangeDetectionStrategy, Component, Directive, ElementRef, Injector, afterNextRender, computed, inject, input, output, viewChild } from '@angular/core';
import type { FieldTree } from '@angular/forms/signals';
import { Icon } from '../../shared/icon';
import { FIELD_TYPE_REGISTRY, entryOf } from '../field-type';
import { partLabel } from '../part-labels';
import { asArray, asRecord } from '../values';
import { FieldEditorBase, as, item, messagesOf, part } from './editor-base';

/** The nodes of a list's items, in order. Signal forms follows each item, so a moved item keeps its node and messages. */
export function itemNodes(control: FieldTree<unknown>): FieldTree<unknown>[] {
  return asArray(control().value()).map((_, index) => item(control, index)!);
}

/** Adds an item at the end. */
export function addItem(control: FieldTree<unknown>, value: unknown): void {
  control().value.update((items) => [...asArray(items), value]);
}

/** Removes the item at an index. */
export function removeItem(control: FieldTree<unknown>, index: number): void {
  control().value.update((items) => asArray(items).filter((_, i) => i !== index));
}

/** Moves the item at an index up (-1) or down (+1). */
export function moveItem(control: FieldTree<unknown>, index: number, delta: -1 | 1): void {
  control().value.update((items) => {
    const list = [...asArray(items)];
    const target = index + delta;
    if (target < 0 || target >= list.length) {
      return list;
    }

    [list[index], list[target]] = [list[target], list[index]];
    return list;
  });
}

/**
 * Move up, move down and remove, for one item of a list or row of a table (the sample's arrows and bin). The first item
 * has no "up" and the last no "down"; a moved item keeps focus on the arrow that moved it, or on the other one when it
 * reaches an end.
 */
@Component({
  selector: 'app-item-actions',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <span class="nowrap">
      @if (index() > 0) {
        <button class="btn btn--icon btn--quiet" type="button" #up [attr.aria-label]="'Move ' + what() + ' up'" (click)="move(-1)"><app-icon name="up" /></button>
      } @else {
        <span class="btn--icon btn--gap" aria-hidden="true"></span>
      }
      @if (index() < count() - 1) {
        <button class="btn btn--icon btn--quiet" type="button" #down [attr.aria-label]="'Move ' + what() + ' down'" (click)="move(1)"><app-icon name="dn" /></button>
      } @else {
        <span class="btn--icon btn--gap" aria-hidden="true"></span>
      }
      <ng-content />
      <button class="btn btn--icon btn--quiet" type="button" [attr.aria-label]="'Remove ' + what()" (click)="removed.emit()"><app-icon [name]="bin() ? 'trash' : 'x'" /></button>
    </span>
  `,
  styles: `:host { display: contents; }`,
})
export class ItemActions {
  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly up = viewChild<ElementRef<HTMLButtonElement>>('up');
  private readonly down = viewChild<ElementRef<HTMLButtonElement>>('down');

  readonly index = input.required<number>();
  readonly count = input.required<number>();

  /** What the buttons move and remove: "row 2", "Dana Whitfield". */
  readonly what = input.required<string>();

  /** A bin rather than a cross, for table rows (as in the sample). */
  readonly bin = input(false);

  readonly moved = output<-1 | 1>();
  readonly removed = output<void>();

  protected move(delta: -1 | 1): void {
    this.moved.emit(delta);
    afterNextRender(
      () => {
        const same = delta < 0 ? this.up() : this.down();
        const other = delta < 0 ? this.down() : this.up();
        (same ?? other)?.nativeElement.focus();
        if (!same && !other) {
          this.host.nativeElement.parentElement?.focus();
        }
      },
      { injector: this.injector },
    );
  }
}

/**
 * What the editors of contacts, servers, certificates and secrets share: one of them, or a list of them (the list
 * editor hands such a list over whole, as the reading page does), with Add, move and remove, and focus put where the
 * person expects it afterwards.
 */
@Directive()
export abstract class ItemsEditorBase extends FieldEditorBase {
  private readonly types = inject(FIELD_TYPE_REGISTRY);
  private readonly injector = inject(Injector);
  protected readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  /** The type of the items ("server"). */
  protected abstract readonly itemType: string;

  /** The part a new item's form starts at ("host"). */
  protected abstract readonly firstPart: string;

  protected readonly isList = computed(() => Array.isArray(this.control()().value()));
  protected readonly nodes = computed(() => (this.isList() ? itemNodes(this.control()) : [this.control()]));

  /**
   * The items with the key their row is told apart by: the item's id when it has one (so a row keeps its inputs when
   * the record is read again after a save), otherwise its place. Read here, with the nodes, while they are current.
   */
  protected readonly rows = computed(() => {
    const values = this.isList() ? asArray(this.control()().value()) : [this.control()().value()];
    return this.nodes().map((node, index) => {
      const id = asRecord(values[index])?.['id'];
      return { node, key: typeof id === 'string' ? id : index };
    });
  });
  protected readonly errors = computed(() => messagesOf(this.control()));

  protected labelOf(key: string): string {
    return partLabel(this.itemType, key);
  }

  protected text(node: FieldTree<unknown>, key: string): FieldTree<string> {
    return as<string>(part(node, key));
  }

  protected partErrors(node: FieldTree<unknown>, key: string): string[] {
    return messagesOf(part(node, key));
  }

  /** The id of an item's input for a part ("fe-3-0-host"), which labels, messages and focus refer to. */
  protected inputId(index: number, key: string): string {
    return `${this.id}-${index}-${key}`;
  }

  protected add(): void {
    const shape = { key: this.field().key, label: this.field().label, type: this.itemType };
    addItem(this.control(), entryOf(this.types, this.itemType).toDraft(null, shape, this.types));
    this.focusLater(`#${this.inputId(this.nodes().length - 1, this.firstPart)}`);
  }

  protected move(index: number, delta: -1 | 1): void {
    moveItem(this.control(), index, delta);
  }

  /** Removes an item, and puts focus on the Add button that is left. */
  protected remove(index: number): void {
    removeItem(this.control(), index);
    this.focusLater('[data-add]');
  }

  /** Puts focus on an element once it is on the page (an item's editor may still be loading). */
  protected focusLater(selector: string): void {
    afterNextRender(() => this.focusWhenThere(selector, 20), { injector: this.injector });
  }

  private focusWhenThere(selector: string, tries: number): void {
    const target = this.host.nativeElement.querySelector<HTMLElement>(selector);
    if (target) {
      target.focus();
    } else if (tries > 0) {
      setTimeout(() => this.focusWhenThere(selector, tries - 1), 25);
    }
  }
}
