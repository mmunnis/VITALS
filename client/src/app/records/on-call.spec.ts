import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import type { KnowledgeEntry, RecordResponse } from '../api/types';
import { CLOCK } from '../shared/dates';
import { ToastService } from '../shared/toast.service';
import { words } from '../testing';
import { Downloads, type ExportedFile, onCallFileName } from './export.service';
import { OnCall } from './on-call';
import { HARBOR_ENTRIES, HARBOR_ID, feed, harbor } from './testing';

describe('OnCall', () => {
  let saved: ExportedFile[];
  let toasts: string[];

  beforeEach(() => {
    saved = [];
    toasts = [];
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: CLOCK, useValue: () => new Date('2026-10-03T12:00:00Z') },
        // As in a browser, handing over the file clicks a link: a click outside the menu.
        { provide: Downloads, useValue: { save: (file: ExportedFile) => (saved.push(file), document.body.click()) } },
        { provide: ToastService, useValue: { show: (text: string) => toasts.push(text) } },
      ],
    });
  });

  async function render(record: RecordResponse, entries: KnowledgeEntry[] = HARBOR_ENTRIES, system?: RecordResponse): Promise<HTMLElement> {
    const fixture = TestBed.createComponent(OnCall);
    fixture.componentRef.setInput('record', record);
    fixture.componentRef.setInput('entries', entries);
    fixture.componentRef.setInput('system', system);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  function section(page: HTMLElement, label: string): Element | undefined {
    return [...page.querySelectorAll('.oncall__sec')].find((s) => s.querySelector('.label')?.textContent?.startsWith(label));
  }

  it('names the record and its class, and links the first production URL with a copy button', async () => {
    const page = await render(harbor());

    expect(page.querySelector('aside')?.getAttribute('aria-labelledby')).toBe('oncall-title');
    expect(words(page.querySelector('.oncall__head'))).toBe('On call Harbor HR · Class A');
    const url = section(page, 'Production URL')!;
    expect(url.querySelector('a')?.getAttribute('href')).toBe('https://harbor.riverton.example/');
    expect(url.querySelector('a')?.getAttribute('rel')).toBe('noopener noreferrer');
    expect(url.querySelector('button')?.getAttribute('aria-label')).toBe('Copy production URL');
  });

  it('leaves the production URL out when no production server has one', async () => {
    const page = await render(harbor({ values: { ...harbor().values, environments: [{ host: 'hrapp-i01', environment: 'Integration', url: 'https://harbor-int.riverton.example' }] } }));

    expect(section(page, 'Production URL')).toBeUndefined();
  });

  it('lists who to call, in order, with phone links', async () => {
    const page = await render(harbor());
    const who = section(page, 'Who to call')!;

    expect(who.querySelector('.label')?.textContent).toBe('Who to call');
    expect([...who.querySelectorAll('li')].map((li) => words(li))).toEqual(['1 HRIS Team Primary support (team) x4400', '2 Dana Whitfield System owner x4412']);
    expect(who.querySelector('a.who__tel')?.getAttribute('href')).toBe('tel:x4400');
  });

  it('shows a component’s system’s contacts when it has none, and says whose they are', async () => {
    const page = await render(feed(), [HARBOR_ENTRIES[0]!], harbor());
    const who = section(page, 'Who to call')!;

    expect(who.querySelector('.label')?.textContent).toBe('Who to call · from Harbor HR');
    expect(who.querySelectorAll('li')).toHaveLength(2);
    expect(words(page.querySelector('.oncall__head'))).toBe('On call Payroll export feed · Class A');
  });

  it('says when nobody is recorded to call', async () => {
    const page = await render(harbor({ values: {} }));

    expect(words(section(page, 'Who to call'))).toBe('Who to call No support contacts recorded yet.');
  });

  it('lists the three newest problems, each linked to its entry on the page', async () => {
    const page = await render(harbor());
    const links = [...section(page, 'Top problems')!.querySelectorAll('a')];

    expect(links.map((a) => words(a))).toEqual([
      'KB-0031 Payroll export fails with SFTP timeout',
      'KB-0027 Users stuck in a “Session expired” loop after sign-in',
      'KB-0024 Timecards missing for new hires',
    ]);
    expect(links[0]!.getAttribute('href')).toBe('/#kb-0031');
  });

  it('watches the certificates and secrets that expire within 30 days, its components’ included', async () => {
    const page = await render(harbor());
    const notes = [...section(page, 'Watch')!.querySelectorAll('.oncall__note')];

    expect(notes.map((n) => words(n))).toEqual([
      'Cert 12 d harbor.riverton.example expires Oct 15.',
      'Secret 28 d svc_harbor_sftp expires Oct 31 (Payroll export feed).',
    ]);
    expect(notes[0]!.querySelector('.stag')?.className).toBe('stag stag--warn');
  });

  it('watches nothing on an archived record, and says why', async () => {
    const page = await render(harbor({ isArchived: true }));

    expect(words(section(page, 'Watch'))).toBe('Watch Archived records are left out of expiry reminders.');
  });

  it('marks an expired item critical, and says when nothing expires soon', async () => {
    const expired = await render(harbor({ expiring: [{ recordId: harbor().id, recordName: 'Harbor HR', fieldKey: 'certificates', itemId: 'k1', kind: 'certificate', name: 'old.riverton.example', expiresOn: '2026-09-30' }] }));
    expect(words(section(expired, 'Watch')!.querySelector('.oncall__note'))).toBe('Cert expired old.riverton.example expired Sep 30.');
    expect(section(expired, 'Watch')!.querySelector('.stag')?.className).toBe('stag stag--crit');

    const calm = await render(harbor({ expiring: [] }), []);
    expect(words(section(calm, 'Watch'))).toBe('Watch Nothing expires within 30 days.');
    expect(section(calm, 'Top problem')).toBeUndefined();
  });

  describe('Export on-call summary', () => {
    it('opens a menu of four formats, the first focused, and says what the summary holds', async () => {
      const fixture = TestBed.createComponent(OnCall);
      fixture.componentRef.setInput('record', harbor());
      fixture.componentRef.setInput('entries', HARBOR_ENTRIES);
      await fixture.whenStable();
      const page = fixture.nativeElement as HTMLElement;
      const button = page.querySelector<HTMLButtonElement>('.oncall__foot .btn')!;
      expect(button.getAttribute('aria-haspopup')).toBe('menu');
      expect(button.getAttribute('aria-expanded')).toBe('false');

      button.click();
      await fixture.whenStable();

      expect(button.getAttribute('aria-expanded')).toBe('true');
      const menu = page.querySelector('[role="menu"]')!;
      expect(menu.getAttribute('aria-labelledby')).toBe('oc-menu-k');
      expect([...menu.querySelectorAll('[role="menuitem"]')].map((item) => words(item))).toEqual([
        'html HTML Opens in any browser, offline .html',
        'pdf PDF One printed page, for the binder .pdf',
        'docx Word One page you can edit .docx',
        'md Markdown For a wiki or a runbook repository .md',
      ]);
      expect(words(page.querySelector('.xmenu__foot'))).toBe('No secret details: only the names and dates in Watch. The export is logged.');
      expect(document.activeElement?.textContent).toContain('HTML');
    });

    it('downloads the chosen format, closes and says so', async () => {
      const fixture = TestBed.createComponent(OnCall);
      fixture.componentRef.setInput('record', harbor());
      fixture.componentRef.setInput('entries', HARBOR_ENTRIES);
      await fixture.whenStable();
      const page = fixture.nativeElement as HTMLElement;
      page.querySelector<HTMLButtonElement>('.oncall__foot .btn')!.click();
      await fixture.whenStable();
      const pdf = page.querySelectorAll<HTMLButtonElement>('[role="menuitem"]')[1]!;

      pdf.click();
      await fixture.whenStable();
      expect(pdf.getAttribute('aria-disabled')).toBe('true');
      expect(words(pdf.querySelector('.xmenu__end'))).toBe('Preparing');
      const request = TestBed.inject(HttpTestingController).expectOne({ method: 'POST', url: `/api/v1/records/${HARBOR_ID}/export/on-call` });
      expect(request.request.body).toEqual({ format: 'pdf' });
      request.flush(new Blob(['%PDF']), { headers: { 'Content-Disposition': "attachment; filename*=UTF-8''Harbor-HR-on-call-2026-10-03.pdf" } });
      await fixture.whenStable();

      expect(saved.map((f) => f.fileName)).toEqual(['Harbor-HR-on-call-2026-10-03.pdf']);
      expect(toasts).toEqual(['Downloaded Harbor-HR-on-call-2026-10-03.pdf.']);
      expect(page.querySelector('[role="menu"]')).toBeNull();
      expect(document.activeElement).toBe(page.querySelector('.oncall__foot .btn'));
    });

    it('moves through the formats with the arrow keys and closes on Escape', async () => {
      const fixture = TestBed.createComponent(OnCall);
      fixture.componentRef.setInput('record', harbor());
      fixture.componentRef.setInput('entries', HARBOR_ENTRIES);
      await fixture.whenStable();
      const page = fixture.nativeElement as HTMLElement;
      const button = page.querySelector<HTMLButtonElement>('.oncall__foot .btn')!;
      button.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowUp', bubbles: true }));
      await fixture.whenStable();
      expect(document.activeElement?.textContent).toContain('Markdown');

      const menu = page.querySelector('[role="menu"]')!;
      menu.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowDown', bubbles: true }));
      expect(document.activeElement?.textContent).toContain('HTML');
      menu.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
      await fixture.whenStable();

      expect(page.querySelector('[role="menu"]')).toBeNull();
      expect(document.activeElement).toBe(button);
    });

    it('says when the summary could not be made', async () => {
      const fixture = TestBed.createComponent(OnCall);
      fixture.componentRef.setInput('record', harbor());
      fixture.componentRef.setInput('entries', HARBOR_ENTRIES);
      await fixture.whenStable();
      const page = fixture.nativeElement as HTMLElement;
      page.querySelector<HTMLButtonElement>('.oncall__foot .btn')!.click();
      await fixture.whenStable();

      page.querySelector<HTMLButtonElement>('[role="menuitem"]')!.click();
      TestBed.inject(HttpTestingController).expectOne({ method: 'POST' }).flush(new Blob(['{}']), { status: 500, statusText: 'Server Error' });
      await fixture.whenStable();

      expect(saved).toEqual([]);
      expect(toasts).toEqual(['The on-call summary couldn’t be made. Try again; if it fails again, try another format.']);
    });

    it('names the file as the API does', () => {
      expect(onCallFileName('Harbor HR', '2026-10-03', 'docx')).toBe('Harbor-HR-on-call-2026-10-03.docx');
      expect(onCallFileName('日本語', '2026-10-03', 'md')).toBe('export-on-call-2026-10-03.md');
    });
  });
});
