import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, type TestRequest, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import type { SearchResponse } from '../api/types';
import { PreferencesService } from '../preferences/preferences.service';
import { ToastService } from '../shared/toast.service';
import { words } from '../testing';
import { SearchPage } from './search-page';
import { FEED, FEED_ID, HARBOR, HARBOR_ALIAS, HARBOR_TYPO, HOSTILE, KB31, NO_COUNTS, PEOPLE, RUNBOOK_PAGE, SERVER, VENDED_TEMPLATE, searchResponse } from './testing';

describe('the Search page', () => {
  let http: HttpTestingController;
  const setPageSize = vi.fn();
  const show = vi.fn();

  beforeEach(() => {
    setPageSize.mockClear();
    show.mockClear();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([{ path: 'search', component: SearchPage }]),
        { provide: PreferencesService, useValue: { pageSize: () => 25, setPageSize } },
        { provide: ToastService, useValue: { show } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  /**
   * Lets a navigation or an answer take effect. (Not whenStable: the page isn't stable while a search is on its way,
   * and these tests answer each search themselves.)
   */
  async function step(): Promise<void> {
    await new Promise((resolve) => setTimeout(resolve));
    TestBed.tick();
  }

  async function open(url: string) {
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl(url);
    await step();
    return { harness, page: harness.fixture.nativeElement as HTMLElement };
  }

  function search(check: (request: TestRequest['request']) => boolean = (r) => r.params.get('pageSize') !== '1'): TestRequest {
    return http.expectOne((r) => r.url === '/api/v1/search' && check(r));
  }

  async function answer(harness: RouterTestingHarness, response: SearchResponse, check?: (request: TestRequest['request']) => boolean): Promise<HTMLElement> {
    search(check).flush(response);
    await step();
    return harness.fixture.nativeElement as HTMLElement;
  }

  it('says what search understands, with searches to try, before anything is searched for', async () => {
    const { page } = await open('/search');

    http.expectNone((r) => r.url === '/api/v1/search');
    expect(page.querySelector('h1')?.textContent).toBe('Search');
    expect(page.querySelector('h1')?.hasAttribute('data-focus')).toBe(true);
    expect(page.querySelector<HTMLInputElement>('#q')?.placeholder).toBe('A name, host name, IP address, KB number, or words from a problem');
    expect(words(page.querySelector('.legend__head'))).toBe('What you can search for Every system, component, knowledge entry and attached file. Archived records only when you ask.');
    expect([...page.querySelectorAll('.legend__k')].map((k) => k.textContent)).toEqual(['Names and aliases', 'Host names and IP addresses', 'KB numbers', 'Words from a problem', 'Text inside attached files']);
    expect([...page.querySelectorAll('.legend__ex .tryq')].map((example) => example.textContent)).toEqual([
      'a system’s name',
      'an alias',
      'a host name',
      'an IP address',
      'a KB number',
      'words from an error message',
      'words in a runbook',
    ]);
    expect(words(page.querySelector('.legend__foot'))).toBe('"two words" finds the words together word -other leaves out other A spelling mistake or the start of a word is enough.');
    expect(page.querySelector('.legend button')).toBeNull();
    expect(page.querySelector('.filters, .hits')).toBeNull();
  });

  it('searches for what the URL says and shows each hit’s source, snippet and why it ranked', async () => {
    const { harness } = await open('/search?q=payroll&kind=knowledgeEntry&kind=component&class=A&archived=true&page=1');
    const request = search();
    expect(request.request.params.getAll('kind')).toEqual(['knowledgeEntry', 'component']);
    expect([request.request.params.get('q'), request.request.params.get('class'), request.request.params.get('archived'), request.request.params.get('page'), request.request.params.get('pageSize')]).toEqual([
      'payroll',
      'A',
      'true',
      '1',
      '25',
    ]);
    request.flush(searchResponse([FEED, KB31, RUNBOOK_PAGE, SERVER, PEOPLE]));
    await step();
    const page = harness.fixture.nativeElement as HTMLElement;

    expect(page.querySelector<HTMLInputElement>('#q')?.value).toBe('payroll');
    expect(words(page.querySelector('.qbar__meta'))).toBe('Showing results for payroll , archived records included. 5 results · 29 ms Sort Best match Newest System name Show 10 25 50 100');
    const rows = [...page.querySelectorAll('.hits > li')];
    expect(rows.map((row) => words(row.querySelector('.result__kind')))).toEqual(['Component', 'Knowledge entry KB 0031', 'Attachment Page 3', 'Server', 'System Archived']);
    expect(rows.map((row) => row.querySelector('.result__title')?.textContent?.replace(/\s+/g, ' ').trim())).toEqual([
      'Payroll export feed',
      'Payroll export fails with SFTP timeout, KB-0031',
      'harbor-payroll-runbook.pdf',
      'hrsql-p01.corp.riverton.example',
      'PeopleTrack',
    ]);
    expect(rows.map((row) => row.querySelector('a')?.getAttribute('href'))).toEqual([
      `/components/${FEED_ID}`,
      `/components/${FEED_ID}#kb-0031`,
      `/components/${FEED_ID}#sec-panel-attachments`,
      `/systems/${HARBOR.record.id}`,
      `/systems/${PEOPLE.record.id}`,
    ]);
    expect(words(rows[1]!.querySelector('.result__loc'))).toBe('Harbor HR Payroll export feed Knowledge entry');
    expect(words(rows[0]!.querySelector('.result__snip'))).toBe('Sends the payroll file from Harbor HR to the bank every night.');
    expect([...rows[0]!.querySelectorAll('.result__snip mark')].map((mark) => mark.textContent)).toEqual(['payroll']);
    expect(words(rows[1]!.querySelector('.result__why'))).toBe('Matched: Exact KB number Listed first');
    expect(words(rows[0]!.querySelector('.result__why'))).toBe('Matched: In short description');
    expect(words(rows[3]!.querySelector('.result__snip'))).toBe('Server in Harbor HR · Production · 10.20.6.30');
    expect(words(rows[3]!.querySelector('.result__loc'))).toBe('Harbor HR Environments Production');
    expect(rows[0]!.querySelectorAll('.rank i.on')).toHaveLength(3);
    expect(rows[4]!.classList).toContain('is-archived');
    expect(words(page.querySelector('.sfoot'))).toBe('Exact matches first, then by relevance 1–5 of 5');
  });

  it('says how it read the search: exact terms, close spellings, phrases and left-out words', async () => {
    const { harness, page } = await open('/search?q=kb31');
    await answer(harness, searchResponse([KB31]));
    expect(words(page.querySelector('.qbar__said'))).toBe('kb31 is a knowledge entry number, so KB-0031 comes first.');
    expect(page.querySelector('.qbar__said .tok')?.textContent).toBe('kb31');

    await harness.navigateByUrl('/search?q=hrsql-p01.corp.riverton.example');
    await step();
    await answer(harness, searchResponse([SERVER]));
    expect(words(page.querySelector('.qbar__said'))).toBe('hrsql-p01.corp.riverton.example is a host name, so exact matches come first.');

    await harness.navigateByUrl('/search?q=%22session%20expired%22%20-sftp');
    await step();
    const session = { ...KB31, exact: false, reason: 'KB title', title: 'Users stuck in a “Session expired” loop', snippet: 'Users stuck in a “<mark>Session</mark> <mark>expired</mark>” loop' };
    await answer(harness, searchResponse([session], { ignoredWords: 2 }));
    expect(page.querySelector('.qbar__said')?.textContent?.replace(/\s+/g, ' ').trim()).toBe(
      'Showing results for the phrase session expired, leaving out sftp. 2 words were left out: a search uses the first 16.',
    );
    expect([...page.querySelectorAll('.result__title mark')].map((mark) => mark.textContent)).toEqual(['Session expired']);

    await harness.navigateByUrl('/search?q=harbr');
    await step();
    await answer(harness, searchResponse([HARBOR_TYPO]));
    expect(page.querySelector('.qbar__said')?.textContent?.replace(/\s+/g, ' ').trim()).toBe('No exact match for harbr. Showing close spellings: harbor. Search for exactly “harbr”');
    expect(page.querySelector('.hits')?.classList).toContain('is-close-all');
    expect(page.querySelector('.why')?.classList).toContain('why--close');
    expect(words(page.querySelector('.sfoot'))).toBe('Close spellings shown with a dashed line 1–1 of 1');

    page.querySelector<HTMLButtonElement>('.qbar__said .linkbtn')!.click();
    await step();
    expect(TestBed.inject(Router).url).toBe('/search?q=%22harbr%22');
    await answer(harness, searchResponse([]));
  });

  it('sorts by best match, newest or system name, kept in the URL, and says how many terms each hit matched', async () => {
    const { harness, page } = await open('/search?q=payroll%20export');
    await answer(harness, searchResponse([{ ...FEED, termsMatched: 2, termsTotal: 2 }, { ...HARBOR, termsMatched: 1, termsTotal: 2 }]));
    const sort = page.querySelector<HTMLSelectElement>('select[aria-label="Sort results"]')!;

    expect([...page.querySelectorAll('.result__why')].map((why) => words(why))).toEqual(['Matched: In short description Both terms', 'Matched: Name 1 of 2 terms']);
    expect(sort.value).toBe('best');

    sort.value = 'newest';
    sort.dispatchEvent(new Event('change'));
    await step();
    expect(TestBed.inject(Router).url).toBe('/search?q=payroll%20export&sort=newest');
    await answer(harness, searchResponse([HARBOR, FEED]), (r) => r.params.get('sort') === 'newest' && r.params.get('page') === '1');
    expect(words(page.querySelector('.sfoot > span'))).toBe('Newest first');
    expect(words(page.querySelector('.qbar__said'))).toBe('Showing results for payroll export .');

    await harness.navigateByUrl('/search?q=kb31&sort=system&page=2');
    await step();
    await answer(harness, searchResponse([KB31], { total: 30, page: 2 }), (r) => r.params.get('sort') === 'system');
    expect(sort.value).toBe('system');
    expect(words(page.querySelector('.sfoot > span'))).toBe('By system name, best match first within each');
    expect(words(page.querySelector('.qbar__said'))).toBe('kb31 is a knowledge entry number.');
    expect(words(page.querySelector('.result__why'))).toBe('Matched: Exact KB number');
  });

  it('says what a system is also known as, and shows the API’s text as text', async () => {
    const { harness, page } = await open('/search?q=hris');
    await answer(harness, searchResponse([HARBOR_ALIAS, HOSTILE]));

    const rows = page.querySelectorAll('.hits > li');
    expect(words(rows[0]!.querySelector('.result__snip'))).toBe('Also known as HRIS');
    expect(rows[1]!.querySelector('img, script')).toBeNull();
    expect(rows[1]!.querySelector('.result__title')?.textContent?.trim()).toBe('<img src=x onerror=alert(1)>');
    expect(words(rows[1]!.querySelector('.result__snip'))).toBe('<img src=x onerror=alert(1)> payroll <script>alert(2)</script>');
  });

  it('shows the pages of one file as one result', async () => {
    const { harness, page } = await open('/search?q=cutover');
    const later = { ...RUNBOOK_PAGE, id: 'attachment:runbook:5', attachment: { ...RUNBOOK_PAGE.attachment!, page: 5 } };
    const last = { ...RUNBOOK_PAGE, id: 'attachment:runbook:8', attachment: { ...RUNBOOK_PAGE.attachment!, page: 8 } };
    await answer(harness, searchResponse([RUNBOOK_PAGE, FEED, later, last]));

    expect(page.querySelectorAll('.hits > li')).toHaveLength(2);
    expect(words(page.querySelector('.result__also'))).toBe('Also on pages 5 and 8');
  });

  it('lists the filters with their counts, and keeps the ones chosen in the URL', async () => {
    const { harness, page } = await open('/search?q=payroll');
    await answer(harness, searchResponse([FEED]));
    const router = TestBed.inject(Router);

    expect([...page.querySelectorAll('.fgroup legend')].map((legend) => legend.textContent)).toEqual(['Kind', 'System type', 'Class', 'Template', 'Owner', 'Environment', 'Archived']);
    expect([...page.querySelectorAll('.fgroup')][0]!.querySelectorAll('.fopt').length).toBe(5);
    expect(words(page.querySelector('.fopt'))).toBe('System 2');
    expect(page.querySelector('.fopt--zero')?.textContent?.trim()).toBe('Attachment0');
    expect([...page.querySelectorAll('.clsfilter button')].map((b) => [b.getAttribute('aria-label'), (b as HTMLButtonElement).disabled])).toEqual([
      ['Class A, 14 results', false],
      ['Class B, no results', true],
    ]);
    expect([...page.querySelectorAll('select[aria-label="Template"] option')].map((o) => o.textContent)).toEqual(['Any template', 'Vended System (3)']);
    expect(words(page.querySelector('.switch'))).toBe('Include archived 1 more result');
    expect(page.querySelector('.applied')).toBeNull();

    page.querySelectorAll<HTMLInputElement>('.fopt input')[3]!.click();
    await step();
    expect(router.url).toBe('/search?q=payroll&kind=knowledgeEntry');
    await answer(harness, searchResponse([KB31]));

    page.querySelector<HTMLButtonElement>('.clsfilter button')!.click();
    await step();
    expect(router.url).toBe('/search?q=payroll&kind=knowledgeEntry&class=A');
    await answer(harness, searchResponse([KB31]));
    expect(page.querySelector('.clsfilter button')?.getAttribute('aria-pressed')).toBe('true');

    const template = page.querySelector<HTMLSelectElement>('select[aria-label="Template"]')!;
    template.value = VENDED_TEMPLATE;
    template.dispatchEvent(new Event('change'));
    await step();
    expect(router.url).toBe(`/search?q=payroll&kind=knowledgeEntry&class=A&template=${VENDED_TEMPLATE}`);
    await answer(harness, searchResponse([KB31]));

    expect(words(page.querySelector('.applied'))).toBe('Filtered by Kind Knowledge entry Class Class A Template Vended System Clear all');
    expect(words(page.querySelector('.filters summary'))).toBe('Filters · 3 applied');
    page.querySelector<HTMLButtonElement>('.applied .fchip')!.click();
    await step();
    expect(router.url).toBe(`/search?q=payroll&class=A&template=${VENDED_TEMPLATE}`);
    await answer(harness, searchResponse([KB31]));
    await step();
    expect(document.activeElement?.getAttribute('aria-label')).toBe('Remove filter Class: Class A');

    page.querySelector<HTMLButtonElement>('.switch')!.click();
    await step();
    expect(router.url).toBe(`/search?q=payroll&class=A&template=${VENDED_TEMPLATE}&archived=true`);
    await answer(harness, searchResponse([KB31]));
    expect(words(page.querySelector('.switch'))).toBe('Include archived Archived records are shown, hatched');

    page.querySelector<HTMLButtonElement>('.applied .linkbtn')!.click();
    await step();
    expect(router.url).toBe('/search?q=payroll&archived=true');
    await answer(harness, searchResponse([KB31]));
  });

  it('searches again from the box with the filters kept, from the first page, and clears everything', async () => {
    const { harness, page } = await open('/search?q=payroll&kind=field&page=2');
    await answer(harness, searchResponse([FEED], { total: 30, page: 2 }));
    const box = page.querySelector<HTMLInputElement>('#q')!;

    box.value = 'harbor';
    box.dispatchEvent(new Event('input'));
    page.querySelector('form.qbar')!.dispatchEvent(new Event('submit', { cancelable: true }));
    await step();
    expect(TestBed.inject(Router).url).toBe('/search?q=harbor&kind=field');
    await answer(harness, searchResponse([HARBOR]));

    page.querySelector<HTMLButtonElement>('.qbar__clear')!.click();
    await step();
    expect(TestBed.inject(Router).url).toBe('/search');
    expect(document.activeElement).toBe(box);
    expect(page.querySelector('.legend')).not.toBeNull();
  });

  it('says what to try when nothing matches', async () => {
    const { harness, page } = await open('/search?q=peopletrack');
    await answer(harness, searchResponse([], { counts: { ...NO_COUNTS, archived: [{ value: 'active', label: 'Active', count: 0 }, { value: 'archived', label: 'Archived', count: 1 }] } }));

    expect(page.querySelector('.filters')).toBeNull();
    expect(page.querySelector('.search-layout')?.classList).toContain('is-solo');
    expect(words(page.querySelector('.nores h3'))).toBe('Nothing matches “peopletrack”');
    expect([...page.querySelectorAll('.tries strong')].map((s) => s.textContent)).toEqual(['Include archived records', 'Check the spelling']);
    expect(words(page.querySelectorAll('.tries li')[1]!)).toBe('Check the spelling Close spellings are already included, and the start of a word is enough.');
    expect(words(page.querySelector('.tries li'))).toBe('Include archived records 1 archived record matches. Show archived results');

    page.querySelector<HTMLButtonElement>('.tries .btn')!.click();
    await step();
    expect(TestBed.inject(Router).url).toBe('/search?q=peopletrack&archived=true');
    await answer(harness, searchResponse([PEOPLE]));
    await step();
    expect(document.activeElement?.id).toBe('res-h');
  });

  /** The one-hit searches that count what each filter leaves out: none, then without each filter in turn. */
  function counting(...without: string[]): TestRequest[] {
    return without.map((name) =>
      search((r) => r.params.get('pageSize') === '1' && (name === 'all' ? !r.params.has('kind') && !r.params.has('class') : !r.params.has(name) && r.params.has(name === 'kind' ? 'class' : 'kind'))),
    );
  }

  it('says how many results each filter leaves out when the filters leave nothing', async () => {
    const { harness, page } = await open('/search?q=payroll&kind=knowledgeEntry&class=B');
    await answer(harness, searchResponse([], { counts: { ...NO_COUNTS, kind: [{ value: 'knowledgeEntry', label: 'Knowledge entry', count: 0 }] } }));
    expect(words(page.querySelector('.tries li'))).toBe('Remove a filter Counting what each filter leaves out…');

    const [all, withoutKind, withoutClass] = await vi.waitFor(() => counting('all', 'kind', 'class'));
    expect(withoutClass!.request.params.getAll('kind')).toEqual(['knowledgeEntry']);
    all!.flush(searchResponse([], { total: 14 }));
    withoutKind!.flush(searchResponse([], { total: 0 }));
    withoutClass!.flush(searchResponse([], { total: 2 }));
    await step();

    expect(words(page.querySelector('.nores h3'))).toBe('Nothing matches “payroll” with these filters');
    expect(words(page.querySelector('.tries li'))).toBe('Remove a filter Class Class B 2 results without it');
    expect(page.querySelector('.tries .fchip')?.getAttribute('aria-label')).toBe('Remove filter Class: Class B, 2 results without it');

    page.querySelector<HTMLButtonElement>('.tries .fchip')!.click();
    await step();
    expect(TestBed.inject(Router).url).toBe('/search?q=payroll&kind=knowledgeEntry');
    await answer(harness, searchResponse([KB31]));
    await step();
    expect(document.activeElement?.getAttribute('aria-label')).toBe('Remove filter Kind: Knowledge entry');
  });

  it('says when no single filter is the reason, and never counts a failed count as nothing', async () => {
    const { harness, page } = await open('/search?q=payroll%20export%20timeout%20bank&kind=knowledgeEntry&class=B');
    await answer(harness, searchResponse([]));
    const [all, withoutKind, withoutClass] = await vi.waitFor(() => counting('all', 'kind', 'class'));
    all!.flush(searchResponse([], { total: 14 }));
    withoutKind!.flush(searchResponse([], { total: 0 }));
    withoutClass!.flush({ title: 'Too many searches in a short time. Wait a moment and try again.' }, { status: 429, statusText: 'Too Many Requests' });
    await step();

    expect(words(page.querySelector('.tries li'))).toBe('Clear the filters VITALS couldn’t count what each filter leaves out. Without any, 14 results match. Clear all filters');
    expect(words([...page.querySelectorAll('.tries li')].find((li) => li.textContent?.includes('fewer')))).toBe(
      'Use fewer words A search of three words or more needs half of them to match, so fewer words find more. Try payroll or export or timeout .',
    );

    await harness.navigateByUrl('/search?q=payroll&kind=knowledgeEntry&class=B&page=1&owner=x');
    await step();
    await answer(harness, searchResponse([]));
    const [all2, ...rest] = await vi.waitFor(() => counting('all', 'kind', 'class'));
    all2!.flush(searchResponse([], { total: 14 }));
    rest.forEach((r) => r.flush(searchResponse([], { total: 0 })));
    search((r) => r.params.get('pageSize') === '1' && !r.params.has('owner')).flush(searchResponse([], { total: 0 }));
    await step();
    expect(words(page.querySelector('.tries li'))).toBe('Clear the filters No single filter is the reason. Without any, 14 results match. Clear all filters');
  });

  it('keeps showing what the results are for while a new search loads, and keeps an edit in the box when a filter changes', async () => {
    const { harness, page } = await open('/search?q=payroll');
    await answer(harness, searchResponse([FEED]));
    const box = page.querySelector<HTMLInputElement>('#q')!;

    await harness.navigateByUrl('/search?q=harbor');
    await step();
    expect(words(page.querySelector('.qbar__said'))).toBe('Showing results for payroll .');
    expect([...page.querySelectorAll('.result__snip mark')].map((mark) => mark.textContent)).toEqual(['payroll']);
    await answer(harness, searchResponse([HARBOR]));
    expect(words(page.querySelector('.qbar__said'))).toBe('Showing results for harbor .');

    box.value = 'harbor hr';
    box.dispatchEvent(new Event('input'));
    page.querySelectorAll<HTMLInputElement>('.fopt input')[0]!.click();
    await step();
    await answer(harness, searchResponse([HARBOR]));
    expect(box.value).toBe('harbor hr');
  });

  it('goes to the last page there is from a page past the end, or past the first 1,000 results', async () => {
    const { harness } = await open('/search?q=payroll&page=5');
    await answer(harness, searchResponse([], { total: 30, page: 5 }), (r) => r.params.get('page') === '5');
    await step();

    expect(TestBed.inject(Router).url).toBe('/search?q=payroll&page=2');
    await answer(harness, searchResponse([FEED], { total: 30, page: 2 }), (r) => r.params.get('page') === '2');

    await harness.navigateByUrl('/search?q=a&page=999');
    await step();
    await answer(harness, searchResponse([FEED], { total: 5_000, page: 40 }), (r) => r.params.get('page') === '40');
    await step();
    expect(TestBed.inject(Router).url).toBe('/search?q=a&page=40');
    await answer(harness, searchResponse([FEED], { total: 5_000, page: 40 }), (r) => r.params.get('page') === '40');
    expect(words(harness.fixture.nativeElement.querySelector('.sfoot .pager__pos'))).toBe('976–1000 of 1000');
  });

  it('says when the index is being rebuilt, and searches again', async () => {
    const { harness, page } = await open('/search?q=payroll');
    await answer(harness, searchResponse([FEED], { rebuilding: true }));

    expect(words(page.querySelector('.notice'))).toBe(
      'Rebuilding Search is being rebuilt; results may be incomplete VITALS is reading every record, knowledge entry and attached file into this server’s search index again. Results fill in as it goes, usually within a few minutes. Saving and editing work as usual. Search again',
    );
    expect(page.querySelector('.notice')?.getAttribute('role')).toBe('status');
    page.querySelector<HTMLButtonElement>('.notice .btn')!.click();
    await step();
    await answer(harness, searchResponse([FEED]));
    expect(page.querySelector('.notice')).toBeNull();
  });

  it('pages through the results, the page size saved as a preference', async () => {
    const { harness, page } = await open('/search?q=payroll');
    await answer(harness, searchResponse([FEED], { total: 60 }));

    expect(words(page.querySelector('.sfoot .pager__pos'))).toBe('1–25 of 60');
    page.querySelector<HTMLButtonElement>('.sfoot [aria-label="Page 2"]')!.click();
    await step();
    expect(TestBed.inject(Router).url).toBe('/search?q=payroll&page=2');
    await answer(harness, searchResponse([HARBOR], { total: 60, page: 2 }), (r) => r.params.get('page') === '2');
    await step();
    expect(document.activeElement?.id).toBe('res-h');

    const size = page.querySelector<HTMLSelectElement>('select[aria-label="Results per page"]')!;
    size.value = '50';
    size.dispatchEvent(new Event('change'));
    await step();
    expect(setPageSize).toHaveBeenCalledWith('search', 50);
    expect(show).toHaveBeenCalledWith('Showing up to 50 results a page. Saved as your preference.');
    expect(TestBed.inject(Router).url).toBe('/search?q=payroll');
    await answer(harness, searchResponse([HARBOR], { total: 60 }), (r) => r.params.get('pageSize') === '50' && r.params.get('page') === '1');
  });

  it('says only the first 1,000 results can be paged through', async () => {
    const { harness, page } = await open('/search?q=a');
    await answer(harness, searchResponse([FEED], { total: 1_234 }));

    expect(words(page.querySelector('.sfoot > span'))).toBe('Showing the first 1,000 of 1,234. Narrow the search to see the rest.');
    expect(words(page.querySelector('.sfoot .pager__pos'))).toBe('1–25 of 1000');
  });

  it('says when the search didn’t work, and tries again', async () => {
    const { harness, page } = await open('/search?q=payroll');
    search().flush({ title: 'Too many searches in a short time. Wait a moment and try again.' }, { status: 429, statusText: 'Too Many Requests' });
    await step();

    expect(words(page.querySelector('[role="alert"]'))).toBe('The search didn’t work Too many searches in a short time. Wait a moment and try again. Your search is kept. Try again');
    page.querySelector<HTMLButtonElement>('[role="alert"] .btn')!.click();
    await step();
    await answer(harness, searchResponse([FEED]));
    expect(page.querySelectorAll('.hits > li')).toHaveLength(1);
  });
});
