import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

export type IconName =
  | 'ack' | 'alert' | 'archive' | 'arrow' | 'bell' | 'bold' | 'book' | 'cal' | 'cert' | 'check' | 'chev' | 'chevl' | 'clock' | 'code' | 'copy' | 'dash'
  | 'db' | 'dn' | 'down' | 'download' | 'edit' | 'export' | 'ext' | 'eye' | 'eyeoff' | 'file' | 'filter' | 'history' | 'image'
  | 'info' | 'italic' | 'key' | 'layers' | 'link' | 'list' | 'lock' | 'log' | 'logout' | 'mail' | 'monitor' | 'moon' | 'olist' | 'palette' | 'paper' | 'plus'
  | 'retry' | 'search' | 'send' | 'server' | 'sun' | 'systems' | 'template' | 'trash' | 'unlink' | 'up' | 'upload' | 'user' | 'x' | 'zip';

/**
 * An icon from the Direction A samples' symbol set, drawn inline (no sprite file, nothing loaded from elsewhere). It is
 * decoration: hidden from screen readers, so the control around it carries the name. The host takes no box
 * (display: contents), so the SVG sits where the sample's does.
 */
@Component({
  selector: 'app-icon',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <svg [attr.class]="classes()" viewBox="0 0 24 24" aria-hidden="true" focusable="false">
      @switch (name()) {
        @case ('ack') { <svg:path d="M6 16V11a6 6 0 0 1 12 0v5l1.5 2h-15z"/><svg:path d="M9.5 11.5l2 2 3.5-3.5"/> }
        @case ('alert') { <svg:path d="M12 3.5L2.5 20h19z"/><svg:path d="M12 10v4.5M12 17.3v.2"/> }
        @case ('archive') { <svg:rect x="3" y="4" width="18" height="5" rx="1"/><svg:path d="M5 9v11h14V9M10 13h4"/> }
        @case ('arrow') { <svg:path d="M4 12h15M13 6l6 6-6 6"/> }
        @case ('bell') { <svg:path d="M6 16V11a6 6 0 0 1 12 0v5l1.5 2h-15z"/><svg:path d="M10 20.5a2 2 0 0 0 4 0"/> }
        @case ('bold') { <svg:path d="M7 4h6a4 4 0 0 1 0 8H7zM7 12h7a4 4 0 0 1 0 8H7z"/> }
        @case ('book') { <svg:path d="M5 4.5A1.5 1.5 0 0 1 6.5 3H19v15H6.5A1.5 1.5 0 0 0 5 19.5z"/><svg:path d="M5 19.5A1.5 1.5 0 0 0 6.5 21H19v-3"/><svg:path d="M9 7h6"/> }
        @case ('cal') { <svg:rect x="3.5" y="5" width="17" height="15" rx="1"/><svg:path d="M3.5 10h17M8 3v4M16 3v4"/> }
        @case ('cert') { <svg:rect x="3" y="4" width="18" height="12" rx="1"/><svg:path d="M7 8h10M7 11.5h5"/><svg:circle cx="16" cy="14" r="2.5"/><svg:path d="M14.5 16l-.5 4.5 2-1 2 1-.5-4.5"/> }
        @case ('check') { <svg:path d="M5 12.5l4.5 4.5L19 7.5"/> }
        @case ('chev') { <svg:path d="M9 6l6 6-6 6"/> }
        @case ('chevl') { <svg:path d="M15 6l-6 6 6 6"/> }
        @case ('clock') { <svg:circle cx="12" cy="12" r="9"/><svg:path d="M12 7v5l3 2"/> }
        @case ('code') { <svg:path d="M8 7l-5 5 5 5M16 7l5 5-5 5"/> }
        @case ('copy') { <svg:rect x="8" y="8" width="12" height="12" rx="1"/><svg:path d="M16 8V4H4v12h4"/> }
        @case ('dash') { <svg:rect x="3" y="3" width="7.5" height="9" rx="1"/><svg:rect x="13.5" y="3" width="7.5" height="5" rx="1"/><svg:rect x="13.5" y="11" width="7.5" height="10" rx="1"/><svg:rect x="3" y="15" width="7.5" height="6" rx="1"/> }
        @case ('db') { <svg:ellipse cx="12" cy="5.5" rx="7" ry="2.5"/><svg:path d="M5 5.5v13c0 1.4 3.1 2.5 7 2.5s7-1.1 7-2.5v-13"/><svg:path d="M5 12c0 1.4 3.1 2.5 7 2.5s7-1.1 7-2.5"/> }
        @case ('dn') { <svg:path d="M12 5v14M6 13l6 6 6-6"/> }
        @case ('down') { <svg:path d="M6 9l6 6 6-6"/> }
        @case ('download') { <svg:path d="M12 4v11M7 10l5 5 5-5"/><svg:path d="M4 15v4a1 1 0 0 0 1 1h14a1 1 0 0 0 1-1v-4"/> }
        @case ('edit') { <svg:path d="M4 20h4L19 9l-4-4L4 16v4z"/><svg:path d="M13.5 6.5l4 4"/> }
        @case ('export') { <svg:path d="M12 15V3M7 8l5-5 5 5"/><svg:path d="M5 14v6h14v-6"/> }
        @case ('ext') { <svg:path d="M14 4h6v6M20 4l-9 9M18 14v6H4V6h6"/> }
        @case ('eye') { <svg:path d="M2 12s3.6-7 10-7 10 7 10 7-3.6 7-10 7S2 12 2 12z"/><svg:circle cx="12" cy="12" r="3"/> }
        @case ('eyeoff') { <svg:path d="M3 3l18 18"/><svg:path d="M10.6 5.1A10 10 0 0 1 12 5c6.4 0 10 7 10 7a17 17 0 0 1-3 3.8M6.5 6.6A17 17 0 0 0 2 12s3.6 7 10 7a9.6 9.6 0 0 0 4.4-1.1"/> }
        @case ('file') { <svg:path d="M6 3h8l4 4v14H6z"/><svg:path d="M14 3v4h4"/> }
        @case ('filter') { <svg:path d="M4 5h16l-6 7.5V19l-4 2v-8.5z"/> }
        @case ('history') { <svg:path d="M3.5 12a8.5 8.5 0 1 0 2.6-6.1L3.5 8.5"/><svg:path d="M3.5 3.5v5h5"/><svg:path d="M12 8v4l3 2"/> }
        @case ('image') { <svg:rect x="3" y="4" width="18" height="16" rx="1"/><svg:circle cx="9" cy="10" r="2"/><svg:path d="M21 16l-5-5-8 9"/> }
        @case ('info') { <svg:circle cx="12" cy="12" r="9"/><svg:path d="M12 11v6M12 7.5v.2"/> }
        @case ('italic') { <svg:path d="M11 4h8M5 20h8M15 4L9 20"/> }
        @case ('key') { <svg:circle cx="8" cy="15" r="4"/><svg:path d="M11 12l9-9M16.5 6.5l3 3M14 9l2 2"/> }
        @case ('layers') { <svg:path d="M12 3l9 5-9 5-9-5z"/><svg:path d="M3 13l9 5 9-5"/> }
        @case ('link') { <svg:path d="M10 14a4 4 0 0 0 5.7 0l3-3a4 4 0 0 0-5.7-5.7l-1 1"/><svg:path d="M14 10a4 4 0 0 0-5.7 0l-3 3a4 4 0 0 0 5.7 5.7l1-1"/> }
        @case ('list') { <svg:path d="M9 6h11M9 12h11M9 18h11M4.5 6h.01M4.5 12h.01M4.5 18h.01"/> }
        @case ('lock') { <svg:rect x="5" y="11" width="14" height="10" rx="1"/><svg:path d="M8 11V7a4 4 0 0 1 8 0v4"/> }
        @case ('log') { <svg:path d="M6 3h9l4 4v14H6z"/><svg:path d="M9 11h7M9 14.5h7M9 18h4"/> }
        @case ('logout') { <svg:path d="M15 4h4v16h-4"/><svg:path d="M10 8l-4 4 4 4M6 12h11"/> }
        @case ('mail') { <svg:rect x="3" y="5" width="18" height="14" rx="1"/><svg:path d="M3.5 6l8.5 7 8.5-7"/> }
        @case ('monitor') { <svg:rect x="3" y="4" width="18" height="12" rx="1"/><svg:path d="M8 20h8M12 16v4"/> }
        @case ('moon') { <svg:path d="M20 14.5A8 8 0 0 1 9.5 4a8 8 0 1 0 10.5 10.5z"/> }
        @case ('olist') { <svg:path d="M10 6h10M10 12h10M10 18h10M4 4.5h1.5V9M4 14h2.5L4 18h2.5"/> }
        @case ('palette') { <svg:path d="M12 3a9 9 0 1 0 0 18c1.2 0 1.8-.8 1.8-1.7 0-1.3-1-1.6-1-2.6 0-.8.6-1.4 1.5-1.4H17a4 4 0 0 0 4-4c0-4.6-4-8.3-9-8.3z"/><svg:circle cx="7.5" cy="11" r="1.2"/><svg:circle cx="10" cy="7" r="1.2"/><svg:circle cx="15" cy="7.5" r="1.2"/> }
        @case ('paper') { <svg:path d="M20 11.5l-8 8a5 5 0 0 1-7-7l8.5-8.5a3.3 3.3 0 0 1 4.7 4.7L9.7 17a1.7 1.7 0 0 1-2.4-2.4l7.5-7.5"/> }
        @case ('plus') { <svg:path d="M12 5v14M5 12h14"/> }
        @case ('retry') { <svg:path d="M20 12a8 8 0 1 1-2.3-5.7"/><svg:path d="M20 4v5h-5"/> }
        @case ('search') { <svg:circle cx="11" cy="11" r="6.5"/><svg:path d="M20 20l-4.2-4.2"/> }
        @case ('send') { <svg:path d="M21 3L10 14"/><svg:path d="M21 3l-7 18-4-7-7-4z"/> }
        @case ('server') { <svg:rect x="4" y="4" width="16" height="6" rx="1"/><svg:rect x="4" y="14" width="16" height="6" rx="1"/><svg:path d="M8 7h.01M8 17h.01"/> }
        @case ('sun') { <svg:circle cx="12" cy="12" r="4"/><svg:path d="M12 2.5v2M12 19.5v2M4.6 4.6l1.4 1.4M18 18l1.4 1.4M2.5 12h2M19.5 12h2M4.6 19.4L6 18M18 6l1.4-1.4"/> }
        @case ('systems') { <svg:rect x="3" y="4" width="18" height="7" rx="1"/><svg:rect x="3" y="13" width="18" height="7" rx="1"/><svg:path d="M7 7.5h.01M7 16.5h.01M11 7.5h6M11 16.5h6"/> }
        @case ('template') { <svg:rect x="3" y="3" width="18" height="18" rx="1"/><svg:path d="M3 9h18M9 9v12"/> }
        @case ('trash') { <svg:path d="M4 7h16M10 11v6M14 11v6M6 7l1 13h10l1-13M9 7V4h6v3"/> }
        @case ('unlink') { <svg:path d="M10 14a4 4 0 0 0 5.7 0l3-3a4 4 0 0 0-5.7-5.7l-1 1"/><svg:path d="M14 10a4 4 0 0 0-5.7 0l-3 3a4 4 0 0 0 5.7 5.7l1-1"/><svg:path d="M4 4l16 16"/> }
        @case ('up') { <svg:path d="M12 19V5M6 11l6-6 6 6"/> }
        @case ('upload') { <svg:path d="M12 15V4M7 9l5-5 5 5"/><svg:path d="M4 15v4a1 1 0 0 0 1 1h14a1 1 0 0 0 1-1v-4"/> }
        @case ('user') { <svg:circle cx="12" cy="8" r="4"/><svg:path d="M4 21a8 8 0 0 1 16 0"/> }
        @case ('x') { <svg:path d="M6 6l12 12M18 6L6 18"/> }
        @case ('zip') { <svg:path d="M6 3h8l5 5v13H6z"/><svg:path d="M14 3v5h5"/><svg:path d="M10 6h2M10 9h2M10 12h2M10 15h2v3h-2z"/> }
      }
    </svg>
  `,
  styles: `:host { display: contents; }`,
})
export class Icon {
  readonly name = input.required<IconName>();

  /** xs 14 px, sm 16 px (the default), md 20 px. */
  readonly size = input<'xs' | 'sm' | 'md'>('sm');

  protected readonly classes = computed(() => (this.size() === 'sm' ? 'ico' : `ico ico--${this.size()}`));
}
