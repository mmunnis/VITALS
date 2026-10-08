import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, type TestRequest, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import type { ReminderLogEntry, ReminderSettings } from '../api/types';
import { PreferencesService } from '../preferences/preferences.service';
import { NOW, digestEntry, reminderSettings, run } from '../reminders/testing';
import { CLOCK } from '../shared/dates';
import { FILTER_DELAY_MS } from '../shared/debounced';
import { ToastService } from '../shared/toast.service';
import { words } from '../testing';
import { RemindersLogPage } from './reminders-log-page';

const LOG = '/api/v1/reminders';
const SETTINGS = '/api/v1/settings/reminders';

describe('the Reminders log page', () => {
  let http: HttpTestingController;
  const setPageSize = vi.fn();
  const show = vi.fn();

  function render(params: Record<string, string> = {}, settings: ReminderSettings = reminderSettings()) {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: ActivatedRoute, useValue: { snapshot: { queryParamMap: convertToParamMap(params) } } },
        { provide: CLOCK, useValue: () => NOW },
        { provide: PreferencesService, useValue: { pageSize: () => 25, setPageSize } },
        { provide: ToastService, useValue: { show } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(RemindersLogPage);
    TestBed.tick();
    http.expectOne(SETTINGS).flush(settings);
    return fixture;
  }

  function request(): TestRequest {
    return http.expectOne((r) => r.url === LOG);
  }

  async function answer(fixture: ReturnType<typeof render>, entries: ReminderLogEntry[], total = entries.length): Promise<HTMLElement> {
    request().flush({ entries, total, page: 1, pageSize: 25, runs: [run()] });
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  /** The text as it reads, the screen-reader words included. */
  function text(element: Element | null): string {
    return element?.textContent?.replace(/\s+/g, ' ').trim() ?? '';
  }

  async function settle(): Promise<void> {
    await new Promise((resolve) => setTimeout(resolve, FILTER_DELAY_MS + 30));
    TestBed.tick();
  }

  beforeEach(() => {
    setPageSize.mockClear();
    show.mockClear();
  });

  afterEach(() => http.verify());

  it('lists the last 7 days by day, each with its run, newest first', async () => {
    const fixture = render();
    const asked = request();
    expect(asked.request.params.keys().sort()).toEqual(['days', 'page', 'pageSize']);
    expect([asked.request.params.get('days'), asked.request.params.get('page'), asked.request.params.get('pageSize')]).toEqual(['7', '1', '25']);
    asked.flush({ entries: [digestEntry('hris@riverton.example'), digestEntry('fleet@riverton.example', { deliveryState: 'failed', attempts: 2, problem: 'The relay refused fleet@riverton.example: 550 5.1.1' })], total: 2, page: 1, pageSize: 25, runs: [run()] });
    await fixture.whenStable();
    const page = fixture.nativeElement as HTMLElement;

    expect(words(page.querySelector('.reg__status [role="status"]'))).toBe('2 entries · last 7 days');
    expect(words(page.querySelector('.reg__strip'))).toBe('VITALS · Reminders log Daily run 07:00 Central Standard Time');
    expect(words(page.querySelector('.grp'))).toMatch(/^Saturday, October 3 Run at \d\d:\d\d on vitals-app-02 · 3 digests · 1 not delivered$/);
    const rows = [...page.querySelectorAll('tbody tr:not(.grp)')];
    expect(rows.map((r) => words(r.querySelector('.col-ev')))).toEqual(['Digest sent', 'Not delivered']);
    expect(words(rows[0]!.querySelector('[data-label="Record"]'))).toBe('Harbor HR › Payroll export feed svc_harbor_sftp · Secret · 30 days');
    expect(rows[0]!.querySelector('a')!.getAttribute('href')).toBe('/components/e1000000-0000-7000-8000-000000000001#sec-panel-reminders');
    expect(text(rows[1]!.querySelector('.addr-chip'))).toBe('fleet@riverton.example');
    expect(rows[1]!.querySelector('.addr-chip')!.classList).toContain('is-fail');
    expect(words(rows[1]!.querySelector('.col-state .stag'))).toBe('Will retry');
    expect(page.querySelector('.notice')).toBeNull();
  });

  it('starts from the filters in the address, and narrows by record, person and state as they are chosen', async () => {
    const fixture = render({ state: 'notDelivered', days: '30' });
    const first = request();
    expect([first.request.params.get('state'), first.request.params.get('days')]).toEqual(['notDelivered', '30']);
    first.flush({ entries: [], total: 0, page: 1, pageSize: 25, runs: [] });
    await fixture.whenStable();
    const page = fixture.nativeElement as HTMLElement;
    expect(page.querySelector<HTMLSelectElement>('#f-state')!.value).toBe('notDelivered');
    expect([...page.querySelectorAll('.chips button')].map(text)).toEqual(['State: Not delivered, remove', 'Clear all']);

    const record = page.querySelector<HTMLInputElement>('#f-rec')!;
    record.value = 'harbor';
    record.dispatchEvent(new Event('input'));
    const person = page.querySelector<HTMLInputElement>('#f-to')!;
    person.value = ' dana ';
    person.dispatchEvent(new Event('input'));
    await settle();
    const narrowed = request();
    expect([narrowed.request.params.get('record'), narrowed.request.params.get('person'), narrowed.request.params.get('page')]).toEqual(['harbor', 'dana', '1']);
    narrowed.flush({ entries: [], total: 0, page: 1, pageSize: 25, runs: [] });
    await fixture.whenStable();

    expect([...page.querySelectorAll('.chips button')].map(text)).toEqual(['Record: harbor, remove', 'Recipient: dana, remove', 'State: Not delivered, remove', 'Clear all']);
    expect(words(page.querySelector('.regmsg'))).toBe('0 No entries match Nothing in the last 30 days matches these filters. Try a longer date range, or clear a filter. Clear filters');

    [...page.querySelectorAll<HTMLButtonElement>('.regmsg button')].find((b) => words(b) === 'Clear filters')!.click();
    await settle();
    expect(document.activeElement).toBe(record);
    // The state clears at once, the typed filters once they settle: the first request gives way to the second.
    const asked = http.match((r) => r.url === LOG);
    expect(asked.slice(0, -1).every((r) => r.cancelled)).toBe(true);
    const cleared = asked.at(-1)!;
    expect(cleared.request.params.has('record') || cleared.request.params.has('person') || cleared.request.params.has('state')).toBe(false);
    cleared.flush({ entries: [], total: 0, page: 1, pageSize: 25, runs: [] });
    await fixture.whenStable();
    expect(page.querySelector('.chips')).toBeNull();
    expect(words(page.querySelector('.regmsg h2'))).toBe('Nothing in the log');
  });

  it('removes one filter by its chip, and changes how far back it looks', async () => {
    const fixture = render({ state: 'acknowledged', record: 'keystone' });
    const page = await answer(fixture, []);
    [...page.querySelectorAll<HTMLButtonElement>('.chips .lchip')].find((b) => words(b).startsWith('State'))!.click();
    TestBed.tick();
    const after = request();
    expect([after.request.params.get('record'), after.request.params.has('state')]).toEqual(['keystone', false]);
    after.flush({ entries: [], total: 0, page: 1, pageSize: 25, runs: [] });
    await fixture.whenStable();

    const days = page.querySelector<HTMLSelectElement>('#f-date')!;
    days.value = '365';
    days.dispatchEvent(new Event('change'));
    TestBed.tick();
    expect(request().request.params.get('days')).toBe('365');
  });

  it('remembers how many entries a page shows', async () => {
    const fixture = render();
    const page = await answer(fixture, [digestEntry('a@riverton.example')], 60);
    const size = page.querySelector<HTMLSelectElement>('select[aria-label="Entries per page"]')!;
    size.value = '50';
    size.dispatchEvent(new Event('change'));
    TestBed.tick();

    expect(request().request.params.get('pageSize')).toBe('50');
    expect(setPageSize).toHaveBeenCalledWith('reminders.log', 50);
    expect(show).toHaveBeenCalledWith('Showing up to 50 entries. Saved as your preference.');
  });

  it('says first when the last run couldn’t reach the relay', async () => {
    const settings = reminderSettings();
    const fixture = render(
      {},
      {
        ...settings,
        status: { ...settings.status, lastRun: run({ failed: 4, problem: 'Couldn’t reach smtp-relay.corp.riverton.example on port 587: Connection timed out' }), waiting: 4 },
      },
    );
    const page = await answer(fixture, []);

    expect(words(page.querySelector('.notice--err'))).toMatch(
      /^4 Waiting Today’s run couldn’t send through the mail relay Couldn’t reach smtp-relay\.corp\.riverton\.example on port 587: Connection timed out\. 4 digests weren’t sent\. They’ll be tried again at the next run, tomorrow at \d\d:\d\d\. Nothing is lost, and nobody gets a digest twice\. Test the relay$/,
    );
    expect(page.querySelector('.notice--err a')!.getAttribute('href')).toBe('/settings/reminders#s5');
  });

  it('says when the log couldn’t be read, keeping the filters, and tries again', async () => {
    const fixture = render({ record: 'harbor' });
    request().flush(null, { status: 503, statusText: 'Service Unavailable' });
    await fixture.whenStable();
    const page = fixture.nativeElement as HTMLElement;
    expect(words(page.querySelector('.regmsg h2'))).toBe('The log didn’t load');

    [...page.querySelectorAll<HTMLButtonElement>('.regmsg button')].find((b) => words(b) === 'Try again')!.click();
    TestBed.tick();
    expect(request().request.params.get('record')).toBe('harbor');
  });
});
