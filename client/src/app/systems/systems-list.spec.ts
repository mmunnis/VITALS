import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, type TestRequest, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import type { LookupValue, MeResponse, SystemListItem } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { PreferencesService } from '../preferences/preferences.service';
import { CLOCK } from '../shared/dates';
import { LookupsService } from '../shared/lookups.service';
import { words } from '../testing';
import { ToastService } from '../shared/toast.service';
import { FILTER_DELAY_MS } from '../shared/debounced';
import { SystemsList } from './systems-list';

const lookup = (code: string, label: string, sortOrder: number, reviewCycleDays: number | null = null): LookupValue =>
  ({ code, label, sortOrder, isActive: true, reviewCycleDays, inverseLabel: null });
const values: Record<string, LookupValue[]> = {
  SystemClass: [lookup('A', 'A', 10, 90), lookup('B', 'B', 20, 180), lookup('C', 'C', 30, 365), lookup('D', 'D', 40, 365)],
  SystemType: [lookup('Vended', 'Vended', 10), lookup('Developed', 'Developed', 20)],
};
const fakeLookups = {
  values: (category: string) => values[category] ?? [],
  find: (category: string, code: string | null) => (values[category] ?? []).find((v) => v.code === code),
  label: (category: string, code: string) => (values[category] ?? []).find((v) => v.code === code)?.label ?? code,
};

function system(name: string, overrides: Partial<SystemListItem> = {}): SystemListItem {
  return {
    id: `id-${name}`,
    name,
    shortDescription: `${name} does things.`,
    aliases: [],
    typeCode: 'Vended',
    classCode: 'A',
    ownerName: 'Dana Whitfield',
    ownerEmail: 'dana.whitfield@riverton.example',
    templateId: 't-1',
    templateName: 'Vended System',
    nextReviewDue: '2026-12-01',
    lastReviewedAt: '2026-08-23T15:00:00Z',
    isArchived: false,
    updatedAt: '2026-10-01T00:00:00Z',
    expiringSoon: 0,
    soonestExpiry: null,
    ...overrides,
  };
}

const harbor = system('Harbor HR', { aliases: ['HRIS', 'Harbor', 'the HR system'], expiringSoon: 2, soonestExpiry: '2026-10-15' });
const keystone = system('Keystone Access', { lastReviewedAt: null, nextReviewDue: '2026-10-10', expiringSoon: 1, soonestExpiry: '2026-10-09' });
const permits = system('Permit Portal', { typeCode: 'Developed', ownerName: null, lastReviewedAt: '2026-03-05T15:00:00Z', nextReviewDue: '2026-06-03' });

