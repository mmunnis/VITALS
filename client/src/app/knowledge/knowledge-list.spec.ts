import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, type TestRequest, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import type { KnowledgeListItem } from '../api/types';
import { PreferencesService } from '../preferences/preferences.service';
import { CLOCK } from '../shared/dates';
import { FILTER_DELAY_MS } from '../shared/debounced';
import { ToastService } from '../shared/toast.service';
import { words } from '../testing';
import { KnowledgeList } from './knowledge-list';

function item(number: number, title: string, overrides: Partial<KnowledgeListItem> = {}): KnowledgeListItem {
  return {
    id: `kb-${number}`,
    number,
    displayNumber: `KB-${String(number).padStart(4, '0')}`,
    title,
    tags: [],
    recordId: 'harbor',
    recordName: 'Harbor HR',
    recordKind: 'system',
    systemName: null,
    createdAt: '2026-04-08T15:00:00Z',
    ...overrides,
  };
}

const kb31 = item(31, 'Payroll export fails with SFTP timeout', { recordId: 'feed', recordName: 'Payroll export feed', recordKind: 'component', systemName: 'Harbor HR', tags: ['sftp', 'firewall'], createdAt: '2026-09-12T15:00:00Z' });
const kb35 = item(35, 'Permit fee receipts after KB 31 are not emailed', { recordId: 'permits', recordName: 'Permit Portal', createdAt: '2026-09-18T15:00:00Z' });
const kb19 = item(19, 'Benefits page loads blank in Edge');

