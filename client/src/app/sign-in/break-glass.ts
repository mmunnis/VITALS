import { ChangeDetectionStrategy, Component, ElementRef, Injector, afterNextRender, inject, model, output } from '@angular/core';

/**
 * Break-glass, while sign-in is SSO only (the SSO samples, sign-in.html): a small "Sign in with a VITALS password" link
 * that opens an amber-edged panel around the password form, which says it is for VITALS administrators when Microsoft
 * isn't working, and that every use is recorded in the audit log. "Use Microsoft sign-in instead" closes it again and
 * puts the focus back on the link. The panel's content (the messages and the form) is the sign-in page's.
 */
@Component({
  selector: 'app-break-glass',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (open()) {
      <section class="bg" aria-labelledby="bg-t">
        <div class="bg__head">
          <div class="bg__k">
            <h2 class="bg__t" id="bg-t">
              <svg class="ico" viewBox="0 0 24 24" aria-hidden="true"><circle cx="8" cy="15" r="4" /><path d="M11 12l9-9M16.5 6.5l3 3M14 9l2 2" /></svg>VITALS password
            </h2>
            <span class="bg__who">Administrators only</span>
          </div>
          <p class="bg__note" id="bg-note">For when Microsoft sign-in isn’t working. Only VITALS administrators can sign in this way, and every sign-in is recorded in the audit log.</p>
        </div>
        <ng-content />
        <button class="linkbtn bg__back" type="button" (click)="close()">Use Microsoft sign-in instead</button>
      </section>
    } @else {
      <p class="bglink">
        <button class="bglink__btn" type="button" aria-expanded="false" (click)="show()">
          <svg class="ico ico--xs" viewBox="0 0 24 24" aria-hidden="true"><circle cx="8" cy="15" r="4" /><path d="M11 12l9-9M16.5 6.5l3 3M14 9l2 2" /></svg>Sign in with a VITALS password
        </button>
      </p>
    }
  `,
  styles: `
    :host { display: block; }
    .bglink { display: flex; justify-content: center; }
    .bglink__btn {
      display: inline-flex; align-items: center; gap: var(--s-1); padding: var(--s-1);
      border: 0; border-radius: var(--r-1); background: none; color: var(--c-steel);
      font-size: var(--fs-sm); font-weight: 500;
      text-decoration: underline; text-underline-offset: 2px; text-decoration-thickness: 1px; text-decoration-color: var(--c-hairline-strong);
    }
    .bglink__btn:hover { color: var(--c-link); text-decoration-color: currentColor; }
    .bg {
      display: flex; flex-direction: column; gap: var(--s-4);
      padding: var(--s-4) var(--s-4) var(--s-4) var(--s-5);
      background: var(--c-raised); border: var(--line) solid var(--c-hairline-strong);
      border-left: var(--s-1) solid var(--c-amber); border-radius: var(--r-1);
    }
    .bg__head { display: flex; flex-direction: column; gap: var(--s-2); }
    .bg__k { display: flex; align-items: center; justify-content: space-between; gap: var(--s-2); flex-wrap: wrap; }
    .bg__t { display: inline-flex; align-items: center; gap: var(--s-2); font: 700 var(--fs-lg)/1.1 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; }
    .bg__who {
      display: inline-flex; align-items: center; gap: var(--s-1); padding: var(--s-0) var(--s-2);
      border: var(--line) solid var(--c-amber-line); border-radius: var(--r-1); background: var(--c-amber-soft); color: var(--c-ink);
      font: 700 var(--fs-3xs)/1.6 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase;
    }
    .bg__note { font-size: var(--fs-sm); color: var(--c-steel); line-height: 1.45; }
    .bg__back { align-self: flex-start; }
    @media (max-width: 760px) { .bg { padding: var(--s-3) var(--s-3) var(--s-4) var(--s-4); } }
    @media (forced-colors: active) {
      .bg { border-left: var(--s-1) solid CanvasText; }
      .bglink__btn:focus-visible { outline: var(--line-2) solid CanvasText; }
    }
  `,
})
export class BreakGlass {
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);

  readonly open = model(false);

  /** The panel opened: the page puts the focus in its form. */
  readonly opened = output();

  protected show(): void {
    this.open.set(true);
    this.opened.emit();
  }

  protected close(): void {
    this.open.set(false);
    afterNextRender(() => this.host.nativeElement.querySelector<HTMLButtonElement>('.bglink__btn')?.focus(), { injector: this.injector });
  }
}