describe('SystemsList', () => {
  const user = signal<MeResponse | null>(null);
  let http: HttpTestingController;
  const setPageSize = vi.fn();
  const show = vi.fn();

  function configure(q: string | null = null): void {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: ActivatedRoute, useValue: { snapshot: { queryParamMap: convertToParamMap(q ? { q } : {}) } } },
        { provide: CLOCK, useValue: () => new Date('2026-10-03T12:00:00Z') },
        { provide: LookupsService, useValue: fakeLookups },
        { provide: PreferencesService, useValue: { pageSize: () => 25, setPageSize } },
        { provide: ToastService, useValue: { show } },
        { provide: AuthService, useValue: { user } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  }

  beforeEach(() => {
    setPageSize.mockClear();
    show.mockClear();
  });

  afterEach(() => http.verify());

  /** The list request (the counts ask for one row each). */
  function listRequest(): TestRequest {
    return http.expectOne((r) => r.url === '/api/v1/systems' && r.params.get('pageSize') !== '1');
  }

  /** Answers the strip's and the class cells' counts. */
  function answerCounts(): void {
    for (const request of http.match((r) => r.url === '/api/v1/systems' && r.params.get('pageSize') === '1')) {
      const total = request.request.params.get('archived') ? 1 : ({ A: 3, B: 0, C: 2, D: 0 } as Record<string, number>)[request.request.params.get('class') ?? ''] ?? 5;
      request.flush({ items: [], total, page: 1, pageSize: 1 });
    }
  }

  /** Renders the list; its requests are then waiting (whenStable would wait for them too). */
  function render(q: string | null = null) {
    configure(q);
    const fixture = TestBed.createComponent(SystemsList);
    TestBed.tick();
    answerCounts();
    return fixture;
  }

  async function answer(fixture: ReturnType<typeof render>, items: SystemListItem[], total = items.length): Promise<HTMLElement> {
    listRequest().flush({ items, total, page: 1, pageSize: 25 });
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  /** Types into the name filter and lets it settle. */
  async function type(fixture: ReturnType<typeof render>, text: string): Promise<void> {
    const input = (fixture.nativeElement as HTMLElement).querySelector<HTMLInputElement>('#f-q')!;
    input.value = text;
    input.dispatchEvent(new Event('input'));
    await settle();
  }

  /** Lets a typed filter settle, then runs the effects that ask the API again. */
  async function settle(): Promise<void> {
    await new Promise((resolve) => setTimeout(resolve, FILTER_DELAY_MS + 30));
    TestBed.tick();
  }

  it('offers “New system” to Editors only', async () => {
    const button = (page: HTMLElement) => [...page.querySelectorAll('.page-head button')].find((b) => words(b) === 'New system');
    user.set({ id: 'u-1', userName: 'mlee', displayName: 'Marcus Lee', roles: ['Reader', 'Editor'] });
    const fixture = render();
    const page = await answer(fixture, [harbor]);
    expect(button(page)).toBeDefined();

    user.set({ id: 'u-2', userName: 'pr', displayName: 'Priya Raman', roles: ['Reader'] });
    await fixture.whenStable();
    expect(button(page)).toBeUndefined();
    user.set(null);
  });

  it('shows loading rows while the first page loads', () => {
    const fixture = render();
    const page = fixture.nativeElement as HTMLElement;

    expect(page.querySelectorAll('tr.skelrow')).toHaveLength(6);
    expect(page.querySelector('[role="status"]')?.textContent?.trim()).toBe('Loading systems…');
    listRequest().flush({ items: [], total: 0, page: 1, pageSize: 25 });
  });

  it('shows each system with its class, review state and expiring count', async () => {
    const fixture = render();
    const page = await answer(fixture, [harbor, keystone, permits]);
    const rows = page.querySelectorAll('tr.rrow');

    expect(page.querySelector('h1[data-focus]')?.textContent).toBe('Systems');
    expect(page.querySelector('[role="status"]')?.textContent?.replace(/\s+/g, ' ').trim()).toBe('3 systems, sorted by name.');
    expect([...page.querySelectorAll('.reg__strip span')].map((s) => s.textContent?.trim())).toEqual([
      'VITALS · Systems register',
      'Review cycle by class: A 90 d · B 180 d · C and D 365 d',
      '5 active · 1 archived',
    ]);
    expect([...rows[0]!.querySelectorAll('.spine span')].map((s) => s.textContent?.trim())).toEqual(['A', '90 d', 'Class A']);
    expect(rows[0]!.querySelector('a')?.getAttribute('href')).toBe('/systems/id-Harbor%20HR');
    expect(rows[0]!.querySelector('.rrow__desc')?.textContent?.trim()).toBe('Harbor HR does things.');
    expect(rows[0]!.querySelector('.col-rev .date')?.textContent).toBe('Aug 23, 2026');
    expect(rows[0]!.querySelector('.col-rev .cell-sub')?.textContent).toBe('41 days ago');
    expect(rows[0]!.querySelector('.dtag')?.className).toBe('dtag dtag--warn');
    expect(rows[0]!.querySelector('.col-exp .sr-only')?.textContent).toBe('2 certificates or secrets expire within 30 days');
    expect(rows[1]!.querySelector('.col-rev .none')?.textContent).toBe('Never reviewed');
    expect(rows[1]!.querySelector('.col-rev .stag')?.textContent?.trim()).toBe('Due in 7 d');
    expect(rows[1]!.querySelector('.dtag')?.className).toBe('dtag dtag--crit');
    expect(rows[2]!.querySelector('.col-owner')?.textContent?.trim()).toBe('No owner set');
    expect(words(rows[2]!.querySelector('.col-rev .stag--crit'))).toBe('Overdue 122 d');
    expect(rows[2]!.querySelector('.col-type')?.textContent?.trim()).toBe('Developed');
    expect(words(rows[2]!.querySelector('.col-exp'))).toBe('— None');
    expect([...page.querySelectorAll('.clsfilter button')].map((b) => b.getAttribute('aria-label'))).toEqual(['Class A, 3 systems', 'Class B, no systems', 'Class C, 2 systems', 'Class D, no systems']);
  });

  it('filters by part of a name or an alias, and says which alias matched', async () => {
    const fixture = render();
    await answer(fixture, [harbor, keystone, permits]);
    const input = (fixture.nativeElement as HTMLElement).querySelector<HTMLInputElement>('#f-q')!;

    input.value = '  hris ';
    input.dispatchEvent(new Event('input'));
    await settle();
    const request = listRequest();
    expect(request.request.params.get('q')).toBe('hris');
    expect(request.request.params.get('page')).toBe('1');
    request.flush({ items: [harbor], total: 1, page: 1, pageSize: 25 });
    await fixture.whenStable();
    const page = fixture.nativeElement as HTMLElement;

    expect(page.querySelector('.rrow__desc .aka')?.textContent?.replace(/\s+/g, ' ').trim()).toBe('Also known as HRIS');
    expect(page.querySelector('.rrow__desc mark')?.textContent).toBe('HRIS');
    expect(page.querySelector('[role="status"]')?.textContent?.replace(/\s+/g, ' ').trim()).toBe('1 of 5 systems match “hris”.');
  });

  it('starts with the name filter from the address', async () => {
    const fixture = render('payroll');

    expect(listRequest().request.params.get('q')).toBe('payroll');
    expect((fixture.nativeElement as HTMLElement).querySelector<HTMLInputElement>('#f-q')?.value).toBe('payroll');
  });

  it('filters by type, class, owner and archived, starting again at page 1', async () => {
    const fixture = render();
    await answer(fixture, [harbor]);
    const page = fixture.nativeElement as HTMLElement;

    const select = page.querySelector<HTMLSelectElement>('#f-type')!;
    select.value = 'Developed';
    select.dispatchEvent(new Event('change'));
    page.querySelector<HTMLButtonElement>('.clsfilter button')!.click();
    page.querySelector<HTMLButtonElement>('[role="switch"]')!.click();
    const owner = page.querySelector<HTMLInputElement>('#f-owner')!;
    owner.value = 'whitfield';
    owner.dispatchEvent(new Event('input'));
    await settle();

    // The switches asked at once and the owner a moment later; only the last request is still wanted.
    const requests = http.match((r) => r.url === '/api/v1/systems' && r.params.get('pageSize') !== '1');
    expect(requests.slice(0, -1).every((r) => r.cancelled)).toBe(true);
    const params = requests.at(-1)!.request.params;
    expect([params.get('type'), params.get('class'), params.get('owner'), params.get('archived'), params.get('page')]).toEqual(['Developed', 'A', 'whitfield', 'true', '1']);
    expect(page.querySelector('.clsfilter button')?.getAttribute('aria-pressed')).toBe('true');
    expect(page.querySelector('[role="switch"]')?.getAttribute('aria-checked')).toBe('true');
  });

  it('asks for the page chosen, and starts again at page 1 once a typed filter settles', async () => {
    const fixture = render();
    await answer(fixture, [harbor], 40);
    const page = fixture.nativeElement as HTMLElement;

    page.querySelector<HTMLButtonElement>('[aria-label="Next page"]')!.click();
    TestBed.tick();
    const second = listRequest();
    expect(second.request.params.get('page')).toBe('2');
    second.flush({ items: [keystone], total: 40, page: 2, pageSize: 25 });
    await fixture.whenStable();
    expect(page.querySelector('.pager [aria-current="page"]')?.textContent?.trim()).toBe('2');

    await type(fixture, 'hr');
    const filtered = listRequest();
    expect([filtered.request.params.get('q'), filtered.request.params.get('page')]).toEqual(['hr', '1']);
    filtered.flush({ items: [harbor], total: 1, page: 1, pageSize: 25 });
  });

  it('goes back to the last page when the total shrinks under the page asked for', async () => {
    const fixture = render();
    await answer(fixture, [harbor], 40);
    const page = fixture.nativeElement as HTMLElement;

    page.querySelector<HTMLButtonElement>('[aria-label="Next page"]')!.click();
    TestBed.tick();
    listRequest().flush({ items: [], total: 20, page: 2, pageSize: 25 });

    const again = await vi.waitFor(() => {
      TestBed.tick();
      return listRequest();
    });
    expect(again.request.params.get('page')).toBe('1');
    again.flush({ items: [harbor], total: 20, page: 1, pageSize: 25 });
    await fixture.whenStable();
    expect(page.querySelector('.pager [aria-current="page"]')).toBeNull();
    expect(page.querySelector('.pager__pos')?.textContent).toBe('1–20 of 20');
  });

  it('says when nothing matches, and offers to clear the filters or look in Knowledge', async () => {
    const fixture = render('payroll');
    const page = await answer(fixture, []);

    expect(page.querySelector('.regmsg h3')?.textContent).toBe('No systems match “payroll”');
    expect(page.querySelector('.regmsg a')?.getAttribute('href')).toBe('/knowledge?q=payroll');
    page.querySelector<HTMLButtonElement>('.regmsg .btn')!.click();
    await settle();

    expect(listRequest().request.params.has('q')).toBe(false);
  });

  it('says what failed and tries again', async () => {
    const fixture = render();
    listRequest().error(new ProgressEvent('error'), { status: 0, statusText: 'Unknown Error' });
    await fixture.whenStable();
    const page = fixture.nativeElement as HTMLElement;

    expect(page.querySelector('.regmsg [role="alert"] h3')?.textContent).toBe('The systems list didn’t load');
    expect(page.querySelector('.regmsg p')?.textContent).toContain('couldn’t reach the server');
    page.querySelector<HTMLButtonElement>('.regmsg .btn')!.click();
    TestBed.tick();

    await answer(fixture, [harbor]);
    expect(page.querySelectorAll('tr.rrow')).toHaveLength(1);
  });

  it('remembers the rows per page', async () => {
    const fixture = render();
    await answer(fixture, [harbor], 40);
    const select = (fixture.nativeElement as HTMLElement).querySelector<HTMLSelectElement>('.rpp select')!;

    select.value = '50';
    select.dispatchEvent(new Event('change'));
    TestBed.tick();

    expect(listRequest().request.params.get('pageSize')).toBe('50');
    expect(setPageSize).toHaveBeenCalledWith('systems', 50);
    expect(show).toHaveBeenCalledWith('Showing up to 50 rows. Saved as your preference.');
  });
});
