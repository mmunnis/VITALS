import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import type { QuickSearchResponse } from '../api/types';
import { formatMoment } from '../shared/dates';
import { supportDialogs, words } from '../testing';
import { QUICK_DELAY_MS, QuickSearch } from './quick-search';
import { ALIAS, FEED, FEED_ID, HARBOR, HARBOR_ID, HARBOR_TYPO, HOSTILE, KB31, QUICK_HOST, RUNBOOK_PAGE, quickResponse } from './testing';

describe('the top bar’s quick results', () => {
  let http: HttpTestingController;
  let navigate: ReturnType<typeof vi.fn>;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])] });
    http = TestBed.inject(HttpTestingController);
    navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true) as unknown as ReturnType<typeof vi.fn>;
  });

  afterEach(() => {
    http.verify();
    document.body.classList.remove('is-searching');
  });

  async function render() {
    const fixture = TestBed.createComponent(QuickSearch);
    document.body.appendChild(fixture.nativeElement as HTMLElement);
    await fixture.whenStable();
    const element = fixture.nativeElement as HTMLElement;
    const box = element.querySelector<HTMLInputElement>('input[role="combobox"]')!;
    return { fixture, element, box };
  }

  async function type(fixture: Awaited<ReturnType<typeof render>>['fixture'], box: HTMLInputElement, q: string, answer: QuickSearchResponse | null = quickResponse()) {
    box.focus();
    box.value = q;
    box.dispatchEvent(new Event('input'));
    if (answer) {
      (await vi.waitFor(() => http.expectOne((r) => r.url === '/api/v1/search/quick' && r.params.get('q') === q.trim()))).flush(answer);
    }

    await fixture.whenStable();
  }

  function press(target: EventTarget, key: string, init: KeyboardEventInit = {}): KeyboardEvent {
    const event = new KeyboardEvent('keydown', { key, cancelable: true, bubbles: true, ...init });
    target.dispatchEvent(event);
    return event;
  }

  it('is a combobox for the whole of VITALS, reachable with "/" and Ctrl K', async () => {
    const { box, element } = await render();

    expect(element.querySelector('form')?.getAttribute('role')).toBe('search');
    expect(element.querySelector(`label[for="${box.id}"]`)?.textContent).toBe('Search VITALS');
    expect(box.getAttribute('aria-expanded')).toBe('false');
    expect(box.getAttribute('aria-controls')).toBe('qr-list');
    expect(box.getAttribute('maxlength')).toBe('200');
    expect(box.placeholder).toBe('Search systems, hosts, problems…');
    expect(words(element.querySelector('#gq-hint'))).toBe('Quick results appear after 2 characters. Enter opens the Search page. Slash or Control K comes back here from anywhere.');
  });

  it('groups up to three of each kind, with how many there are, and the Search page last', async () => {
    const { fixture, element, box } = await render();
    const feed = { ...FEED, snippet: 'Sends the payroll file from <mark>Harbor</mark> HR to the bank every night.' };
    await type(fixture, box, 'harb', quickResponse({ records: [HARBOR, feed], hosts: [QUICK_HOST] }));

    expect(box.getAttribute('aria-expanded')).toBe('true');
    expect(words(element.querySelector('.results__strip'))).toBe('22 results for “harb” ↑ ↓ to move · Enter to open · Esc to close');
    expect([...element.querySelectorAll('.ogroup__k')].map((k) => words(k))).toEqual(['Systems and components 2 of 5', 'Knowledge entries 1', 'Hosts 1', 'Attachments 1']);
    expect([...element.querySelectorAll('[role="option"]')].map((option) => words(option))).toEqual([
      'A Harb or HR Cloud HR and payroll platform used by all 1,900 county employees. Name',
      'IFC Payroll export feed · Harbor HR Sends the payroll file from Harb or HR to the bank every night. In short description',
      `KB 0031 Payroll export fails with SFTP timeout · Payroll export feed Harbor HR › Payroll export feed · ${formatMoment('2026-09-12T15:00:00Z')} KB title`,
      'harb or.riverton.example Server in Harbor HR · Production Host name',
      'pdf harb or-payroll-runbook.pdf · Payroll export feed Run the cutover after the bank confirms. Page 3',
      'See all 22 results for “harb” Enter',
    ]);
    expect([...element.querySelectorAll('[role="option"]')].map((option) => option.getAttribute('aria-label')).slice(0, 5)).toEqual([
      'Harbor HR, class A system. Matched: name.',
      'Payroll export feed, interface in Harbor HR. Matched: in short description. Sends the payroll file from Harbor HR to the bank every night.',
      'KB-0031 Payroll export fails with SFTP timeout, on Harbor HR › Payroll export feed. Matched: kb title.',
      'harbor.riverton.example, server in Harbor HR, Production. Matched: host name.',
      'harbor-payroll-runbook.pdf, attached to Harbor HR › Payroll export feed. Matched: in harbor-payroll-runbook.pdf, page 3. Run the cutover after the bank confirms.',
    ]);
    expect(words(element.querySelector('[aria-live]'))).toBe(
      '22 results: 2 systems and components, 1 knowledge entries, 1 hosts, 1 attachments. Use the up and down arrows to move through them, or press Enter for the Search page.',
    );
  });

  it('never shows or opens an answer for text since changed, even while the newer search waits', async () => {
    const { fixture, element, box } = await render();
    await type(fixture, box, 'pay', null);
    const older = await vi.waitFor(() => http.expectOne((r) => r.params.get('q') === 'pay'));

    box.value = 'payroll';
    box.dispatchEvent(new Event('input'));
    older.flush(quickResponse({ total: 99 }));
    TestBed.tick();
    expect(element.querySelector('.qr')).toBeNull();

    press(box, 'ArrowDown');
    expect(box.getAttribute('aria-activedescendant')).toBeNull();
    press(box, 'Enter');
    expect(navigate).toHaveBeenCalledWith(['/search'], { queryParams: { q: 'payroll' } });
    (await vi.waitFor(() => http.expectOne((r) => r.params.get('q') === 'payroll'))).flush(quickResponse());
  });

  it('opens nothing from the last answer, by mouse either, once the box has changed', async () => {
    const { fixture, element, box } = await render();
    await type(fixture, box, 'pay');

    box.value = 'payroll';
    box.dispatchEvent(new Event('input'));
    TestBed.tick();
    element.querySelector<HTMLElement>('#qr-records-0')!.dispatchEvent(new MouseEvent('mousemove', { bubbles: true }));
    element.querySelector<HTMLElement>('#qr-records-0')!.click();

    expect(navigate).not.toHaveBeenCalled();
    expect(box.getAttribute('aria-activedescendant')).toBeNull();
    (await vi.waitFor(() => http.expectOne((r) => r.params.get('q') === 'payroll'))).flush(quickResponse());
  });

  it('leaves Enter, the arrows and Escape to an input method while it composes', async () => {
    const { fixture, element, box } = await render();
    await type(fixture, box, 'harb');

    expect(press(box, 'ArrowDown', { isComposing: true }).defaultPrevented).toBe(false);
    expect(press(box, 'Enter', { isComposing: true }).defaultPrevented).toBe(false);
    expect(press(box, 'Escape', { keyCode: 229 } as KeyboardEventInit).defaultPrevented).toBe(false);
    await fixture.whenStable();

    expect(navigate).not.toHaveBeenCalled();
    expect(box.getAttribute('aria-activedescendant')).toBeNull();
    expect(element.querySelector('.qr')).not.toBeNull();
  });

  it('waits for 2 characters and for typing to pause, and drops an answer to an older query', async () => {
    const { fixture, element, box } = await render();
    await type(fixture, box, 'h', null);
    await new Promise((resolve) => setTimeout(resolve, QUICK_DELAY_MS + 50));
    http.expectNone('/api/v1/search/quick');

    await type(fixture, box, 'ha', null);
    const first = await vi.waitFor(() => http.expectOne((r) => r.params.get('q') === 'ha'));
    // The first answer is still on its way (the app isn't stable until it comes), so this types without waiting.
    box.value = 'harb';
    box.dispatchEvent(new Event('input'));
    const second = await vi.waitFor(() => http.expectOne((r) => r.params.get('q') === 'harb'));
    second.flush(quickResponse({ total: 30 }));
    first.flush(quickResponse({ total: 99 }));
    await fixture.whenStable();

    expect(words(element.querySelector('.results__strip'))).toContain('30 results for “harb”');
  });

  it('moves with the arrows through the results and the Search page row, and opens the one chosen with Enter', async () => {
    const { fixture, element, box } = await render();
    await type(fixture, box, 'kb31');

    press(box, 'ArrowUp');
    await fixture.whenStable();
    expect(box.getAttribute('aria-activedescendant')).toBe('qr-all');
    press(box, 'ArrowDown');
    press(box, 'ArrowDown');
    press(box, 'ArrowDown');
    await fixture.whenStable();
    expect(box.getAttribute('aria-activedescendant')).toBe('qr-knowledge-0');
    expect(element.querySelector('#qr-knowledge-0')?.getAttribute('aria-selected')).toBe('true');
    expect(element.querySelector('#qr-all .kbd')).toBeNull();

    press(box, 'Enter');
    await fixture.whenStable();

    expect(navigate).toHaveBeenCalledWith(['/components', FEED_ID], { fragment: 'kb-0031' });
    expect(element.querySelector('.qr')).toBeNull();
    expect(words(element.querySelector('[aria-live]'))).toBe('Opening Payroll export feed.');
  });

  it('opens the Search page with Enter when nothing is selected, or from its row', async () => {
    const { fixture, element, box } = await render();
    await type(fixture, box, ' payroll ');

    press(box, 'Enter');
    expect(navigate).toHaveBeenLastCalledWith(['/search'], { queryParams: { q: 'payroll' } });

    await type(fixture, box, 'harb');
    element.querySelector<HTMLElement>('#qr-all')!.click();
    expect(navigate).toHaveBeenLastCalledWith(['/search'], { queryParams: { q: 'harb' } });
  });

  it('opens a result with a click', async () => {
    const { fixture, element, box } = await render();
    await type(fixture, box, 'harb');

    element.querySelector<HTMLElement>('#qr-records-0')!.click();

    expect(navigate).toHaveBeenCalledWith(['/systems', HARBOR_ID], { fragment: undefined });
  });

  it('says what a file found by its name is, and what a DNS alias points at', async () => {
    const { fixture, element, box } = await render();
    const file = { ...RUNBOOK_PAGE, attachment: { ...RUNBOOK_PAGE.attachment!, page: null }, reason: 'File name', snippet: 'harbor-payroll-<mark>runbook</mark>.pdf' };
    const alias = { host: 'hrsql-p02.corp.riverton.example', hit: { ...ALIAS, snippet: '<mark>hrsql-p02</mark>.corp.riverton.example' } };
    const only = { records: [], knowledge: [], total: 1, recordsTotal: 0, knowledgeTotal: 0 };

    await type(fixture, box, 'runbook', quickResponse({ ...only, attachments: [file], attachmentsTotal: 1 }));
    expect(words(element.querySelector('[role="option"]'))).toBe('pdf harbor-payroll- runbook .pdf · Payroll export feed PDF · 640 KB File name');

    await type(fixture, box, 'hrsql-p02', quickResponse({ ...only, hosts: [alias], attachments: [], attachmentsTotal: 0 }));
    expect(words(element.querySelector('[role="option"]'))).toBe(
      'hrsql-p02 .corp.riverton.example DNS alias of sqlclus01-n1.corp.riverton.example , a server in SQLCLUS01 · Production Exact Host name',
    );
    expect(element.querySelector('.opt__sub .mono')?.textContent).toBe('sqlclus01-n1.corp.riverton.example');
  });

  it('says when nothing matches, and offers the search with archived records', async () => {
    const { fixture, element, box } = await render();
    await type(fixture, box, 'kronos', quickResponse({ records: [], knowledge: [], attachments: [], total: 0, recordsTotal: 0, knowledgeTotal: 0, attachmentsTotal: 0 }));

    expect(words(element.querySelector('.results__strip'))).toContain('No results for “kronos”');
    expect(words(element.querySelector('.qr__empty'))).toContain('Nothing matches “kronos”');
    expect([...element.querySelectorAll('[role="option"]')].map((option) => words(option))).toEqual(['Search again, including archived records Enter']);
    expect(words(element.querySelector('[aria-live]'))).toBe('Nothing matches kronos.');

    press(box, 'Enter');
    expect(navigate).toHaveBeenCalledWith(['/search'], { queryParams: { q: 'kronos', archived: 'true' } });
  });

  it('says when the index is being rebuilt, and when only close spellings matched', async () => {
    const { fixture, element, box } = await render();
    await type(fixture, box, 'harbr', quickResponse({ records: [HARBOR_TYPO], knowledge: [], attachments: [], rebuilding: true, total: 1, recordsTotal: 1 }));

    expect(words(element.querySelector('.qr__note'))).toBe('Search is being rebuilt; results may be incomplete.');
    expect(element.querySelector('.qr__close')?.textContent?.replace(/\s+/g, ' ').trim()).toBe('No exact match for “harbr”. Showing close spellings: harbor.');
    expect(element.querySelector('.why')?.classList).toContain('why--close');
    expect(element.querySelector('.opt mark')?.classList).toContain('is-close');
  });

  it('says when the search failed, and tries again', async () => {
    const { fixture, element, box } = await render();
    await type(fixture, box, 'harb', null);
    (await vi.waitFor(() => http.expectOne((r) => r.params.get('q') === 'harb'))).flush(
      { title: 'Too many searches in a short time. Wait a moment and try again.' },
      { status: 429, statusText: 'Too Many Requests' },
    );
    await fixture.whenStable();

    expect(words(element.querySelector('.qr__empty[role="alert"]'))).toBe('The search didn’t work Too many searches in a short time. Wait a moment and try again. Try again');
    element.querySelector<HTMLButtonElement>('.qr__empty .linkbtn')!.click();
    (await vi.waitFor(() => http.expectOne((r) => r.params.get('q') === 'harb'))).flush(quickResponse());
    await fixture.whenStable();
    expect(element.querySelectorAll('.opt')).toHaveLength(4);
  });

  it('closes on Escape, then clears the box, then leaves it', async () => {
    const { fixture, element, box } = await render();
    await type(fixture, box, 'harb');

    press(box, 'Escape');
    await fixture.whenStable();
    expect(element.querySelector('.qr')).toBeNull();
    expect(box.value).toBe('harb');

    press(box, 'Escape');
    await fixture.whenStable();
    expect(box.value).toBe('');

    press(box, 'Escape');
    await fixture.whenStable();
    expect(document.activeElement).not.toBe(box);
  });

  it('shows text from the API as text, never as markup', async () => {
    const { fixture, element, box } = await render();
    await type(fixture, box, 'payroll', quickResponse({ records: [], knowledge: [], attachments: [HOSTILE], total: 1, recordsTotal: 0, knowledgeTotal: 0, attachmentsTotal: 1 }));

    expect(element.querySelector('.qr img, .qr script')).toBeNull();
    expect(words(element.querySelector('.opt'))).toContain('<img src=x onerror=alert(1)> payroll <script>alert(2)</script>');
  });

  describe('keyboard shortcuts', () => {
    it('focuses the box with "/" or Ctrl K (⌘ K) from the page', async () => {
      const { box } = await render();
      const event = press(document.body, '/');

      expect(event.defaultPrevented).toBe(true);
      expect(document.activeElement).toBe(box);

      box.blur();
      press(document.body, 'k', { ctrlKey: true });
      expect(document.activeElement).toBe(box);

      box.blur();
      press(document.body, 'K', { metaKey: true });
      expect(document.activeElement).toBe(box);

      box.blur();
      press(document.body, 'л', { ctrlKey: true, code: 'KeyK' });
      expect(document.activeElement).toBe(box);
    });

    it('puts the focus in the Search page’s own box when the top bar’s is not shown', async () => {
      await render();
      const own = document.createElement('input');
      own.id = 'q';
      document.body.appendChild(own);

      // jsdom lays nothing out, so the top bar's box has no boxes: as on a phone's Search page.
      press(document.body, '/');

      expect(document.activeElement).toBe(own);
      own.remove();
    });

    it('leaves "/" and Ctrl K alone while typing in a field or with a dialog open', async () => {
      const { box } = await render();
      const field = document.createElement('textarea');
      document.body.appendChild(field);
      field.focus();

      expect(press(field, '/').defaultPrevented).toBe(false);
      expect(press(field, 'k', { ctrlKey: true }).defaultPrevented).toBe(false);
      expect(document.activeElement).toBe(field);

      const dialog = document.createElement('dialog');
      dialog.setAttribute('open', '');
      document.body.appendChild(dialog);
      field.blur();
      expect(press(document.body, '/').defaultPrevented).toBe(false);
      expect(document.activeElement).not.toBe(box);

      const rich = document.createElement('div');
      rich.contentEditable = 'true';
      Object.defineProperty(rich, 'isContentEditable', { value: true });
      const select = document.createElement('select');
      dialog.remove();
      document.body.append(rich, select);
      expect(press(rich, '/').defaultPrevented).toBe(false);
      expect(press(select, 'k', { ctrlKey: true }).defaultPrevented).toBe(false);
      expect(press(document.body, '/', { isComposing: true }).defaultPrevented).toBe(false);
      rich.remove();
      select.remove();

      const check = document.createElement('input');
      check.type = 'checkbox';
      document.body.appendChild(check);
      expect(press(check, '/').defaultPrevented).toBe(true);
      expect(document.activeElement).toBe(box);
      field.remove();
      check.remove();
    });

    it('leaves other keys and Ctrl Shift K alone', async () => {
      await render();

      expect(press(document.body, 'k').defaultPrevented).toBe(false);
      expect(press(document.body, 'k', { ctrlKey: true, shiftKey: true }).defaultPrevented).toBe(false);
      expect(press(document.body, '/', { altKey: true }).defaultPrevented).toBe(false);
    });
  });

  it('puts the group with an exact match first: KB31 by its number', async () => {
    const { fixture, element, box } = await render();
    await type(fixture, box, 'kb31', quickResponse({ records: [HARBOR], attachments: [], knowledge: [KB31], total: 2, recordsTotal: 1, attachmentsTotal: 0 }));

    expect([...element.querySelectorAll('.ogroup__k')].map((k) => words(k))).toEqual(['Knowledge entries 1', 'Systems and components 1']);
    expect(words(element.querySelector('.okey--kb'))).toBe('KB 0031');
    expect(words(element.querySelector('.why'))).toBe('Exact KB number');
    expect(element.querySelector('.why__x')).not.toBeNull();
  });

  describe('on a phone', () => {
    beforeEach(() => {
      supportDialogs();
      vi.stubGlobal('matchMedia', (query: string) => ({ matches: query === '(max-width: 700px)', addEventListener: vi.fn(), removeEventListener: vi.fn() }));
    });
    afterEach(() => vi.unstubAllGlobals());

    it('opens a full-screen sheet, a modal dialog with its own box and tips, and Cancel closes it', async () => {
      const { fixture, element, box } = await render();
      const sheet = element.querySelector<HTMLDialogElement>('dialog.gsheet')!;
      expect(box.placeholder).toBe('Search');
      expect(sheet.open).toBe(false);

      box.focus();
      await fixture.whenStable();

      const own = sheet.querySelector<HTMLInputElement>('input[role="combobox"]')!;
      expect(sheet.open).toBe(true);
      expect(sheet.getAttribute('aria-label')).toBe('Search VITALS');
      expect(document.activeElement).toBe(own);
      expect(sheet.querySelector(`label[for="${own.id}"]`)?.textContent).toBe('Search VITALS');
      expect(own.placeholder).toBe('Search systems, hosts, problems…');
      expect(document.body.classList).toContain('is-searching');
      expect(words(sheet.querySelector('.qr__tips'))).toBe(
        'Search all of VITALS Systems and components by name or alias, host names and IP addresses, KB numbers, and the words in knowledge entries and attached files. Type at least 2 characters.',
      );
      expect(own.getAttribute('aria-expanded')).toBe('false');
      expect(box.getAttribute('aria-controls')).toBeNull();

      sheet.querySelector<HTMLButtonElement>('.gsearch__cancel')!.click();
      await fixture.whenStable();

      expect(sheet.open).toBe(false);
      expect(sheet.querySelector('.qr')).toBeNull();
      expect(document.body.classList).not.toContain('is-searching');
    });

    it('searches in the sheet, opens a result, and closes with Escape', async () => {
      const { fixture, element, box } = await render();
      const sheet = element.querySelector<HTMLDialogElement>('dialog.gsheet')!;
      box.focus();
      await fixture.whenStable();
      const own = sheet.querySelector<HTMLInputElement>('input[role="combobox"]')!;

      await type(fixture, own, 'harb');
      expect(own.getAttribute('aria-expanded')).toBe('true');
      expect(sheet.querySelectorAll('[role="option"]')).toHaveLength(5);
      expect(element.querySelector('form:not(.is-sheet) .qr')).toBeNull();

      press(own, 'ArrowDown');
      press(own, 'Enter');
      await fixture.whenStable();
      expect(navigate).toHaveBeenCalledWith(['/systems', HARBOR_ID], { fragment: undefined });
      expect(sheet.open).toBe(false);

      // A tap a moment later opens it again.
      await new Promise((resolve) => setTimeout(resolve));
      box.dispatchEvent(new MouseEvent('click'));
      await fixture.whenStable();
      expect(sheet.open).toBe(true);
      press(sheet.querySelector('input')!, 'Escape');
      await fixture.whenStable();
      expect(sheet.open).toBe(false);
    });
  });
});
