import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

export type AdminIconName = 'at' | 'csv' | 'door' | 'globe' | 'grip' | 'ledger' | 'lookup' | 'org' | 'userplus' | 'users' | 'userx';

/**
 * The admin screens' own icons (the 6a samples' symbols), drawn as `app-icon` draws the shared ones. They live with the
 * admin screens, which load when first opened, so the first screen's bundle doesn't carry them.
 */
@Component({
  selector: 'app-admin-icon',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <svg [attr.class]="classes()" viewBox="0 0 24 24" aria-hidden="true" focusable="false">
      @switch (name()) {
        @case ('at') { <svg:circle cx="12" cy="12" r="4"/><svg:path d="M16 8v5a2.5 2.5 0 0 0 5 0v-1a9 9 0 1 0-3.5 7.1"/> }
        @case ('csv') { <svg:path d="M6 3h8l5 5v13H6z"/><svg:path d="M14 3v5h5"/><svg:path d="M8.5 12h7M8.5 15.5h7M12 12v7"/> }
        @case ('door') { <svg:path d="M14 4h5v16h-5"/><svg:path d="M3 12h11M10 8l4 4-4 4"/> }
        @case ('globe') { <svg:circle cx="12" cy="12" r="9"/><svg:path d="M3 12h18M12 3c2.5 2.6 3.8 5.6 3.8 9s-1.3 6.4-3.8 9c-2.5-2.6-3.8-5.6-3.8-9S9.5 5.6 12 3z"/> }
        @case ('grip') { <svg:path d="M9 6h.01M15 6h.01M9 12h.01M15 12h.01M9 18h.01M15 18h.01"/> }
        @case ('ledger') { <svg:path d="M5 3h11l3 3v15H5z"/><svg:path d="M8.5 8h7M8.5 12h7M8.5 16h4"/><svg:path d="M15 3v3h4"/> }
        @case ('lookup') { <svg:rect x="3" y="4" width="18" height="16" rx="1"/><svg:path d="M3 9.3h18M3 14.7h18M8 4v16"/> }
        @case ('org') { <svg:path d="M4 21V5l8-2v18M12 8h8v13M2 21h20M7 8h2M7 12h2M7 16h2M15 12h2M15 16h2"/> }
        @case ('userplus') { <svg:circle cx="10" cy="8" r="4"/><svg:path d="M3 21a7 7 0 0 1 13-3.6"/><svg:path d="M19 14v6M16 17h6"/> }
        @case ('users') { <svg:circle cx="9" cy="8" r="3.5"/><svg:path d="M2.5 20a6.5 6.5 0 0 1 13 0"/><svg:path d="M16 4.6a3.5 3.5 0 0 1 0 6.8M18 14.2a6.5 6.5 0 0 1 3.5 5.8"/> }
        @case ('userx') { <svg:circle cx="10" cy="8" r="4"/><svg:path d="M3 21a7 7 0 0 1 11.5-5.4"/><svg:path d="M17 15l4 4M21 15l-4 4"/> }
      }
    </svg>
  `,
  styles: `:host { display: contents; }`,
})
export class AdminIcon {
  readonly name = input.required<AdminIconName>();

  /** xs 14 px, sm 16 px (the default), md 20 px. */
  readonly size = input<'xs' | 'sm' | 'md'>('sm');

  protected readonly classes = computed(() => (this.size() === 'sm' ? 'ico' : `ico ico--${this.size()}`));
}
