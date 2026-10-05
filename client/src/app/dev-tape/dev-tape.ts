import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { DEVELOPMENT_BUILD } from '../app-info';

/** The amber tape that says this is a development server. Only a development build shows it; production shows nothing. */
@Component({
  selector: 'app-dev-tape',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (development) {
      <div class="devtape">
        <span class="devtape__hz" aria-hidden="true"></span>
        <p class="devtape__txt"><span class="devtape__word">DEVELOPMENT</span><span>Test server. Nothing here is production data.</span></p>
        <span class="devtape__hz" aria-hidden="true"></span>
      </div>
    }
  `,
  styles: `
    :host { display: block; }
    .devtape {
      display: flex; align-items: stretch; min-height: var(--tape-h);
      background: var(--c-amber); color: var(--c-on-amber);
      border-bottom: var(--line-2) solid var(--c-on-amber);
    }
    .devtape__hz {
      flex: 1 1 0; min-width: var(--s-6);
      background: repeating-linear-gradient(-45deg, var(--c-on-amber) 0 var(--tape-stripe), var(--c-amber) var(--tape-stripe) calc(var(--tape-stripe) * 2));
    }
    .devtape__txt {
      flex: none; display: flex; align-items: center; gap: var(--s-3); padding: 0 var(--s-4);
      font-size: var(--fs-sm); font-weight: 600;
    }
    .devtape__word { font: 700 var(--fs-lg)/1 var(--f-label); letter-spacing: var(--tracking-wide); }
    @media (max-width: 760px) {
      .devtape__txt { padding: 0 var(--s-3); font-size: var(--fs-xs); }
      .devtape__txt span:last-child { display: none; }
    }
    @media (forced-colors: active) {
      .devtape__hz { forced-color-adjust: none; }
    }
  `,
})
export class DevTape {
  protected readonly development = inject(DEVELOPMENT_BUILD);
}
