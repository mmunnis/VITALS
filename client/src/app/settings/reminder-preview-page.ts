import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, type ElementRef, computed, effect, viewChild } from '@angular/core';
import { RouterLink } from '@angular/router';
import { type ReminderPreview, apiBase } from '../api/types';
import { Icon } from '../shared/icon';
import { loadFailure } from '../shared/problems';

/**
 * What a reminder email looks like (the approved samples reminders-admin.html and reminder-email.html), for
 * Administrators, from the Reminder settings page: the digest the daily run would send them if it went now
 * (`GET reminders/preview`), or a made-up example when nothing would, said so. Its subject, its HTML part as a mail app
 * shows it, and its plain-text part, side by side. Nothing is sent.
 */
@Component({
  selector: 'app-reminder-preview-page',
  imports: [Icon, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './reminder-preview-page.html',
  styles: `
    .mailgrid { display: grid; grid-template-columns: minmax(0, 720px) minmax(0, 1fr); gap: var(--s-6); align-items: start; }
    .mailwin { background: var(--c-raised); border: var(--line-2) solid var(--c-plate-edge); border-radius: var(--r-2); box-shadow: var(--sh-1); overflow: hidden; min-width: 0; }
    .mailwin__strip { display: flex; justify-content: space-between; gap: var(--s-3); flex-wrap: wrap; padding: var(--s-1) var(--s-4); background: var(--c-panel); border-bottom: var(--line) solid var(--c-hairline); font: 600 var(--fs-3xs)/1.6 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; color: var(--c-steel); }
    .mailwin__strip h2 { margin: 0; font: inherit; letter-spacing: inherit; color: var(--c-ink); }
    .mailwin__hdr { display: grid; grid-template-columns: var(--kb-label-w) minmax(0, 1fr); gap: var(--s-1) var(--s-3); margin: 0; padding: var(--s-3) var(--s-4); border-bottom: var(--line-2) solid var(--c-plate-edge); font-size: var(--fs-sm); }
    .mailwin__hdr dd { margin: 0; min-width: 0; overflow-wrap: anywhere; font-weight: 700; font-size: var(--fs-md); }
    .mailframe { display: block; width: 100%; height: 960px; border: 0; background: var(--c-bg); }
    .plain { margin: 0; padding: var(--s-4); font: 400 var(--fs-mono-sm)/1.65 var(--f-mono); color: var(--c-ink); white-space: pre-wrap; overflow-wrap: anywhere; background: var(--c-raised); }
    .mailfoot { margin-top: var(--s-4); }
    @media (max-width: 1100px) { .mailgrid { grid-template-columns: minmax(0, 1fr); } }
    @media (max-width: 700px) {
      .mailwin__hdr { grid-template-columns: minmax(0, 1fr); gap: 0; }
      .mailframe { height: 1200px; }
    }
  `,
})
export class ReminderPreviewPage {
  protected readonly preview = httpResource<ReminderPreview>(() => `${apiBase}/reminders/preview`);

  protected readonly shown = computed(() => (this.preview.hasValue() ? this.preview.value() : undefined));

  protected readonly failure = computed(() => (this.preview.error() ? loadFailure(this.preview.error()) : null));

  private readonly frame = viewChild<ElementRef<HTMLIFrameElement>>('frame');

  constructor() {
    // The email's HTML becomes the frame's document as it is: Angular's sanitizer (a [srcdoc] binding) would strip the
    // inline styles the email is made of. VITALS's own renderer wrote it, every value from a record escaped, and the
    // frame is sandboxed with no permissions at all (no scripts, an origin of its own, no forms, no pop-ups, no
    // navigating this page), its document also under the app's Content-Security-Policy.
    effect(() => {
      const frame = this.frame()?.nativeElement;
      const preview = this.shown();
      if (frame && preview) {
        frame.srcdoc = preview.html;
      }
    });
  }

  protected retry(): void {
    this.preview.reload();
  }
}
