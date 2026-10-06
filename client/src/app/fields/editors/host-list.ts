import { ChangeDetectionStrategy, Component, ElementRef, Injector, afterNextRender, computed, inject, input, viewChild } from '@angular/core';
import type { FieldTree } from '@angular/forms/signals';
import { Icon } from '../../shared/icon';
import { asArray, uniqueId } from '../values';
import { FieldErrorsView, item, messagesOf } from './editor-base';

/** What separates host names typed or pasted together. */
const SEPARATORS = /[\s,;]+/;

/**
 * Host names as chips in one box (the database server sample's DNS aliases): Enter, a comma or leaving the box adds what
 * was typed (several names pasted together become several chips), each chip's cross takes it away, and Backspace in
 * the empty box takes the last one; an Enter that ends an input method's composing is left to it. A name already there
 * isn't added twice. The API checks each name; its message sits on the chip it is about. The value is the list of
 * names, in order.
 */
@Component({
  selector: 'app-host-list',
  imports: [FieldErrorsView, Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="hosts" [class.is-invalid]="problems().length > 0">
      @for (name of names(); track $index; let i = $index) {
        <span class="hchip" [class.is-invalid]="chipErrors(i).length > 0">
          <span class="hchip__v">{{ name }}</span>
          <button type="button" [attr.aria-label]="'Remove ' + name" (click)="remove(i)"><app-icon name="x" size="xs" /></button>
        </span>
      }
      <input #box [id]="inputId()" type="text" autocomplete="off" spellcheck="false" placeholder="Add a host name, then Enter" [attr.aria-label]="label()" [attr.aria-invalid]="problems().length > 0 || null" [attr.aria-describedby]="describedBy()" (keydown)="key($event)" (blur)="add()" (paste)="pasted($event)" />
    </div>
    <app-field-errors [for]="errorId" [errors]="problems()" />
  `,
  styles: `:host { display: contents; }`,
})
export class HostList {
  private readonly injector = inject(Injector);
  private readonly box = viewChild.required<ElementRef<HTMLInputElement>>('box');

  /** The list's node in the page's form: an array of host names. */
  readonly control = input.required<FieldTree<unknown>>();

  /** The input's accessible name ("DNS aliases, row 1"). */
  readonly label = input.required<string>();

  /** The input's id, for a label or a focus target; one is made when none is given. */
  readonly id = input<string | null>(null);

  /** More ids for the input's aria-describedby (the field's help). */
  readonly describedByExtra = input<string | null>(null);

  protected readonly errorId = uniqueId('hl-err');
  private readonly ownId = uniqueId('hl');

  protected readonly inputId = computed(() => this.id() ?? this.ownId);
  protected readonly names = computed(() => asArray(this.control()().value()).filter((name): name is string => typeof name === 'string'));

  /** The messages for the list and for each name, said under the box (each chip is marked too). */
  protected readonly problems = computed(() => [...messagesOf(this.control()), ...this.names().flatMap((_, i) => this.chipErrors(i))]);

  protected readonly describedBy = computed(() => [this.describedByExtra(), this.problems().length > 0 ? this.errorId : null].filter(Boolean).join(' ') || null);

  protected chipErrors(index: number): string[] {
    return messagesOf(item(this.control(), index));
  }

  protected key(event: KeyboardEvent): void {
    const input = event.target as HTMLInputElement;
    if (event.isComposing) {
      return;
    }
    if (event.key === 'Enter' || event.key === ',') {
      event.preventDefault();
      this.add();
    } else if (event.key === 'Backspace' && input.value === '' && this.names().length > 0) {
      event.preventDefault();
      this.remove(this.names().length - 1);
    }
  }

  protected pasted(event: ClipboardEvent): void {
    const text = event.clipboardData?.getData('text') ?? '';
    if (SEPARATORS.test(text.trim())) {
      event.preventDefault();
      this.take(text);
    }
  }

  /** Adds what is in the box. */
  protected add(): void {
    const input = this.box().nativeElement;
    this.take(input.value);
    input.value = '';
  }

  protected remove(index: number): void {
    this.control()().value.update((names) => asArray(names).filter((_, i) => i !== index));
    afterNextRender(() => this.box().nativeElement.focus(), { injector: this.injector });
  }

  private take(text: string): void {
    const have = new Set(this.names().map((name) => name.toLowerCase()));
    const added = text
      .split(SEPARATORS)
      .map((name) => name.trim())
      .filter((name) => name.length > 0 && !have.has(name.toLowerCase()) && have.add(name.toLowerCase()));
    if (added.length > 0) {
      this.control()().value.update((names) => [...asArray(names), ...added]);
    }
  }
}