describe('KnowledgeList', () => {
  let http: HttpTestingController;
  const setPageSize = vi.fn();
  const show = vi.fn();

  function render(q: string | null = null) {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: ActivatedRoute, useValue: { snapshot: { queryParamMap: convertToParamMap(q ? { q } : {}) } } },
        { provide: CLOCK, useValue: () => new Date('2026-10-03T12:00:00Z') },
        { provide: PreferencesService, useValue: { pageSize: () => 25, setPageSize } },
        { provide: ToastService, useValue: { show } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(KnowledgeList);
    TestBed.tick();
    return fixture;
  }

  afterEach(() => http.verify());

  function listRequest(): TestRequest {
    return http.expectOne((r) => r.url === '/api/v1/knowledge-entries' && r.params.get('pageSize') !== '1');
  }

  async function answer(fixture: ReturnType<typeof render>, items: KnowledgeListItem[], all = 14): Promise<HTMLElement> {
    http.expectOne((r) => r.url === '/api/v1/knowledge-entries' && r.params.get('pageSize') === '1').flush({ items: [], total: all, page: 1, pageSize: 1 });
    listRequest().flush({ items, total: items.length, page: 1, pageSize: 25 });
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  async function type(fixture: ReturnType<typeof render>, text: string): Promise<void> {
    const input = (fixture.nativeElement as HTMLElement).querySelector<HTMLInputElement>('#f-q')!;
    input.value = text;
    input.dispatchEvent(new Event('input'));
    await new Promise((resolve) => setTimeout(resolve, FILTER_DELAY_MS + 30));
    TestBed.tick();
  }

  it('lists every entry newest first, with its number, tags, record and date', async () => {
    const fixture = render();
    const page = await answer(fixture, [kb35, kb31, kb19]);
    const rows = page.querySelectorAll('tr.krow');

    expect(page.querySelector('h1[data-focus]')?.textContent).toBe('Knowledge');
    expect([...page.querySelectorAll('.reg__strip span')].map((s) => s.textContent?.trim())).toEqual(['VITALS · Knowledge index', 'Every entry on every record', '14 entries · newest first']);
    expect(words(page.querySelector('[role="status"]'))).toBe('3 entries across all systems, newest first.');
    expect(words(rows[1]!.querySelector('.kbtag'))).toBe('KB 0031');
    expect(words(rows[1]!.querySelector('a'))).toBe('KB-0031 Payroll export fails with SFTP timeout');
    expect(rows[1]!.querySelector('a')?.getAttribute('href')).toBe('/components/feed#kb-0031');
    expect(words(rows[1]!.querySelector('.krow__tags'))).toBe('sftp firewall');
    expect(words(rows[1]!.querySelector('.where'))).toBe('Harbor HR › , component Payroll export feed');
    expect(words(rows[1]!.querySelector('.col-date'))).toBe('Sep 12, 2026 3 weeks ago');
    expect(rows[2]!.querySelector('a')?.getAttribute('href')).toBe('/systems/harbor#kb-0019');
    expect(words(rows[2]!.querySelector('.where'))).toBe('Harbor HR');
  });

  it('reads a number, says how it read it, and marks what matched', async () => {
    const fixture = render();
    await answer(fixture, [kb35, kb31, kb19]);

    await type(fixture, '31');
    const request = listRequest();
    expect(request.request.params.get('q')).toBe('31');
    request.flush({ items: [kb35, kb31], total: 2, page: 1, pageSize: 25 });
    await fixture.whenStable();
    const page = fixture.nativeElement as HTMLElement;
    const rows = page.querySelectorAll('tr.krow');

    expect(words(page.querySelector('#reading'))).toBe('Looking for KB 0031 and titles that contain “31”.');
    expect(words(page.querySelector('[role="status"]'))).toBe('2 of 14 entries match.');
    expect(rows[0]!.querySelector('.krow__title mark')?.textContent).toBe('31');
    expect(rows[1]!.querySelector('.kbtag mark')?.textContent).toBe('0031');
    expect(rows[1]!.querySelector('.krow__title mark')).toBeNull();
  });

  it('reads words as part of a title', async () => {
    const fixture = render('payroll');
    await answer(fixture, [kb31]);

    expect(words((fixture.nativeElement as HTMLElement).querySelector('#reading'))).toBe('Looking for titles that contain “payroll”.');
    expect((fixture.nativeElement as HTMLElement).querySelector('.krow__title mark')?.textContent).toBe('Payroll');
  });

  it('says when nothing matches, and clears the filter', async () => {
    const fixture = render('vpn');
    const page = await answer(fixture, []);

    expect(page.querySelector('.regmsg h3')?.textContent).toBe('No entries match “vpn”');
    page.querySelector<HTMLButtonElement>('.regmsg .btn')!.click();
    await new Promise((resolve) => setTimeout(resolve, FILTER_DELAY_MS + 30));
    TestBed.tick();

    expect(listRequest().request.params.has('q')).toBe(false);
  });

  it('explains how entries are added when there are none yet', async () => {
    const fixture = render();
    const page = await answer(fixture, [], 0);

    expect(page.querySelector('.regmsg h3')?.textContent).toBe('No knowledge entries yet');
    expect(page.querySelector<HTMLElement>('form')!.hidden).toBe(true);
    expect(page.querySelector('.regmsg a')?.getAttribute('href')).toBe('/systems');
    expect([...page.querySelectorAll('.steps li')].map((li) => li.textContent?.trim())).toEqual(['Open a system from Systems.', 'Choose “Add knowledge entry”.']);
  });

  it('says what failed and tries again', async () => {
    const fixture = render();
    http.expectOne((r) => r.params.get('pageSize') === '1').flush({ items: [], total: 14, page: 1, pageSize: 1 });
    listRequest().flush(null, { status: 500, statusText: 'Error' });
    await fixture.whenStable();
    const page = fixture.nativeElement as HTMLElement;

    expect(page.querySelector('[role="alert"] p')?.textContent).toBe('The server had a problem (error 500). Try again in a moment. Your filter is kept.');
    page.querySelector<HTMLButtonElement>('[role="alert"] .btn')!.click();
    TestBed.tick();

    await answer(fixture, [kb19]);
    expect(page.querySelectorAll('tr.krow')).toHaveLength(1);
  });

  it('goes back to the last page when the total shrinks under the page asked for', async () => {
    const fixture = render();
    http.expectOne((r) => r.params.get('pageSize') === '1').flush({ items: [], total: 40, page: 1, pageSize: 1 });
    listRequest().flush({ items: [kb19], total: 40, page: 1, pageSize: 25 });
    await fixture.whenStable();
    const page = fixture.nativeElement as HTMLElement;

    page.querySelector<HTMLButtonElement>('[aria-label="Next page"]')!.click();
    TestBed.tick();
    listRequest().flush({ items: [], total: 20, page: 2, pageSize: 25 });

    const again = await vi.waitFor(() => {
      TestBed.tick();
      return listRequest();
    });
    expect(again.request.params.get('page')).toBe('1');
    again.flush({ items: [kb19], total: 20, page: 1, pageSize: 25 });
    await fixture.whenStable();
    expect(page.querySelector('.pager__pos')?.textContent).toBe('1–20 of 20');
  });

  it('remembers the rows per page', async () => {
    const fixture = render();
    await answer(fixture, [kb19]);
    const select = (fixture.nativeElement as HTMLElement).querySelector<HTMLSelectElement>('.rpp select')!;

    select.value = '10';
    select.dispatchEvent(new Event('change'));
    TestBed.tick();

    expect(listRequest().request.params.get('pageSize')).toBe('10');
    expect(setPageSize).toHaveBeenCalledWith('knowledge', 10);
  });
});
