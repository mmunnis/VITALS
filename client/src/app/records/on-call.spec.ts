import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import type { KnowledgeEntry, RecordResponse } from '../api/types';
import { CLOCK } from '../shared/dates';
import { words } from '../testing';
import { OnCall } from './on-call';
import { HARBOR_ENTRIES, feed, harbor } from './testing';

describe('OnCall', () => {
  beforeEach(() => TestBed.configureTestingModule({ providers: [provideRouter([]), { provide: CLOCK, useValue: () => new Date('2026-10-03T12:00:00Z') }] }));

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
});
