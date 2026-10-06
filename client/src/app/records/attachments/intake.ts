import { ChangeDetectionStrategy, Component, Injector, afterNextRender, computed, effect, inject, input, signal } from '@angular/core';
import { fileSize } from '../../fields/types/attachment';
import { uniqueId } from '../../fields/values';
import { Icon } from '../../shared/icon';
import { INLINE, extensionOf, kindName, plateCode } from './files';
import { type Upload, type UploadState, UploadQueue } from './uploads';

/** How many ticks the meter has (the reveal countdown's ticks, in the sample). */
export const TICKS = 24;

/**
 * The files on their way in (the approved sample uploads.html: "the intake list"): one row each, with its kind and size,
 * where it is (added, uploading with its meter, waiting, refused or stopped, with why and what to do) and what can be
 * done (Cancel, Try again, take it off the list). A summary counts them, and offers to clear the list once nothing is
 * on its way. A file refused or stopped is said aloud as it happens (an added one is said by the page's message).
 */
@Component({
  selector: 'app-intake',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="intake" [attr.aria-labelledby]="heading() ? id + '-t' : null" [attr.aria-label]="heading() ? null : label()">
      @if (heading(); as heading) {
        <div class="intake__strip">
          <h3 class="intake__title" [id]="id + '-t'">{{ heading }}</h3>
          <span class="intake__sum">
            @for (part of summary(); track part.word; let last = $last) {
              <span><b>{{ part.count }}</b> {{ part.word }}</span>
              @if (!last) {
                <span aria-hidden="true">·</span>
              }
            }
            @if (queue.settled()) {
              <button class="btn btn--sm" type="button" (click)="clear()">Clear list</button>
            }
          </span>
        </div>
      }
      <ol class="ups">
        @for (u of uploads(); track u.id) {
          <li class="up" [class.is-done]="u.state === 'done'" [class.is-bad]="u.state === 'refused'" [class.is-stopped]="u.state === 'stopped'">
            <span class="ftype" [class.ftype--img]="inline(u)" [class.ftype--bad]="u.state === 'refused'" aria-hidden="true">{{ code(u) }}</span>
            <span>
              <span class="up__name">{{ u.file.name }}</span>
              <span class="up__meta"><span>{{ kind(u) }} · {{ size(u.file.size) }}</span></span>
            </span>
            <span class="up__end">
              @switch (u.state) {
                @case ('waiting') {
                  <span class="stag stag--quiet"><span>Waiting</span></span>
                }
                @case ('up') {
                  <span class="stag"><span>Uploading</span></span>
                }
                @case ('done') {
                  <span class="stag stag--go"><span><app-icon name="check" size="xs" />Added</span></span>
                }
                @case ('refused') {
                  <span class="stag stag--outline-crit"><span><app-icon name="alert" size="xs" />Refused</span></span>
                }
                @case ('stopped') {
                  <span class="stag stag--outline-crit"><span><app-icon name="alert" size="xs" />Stopped</span></span>
                }
              }
              @if (u.state === 'up' || u.state === 'waiting') {
                <button class="btn btn--sm btn--quiet" type="button" (click)="queue.cancel(u.id)">Cancel<span class="sr-only"> {{ u.file.name }}</span></button>
              } @else if (u.state === 'stopped') {
                <button class="btn btn--sm" type="button" (click)="queue.retry(u.id)"><app-icon name="retry" size="xs" />Try again<span class="sr-only"> {{ u.file.name }}</span></button>
                <button class="btn btn--sm btn--icon btn--quiet" type="button" [attr.aria-label]="'Remove ' + u.file.name + ' from the list'" (click)="queue.dismiss(u.id)"><app-icon name="x" /></button>
              } @else if (u.state === 'refused') {
                <button class="btn btn--sm btn--icon btn--quiet" type="button" [attr.aria-label]="'Dismiss ' + u.file.name" (click)="queue.dismiss(u.id)"><app-icon name="x" /></button>
              }
            </span>
            @if (u.state === 'up' || u.state === 'waiting' || u.state === 'stopped') {
              <span class="up__bar" role="progressbar" aria-valuemin="0" aria-valuemax="100" [attr.aria-valuenow]="percent(u)" [attr.aria-label]="u.file.name + ' uploaded'">
                <span class="meter" aria-hidden="true">
                  @for (tick of ticks; track $index) {
                    <i [class.on]="$index < lit(u)"></i>
                  }
                </span>
                @if (u.state === 'waiting') {
                  <span class="up__pct up__pct--wait">Starts when one finishes</span>
                } @else {
                  <span class="up__pct">{{ percent(u) }}% · {{ size(u.loaded) }} of {{ size(u.total) }}</span>
                }
              </span>
            }
            @if (u.problem; as problem) {
              <p class="ferror up__why">
                <app-icon name="alert" size="xs" />
                <span>
                  {{ problem.title }}
                  @if (problem.fix) {
                    <span class="ferror__fix">{{ problem.fix }}</span>
                  }
                </span>
              </p>
            }
          </li>
        }
      </ol>
      <p class="sr-only" aria-live="polite">{{ said() }}</p>
    </section>
  `,
})
export class Intake {
  protected readonly queue = inject(UploadQueue);

  readonly uploads = input.required<readonly Upload[]>();

  /** The strip's title ("Adding files to Harbor HR"); none in an attachment field, which names itself. */
  readonly heading = input<string | null>(null);

  /** The list's name when it has no heading ("Uploading into Runbooks"). */
  readonly label = input('Uploading');

  protected readonly id = uniqueId('intake');
  protected readonly ticks = Array.from({ length: TICKS });

  /** What the live region last said: the files just refused or stopped. */
  protected readonly said = signal('');
  private readonly seen = new Map<number, UploadState>();

  constructor() {
    const injector = inject(Injector);
    effect(() => {
      const news: string[] = [];
      for (const u of this.uploads()) {
        if (this.seen.get(u.id) !== u.state) {
          this.seen.set(u.id, u.state);
          if ((u.state === 'refused' || u.state === 'stopped') && u.problem) {
            news.push(`${u.file.name} ${u.state}. ${u.problem.title}`);
          }
        }
      }

      // Said after the region is on the page, so a list that opens with a refusal still says it.
      if (news.length > 0) {
        afterNextRender(() => this.said.set(news.join(' ')), { injector });
      }
    });
  }

  /** Takes this list's finished, refused and stopped files off it. */
  protected clear(): void {
    this.queue.clear(this.uploads().map((u) => u.id));
  }

  protected readonly summary = computed(() => {
    const count = (state: Upload['state']) => this.uploads().filter((u) => u.state === state).length;
    return [
      { count: count('done'), word: 'added' },
      { count: count('up'), word: 'uploading' },
      { count: count('waiting'), word: 'waiting' },
      { count: count('refused'), word: 'refused' },
      { count: count('stopped'), word: 'stopped' },
    ].filter((part) => part.count > 0);
  });

  protected code(u: Upload): string {
    return plateCode(u.file.name);
  }

  protected kind(u: Upload): string {
    return kindName(u.file.name);
  }

  protected inline(u: Upload): boolean {
    return INLINE.has(extensionOf(u.file.name)) && u.state !== 'refused';
  }

  protected size(bytes: number): string {
    return bytes === 0 ? '0 KB' : fileSize(bytes);
  }

  protected percent(u: Upload): number {
    return u.total > 0 ? Math.min(100, Math.round((u.loaded / u.total) * 100)) : 0;
  }

  protected lit(u: Upload): number {
    return Math.round((this.percent(u) / 100) * TICKS);
  }
}
