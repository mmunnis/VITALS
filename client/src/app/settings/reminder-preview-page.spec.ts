import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import type { ReminderPreview } from '../api/types';
import { words } from '../testing';
import { ReminderPreviewPage } from './reminder-preview-page';

const URL = '/api/v1/reminders/preview';

function preview(overrides: Partial<ReminderPreview> = {}): ReminderPreview {
  return {
    subject: 'VITALS: 1 thing needs attention on Harbor HR',
    html: '<!doctype html><html lang="en"><body style="margin:0;background:#E6E9EC;"><p style="color:#111B27;">Hello Dana,</p></body></html>',
    text: 'VITALS reminders · Saturday, October 3, 2026\n\nHello Dana,\n\n* Certificate: harbor.riverton.example (TLS)\n  12 days left',
    isExample: false,
    ...overrides,
  };
}

describe('the reminder email preview', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])] });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  async function open(answer: ReminderPreview = preview()) {
    const fixture = TestBed.createComponent(ReminderPreviewPage);
    TestBed.tick();
    http.expectOne(URL).flush(answer);
    await fixture.whenStable();
    return { fixture, page: fixture.nativeElement as HTMLElement };
  }

  it('shows the subject, the HTML in a frame that can run nothing, and the plain text', async () => {
    const { page } = await open();

    expect(words(page.querySelector('h1'))).toBe('What a reminder email looks like');
    expect(words(page.querySelector('.page-sub'))).toBe('The digest the daily run would send you if it went now, from VITALS as it stands. Nothing is sent.');
    expect(page.querySelector('.notice')).toBeNull();
    expect([...page.querySelectorAll('.mailwin h2')].map(words)).toEqual(['HTML version', 'Plain-text version']);
    expect(words(page.querySelector('.mailwin__hdr'))).toBe('Subject VITALS: 1 thing needs attention on Harbor HR');

    const frame = page.querySelector<HTMLIFrameElement>('iframe.mailframe')!;
    expect(frame.getAttribute('sandbox')).toBe('');
    expect(frame.getAttribute('title')).toBe('The HTML version of the reminder email');
    // The email's own inline styles stay: it is shown as a mail app would show it.
    expect(frame.srcdoc).toBe(preview().html);

    expect(page.querySelector('pre.plain')!.textContent).toBe(preview().text);
    expect(page.querySelector('a[href="/settings/reminders"]')).not.toBeNull();
  });

  it('labels a made-up example as one', async () => {
    const { page } = await open(preview({ subject: 'VITALS: 3 things need attention on Harbor HR and Permit Portal', isExample: true }));

    const notice = page.querySelector('.notice--new')!;
    expect(words(notice.querySelector('.notice__small'))).toBe('Example');
    expect(words(notice.querySelector('h2'))).toBe('An example: nothing is due for you');
    expect(words(notice.querySelector('p'))).toBe(
      'If the run went now, nothing would go to your account’s address, so this is a made-up digest in the windows and repeat on the Reminder settings page. Its records aren’t real, and its links go nowhere.',
    );
    expect([...page.querySelectorAll('.mailwin__strip')].map(words)).toEqual(['HTML version Example', 'Plain-text version Example']);
    expect(words(page.querySelector('.page-sub'))).toBe('One email a day to each system owner and internal support contact with something due, grouped by system. Nothing is sent.');
  });

  it('says when the preview couldn’t be made, and tries again', async () => {
    const fixture = TestBed.createComponent(ReminderPreviewPage);
    TestBed.tick();
    http.expectOne(URL).flush(null, { status: 503, statusText: 'Service Unavailable' });
    await fixture.whenStable();
    const page = fixture.nativeElement as HTMLElement;

    expect(words(page.querySelector('.notice--err h2'))).toBe('The preview couldn’t be made.');
    expect(page.querySelector('iframe')).toBeNull();
    [...page.querySelectorAll('button')].find((b) => words(b) === 'Try again')!.click();
    TestBed.tick();
    http.expectOne(URL).flush(preview());
    await fixture.whenStable();
    expect(page.querySelector('.notice--err')).toBeNull();
    expect(page.querySelector('iframe')).not.toBeNull();
  });
});
