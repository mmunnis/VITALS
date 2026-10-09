import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Title } from '@angular/platform-browser';
import { provideRouter } from '@angular/router';
import type { LookupList, LookupUsage } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { CLOCK } from '../shared/dates';
import { LookupsService } from '../shared/lookups.service';
import { ToastService } from '../shared/toast.service';
import { supportDialogs, words } from '../testing';
import { LookupsPage } from './lookups-page';
import { MARCUS, NOW, at } from './testing';

function classes(overrides: Partial<LookupList> = {}): LookupList {
  return {
    category: 'SystemClass',
    values: [
      { code: 'A', label: 'A', sortOrder: 10, isActive: true, reviewCycleDays: 90, inverseLabel: null },
      { code: 'B', label: 'B', sortOrder: 20, isActive: true, reviewCycleDays: 180, inverseLabel: null },
      { code: 'C', label: 'C', sortOrder: 30, isActive: true, reviewCycleDays: 365, inverseLabel: null },
      { code: 'D', label: 'D', sortOrder: 40, isActive: false, reviewCycleDays: 365, inverseLabel: null },
    ],
    version: 7,
    ...overrides,
  };
}

function classUsage(): LookupUsage {
  return {
    category: 'SystemClass',
    values: [
      { code: 'A', uses: 4, records: 4 },
      { code: 'B', uses: 4, records: 4 },
      { code: 'C', uses: 3, records: 3 },
      { code: 'D', uses: 0, records: 0 },
    ],
    lastChange: { at: at(9, 28, 10, 14), byId: 'u-sam', byName: 'Sam Whitaker' },
    today: '2026-10-03',
    reviews: [
      { systemId: 's1', name: 'GIS Map Services', classCode: 'B', basedOn: '2026-08-11', nextReviewDue: '2027-02-07' },
      { systemId: 's2', name: '311 Request Hub', classCode: 'B', basedOn: '2026-06-02', nextReviewDue: '2026-11-29' },
      { systemId: 's3', name: 'Grants Tracker', classCode: 'B', basedOn: '2026-05-14', nextReviewDue: '2026-11-10' },
    ],
  };
}

describe('LookupsPage', () => {
  let http: HttpTestingController;
  const show = vi.fn();
  const refresh = vi.fn();

  beforeEach(() => {
    supportDialogs();
    show.mockClear();
    refresh.mockClear();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: CLOCK, useValue: () => NOW },
        { provide: AuthService, useValue: { user: signal(MARCUS) } },
        { provide: ToastService, useValue: { show } },
        { provide: LookupsService, useValue: { values: (category: string) => (category === 'SystemClass' ? classes().values : []), refresh } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  async function settle(): Promise<void> {
    await new Promise((resolve) => setTimeout(resolve, 0));
    TestBed.tick();
  }

  async function open(list = 'system-classes', values: object = classes(), usage: object = classUsage()) {
    const fixture = TestBed.createComponent(LookupsPage);
    fixture.componentRef.setInput('list', list);
    TestBed.tick();
    const category = { 'system-classes': 'SystemClass', 'link-types': 'LinkType', environments: 'Environment', 'system-types': 'SystemType' }[list];
    if (category) {
      http.expectOne(`/api/v1/lookups/${category}`).flush(values);
      http.expectOne(`/api/v1/lookups/${category}/usage`).flush(usage);
    }

    await fixture.whenStable();
    return { fixture, page: fixture.nativeElement as HTMLElement };
  }

  const rows = (page: HTMLElement) => [...page.querySelectorAll('tbody tr')].map((tr) => words(tr));
  const input = (page: HTMLElement, id: string) => page.querySelector<HTMLInputElement>(`#${id}`)!;
  const type = (page: HTMLElement, id: string, value: string) => {
    input(page, id).value = value;
    input(page, id).dispatchEvent(new Event('input'));
  };
  const button = (page: HTMLElement, label: string) => page.querySelector<HTMLButtonElement>(`[aria-label="${label}"]`)!;
  const changes = (page: HTMLElement) => [...page.querySelectorAll('#lk-changes li')].map((li) => words(li));
  const submit = (page: HTMLElement) => page.querySelector('form')!.dispatchEvent(new Event('submit'));

  it('shows the list with its values, their cycles, uses and whether they’re offered', async () => {
    const { page } = await open();

    expect([...page.querySelectorAll('.lkcat')].map((a) => [words(a), a.getAttribute('aria-current')])).toEqual([
      ['System types Vended, developed or infrastructure', null],
      ['System classes 4 values Each with its review cycle in days', 'page'],
      ['Environments Named on each server row', null],
      ['Link types Each with the label its other end shows', null],
    ]);
    expect(words(page.querySelector('.reg__strip'))).toBe('VITALS · Lookups · System classes Saved Sep 28 at 10:14 by Sam Whitaker');
    expect([...page.querySelectorAll('thead th')].map((th) => words(th))).toEqual(['Order', 'Code', 'Label', 'Review cycle', 'In use', 'Offered', 'Delete']);
    expect(rows(page)).toEqual([
      '1 A A Label for A Review cycle for class A, in days days 4 systems Can’t be deleted Offered In use, so it can’t be deleted',
      '2 B B Label for B Review cycle for class B, in days days 4 systems Can’t be deleted Offered In use, so it can’t be deleted',
      '3 C C Label for C Review cycle for class C, in days days 3 systems Can’t be deleted Offered In use, so it can’t be deleted',
      '4 D D Label for D Review cycle for class D, in days days Not used So it can be deleted Not offered Records that have it keep it',
    ]);
    expect(input(page, 'days-1').value).toBe('180');
    expect(page.querySelector('.lk-use a')!.getAttribute('href')).toBe('/search?class=A&archived=true');
    expect(page.querySelectorAll('tbody tr')[3]!.classList).toContain('is-off');
    expect(button(page, 'Delete D')).not.toBeNull();
    expect(button(page, 'Move A up').disabled).toBe(true);
    expect(words(page.querySelector('.lkfoot'))).toBe('The whole list is saved at once. Every change goes in the audit log. 4 values · 1 not offered');
    expect(words(page.querySelector('.savebar'))).toBe('No unsaved changes Discard changes Save system classes');
    expect(TestBed.inject(Title).getTitle()).toBe('System classes · Lookups · VITALS');
  });

  it('says what a changed cycle does to the class’s reviews, and lists the change', async () => {
    const { fixture, page } = await open();

    type(page, 'days-1', '120');
    await fixture.whenStable();

    expect(words(page.querySelector('.lk-impact'))).toBe('Moves the next review of 3 class B systems 60 days earlier. 2 become overdue: 311 Request Hub and Grants Tracker.');
    expect(page.querySelectorAll('tbody tr')[1]!.classList).toContain('is-changed');
    expect(words(page.querySelector('.dirtychip'))).toBe('1 unsaved change');
    page.querySelector<HTMLButtonElement>('.dirtychip')!.click();
    await fixture.whenStable();
    expect(changes(page)).toEqual(['Class B Review cycle 180 → 120 days']);
    expect(fixture.componentInstance.hasUnsavedChanges()).toBe(true);

    page.querySelector<HTMLButtonElement>('.savebar .actions .btn')!.click();
    await fixture.whenStable();
    expect(input(page, 'days-1').value).toBe('180');
    expect(words(page.querySelector('.savebar__status'))).toBe('No unsaved changes');
    expect(show).toHaveBeenCalledWith('Changes discarded.');
  });

  it('moves a value with the keyboard’s buttons, keeping the focus on it, and says where it went', async () => {
    const { fixture, page } = await open();

    button(page, 'Move A down').click();
    await fixture.whenStable();

    expect(rows(page).map((r) => r.slice(0, 3))).toEqual(['1 B', '2 A', '3 C', '4 D']);
    expect(document.activeElement).toBe(button(page, 'Move A down'));
    expect(words(page.querySelector('[aria-live]'))).toBe('Moved A to position 2 of 4.');
    expect(page.querySelectorAll('tbody tr')[1]!.classList).toContain('is-moved');

    button(page, 'Move A up').click();
    await fixture.whenStable();
    expect(rows(page).map((r) => r.slice(0, 3))).toEqual(['1 A', '2 B', '3 C', '4 D']);
    expect(document.activeElement).toBe(button(page, 'Move A down'));
  });

  it('turns a value off for new records, and says records that have it keep it', async () => {
    const { fixture, page } = await open();

    button(page, 'Offered: A').click();
    await fixture.whenStable();

    expect(button(page, 'Offered: A').getAttribute('aria-checked')).toBe('false');
    expect(show).toHaveBeenCalledWith('A won’t be offered for new records. Records that have it keep it.');
    expect(words(page.querySelector('.dirtychip'))).toBe('1 unsaved change');
  });

  it('deletes an unused value when saved, and puts the focus on the next', async () => {
    const { fixture, page } = await open();

    button(page, 'Delete D').click();
    await fixture.whenStable();

    expect(rows(page)).toHaveLength(3);
    expect(show).toHaveBeenCalledWith('D will be deleted when you save.');
    expect(document.activeElement).toBe(input(page, 'label-2'));
  });

  it('adds a value, which needs a code and a label, and saves the whole list in its order with the version read', async () => {
    const { fixture, page } = await open();

    page.querySelector<HTMLButtonElement>('.addfield')!.click();
    await fixture.whenStable();
    const key = page.querySelector('tbody tr:last-child input')!.id.replace('code-', '');
    expect(document.activeElement).toBe(input(page, `code-${key}`));
    expect(words(page.querySelector('.addfield'))).toBe('Add a class');
    expect(words(page.querySelector('tbody tr:last-child .lk-use'))).toBe('New: not used yet');

    submit(page);
    await fixture.whenStable();
    expect(show).toHaveBeenCalledWith('A new value needs a code and a label.');

    type(page, `code-${key}`, 'E');
    type(page, `label-${key}`, 'Emergency');
    type(page, `days-${key}`, '30');
    submit(page);
    const request = http.expectOne({ method: 'PUT', url: '/api/v1/lookups/SystemClass' });
    expect(request.request.body).toEqual({
      values: [
        { code: 'A', label: 'A', sortOrder: 10, isActive: true, reviewCycleDays: 90, inverseLabel: null },
        { code: 'B', label: 'B', sortOrder: 20, isActive: true, reviewCycleDays: 180, inverseLabel: null },
        { code: 'C', label: 'C', sortOrder: 30, isActive: true, reviewCycleDays: 365, inverseLabel: null },
        { code: 'D', label: 'D', sortOrder: 40, isActive: false, reviewCycleDays: 365, inverseLabel: null },
        { code: 'E', label: 'Emergency', sortOrder: 50, isActive: true, reviewCycleDays: 30, inverseLabel: null },
      ],
      expectedVersion: 7,
    });
    const after = classes({ values: [...classes().values, { code: 'E', label: 'Emergency', sortOrder: 50, isActive: true, reviewCycleDays: 30, inverseLabel: null }], version: 8 });
    request.flush(after);
    await settle();
    http.expectOne('/api/v1/lookups/SystemClass/usage').flush(classUsage());
    await fixture.whenStable();

    expect(show).toHaveBeenCalledWith('System classes saved.');
    expect(refresh).toHaveBeenCalledWith('SystemClass');
    expect(words(page.querySelector('.savebar__status'))).toBe('No unsaved changes');
    expect(rows(page)).toHaveLength(5);
  });

  it('says someone else saved first, keeps the changes listed, and reloads theirs', async () => {
    const { fixture, page } = await open();

    type(page, 'days-1', '120');
    submit(page);
    http.expectOne('/api/v1/lookups/SystemClass').flush({ title: 'Someone else changed these values. Reload them and try again.', status: 409, currentVersion: 8 }, { status: 409, statusText: 'Conflict' });
    await fixture.whenStable();
    await settle();

    expect(words(page.querySelector('.lknotice h2'))).toBe('Someone else changed the system classes');
    expect(document.activeElement).toBe(page.querySelector('.lknotice h2'));
    expect(changes(page)).toEqual(['Class B Review cycle 180 → 120 days']);
    expect(page.querySelector('#lk-changes')!.hasAttribute('hidden')).toBe(false);

    page.querySelector<HTMLButtonElement>('.lknotice .btn')!.click();
    await settle();
    http.expectOne('/api/v1/lookups/SystemClass').flush(classes({ version: 8 }));
    http.expectOne('/api/v1/lookups/SystemClass/usage').flush(classUsage());
    await fixture.whenStable();

    expect(page.querySelector('.lknotice')).toBeNull();
    expect(input(page, 'days-1').value).toBe('180');
  });

  it('forgets what it said about one list when another opens', async () => {
    const { fixture, page } = await open();

    type(page, 'days-1', '120');
    submit(page);
    http.expectOne('/api/v1/lookups/SystemClass').flush({ title: 'Someone else changed these values.', status: 409, currentVersion: 8 }, { status: 409, statusText: 'Conflict' });
    await fixture.whenStable();
    expect(page.querySelector('.lknotice')).not.toBeNull();

    fixture.componentRef.setInput('list', 'system-types');
    TestBed.tick();
    http.expectOne('/api/v1/lookups/SystemType').flush({ category: 'SystemType', values: [{ code: 'Vended', label: 'Vended', sortOrder: 10, isActive: true, reviewCycleDays: null, inverseLabel: null }], version: 3 });
    http.expectOne('/api/v1/lookups/SystemType/usage').flush({ category: 'SystemType', values: [], lastChange: null, today: '2026-10-03', reviews: [] });
    await fixture.whenStable();

    expect(page.querySelector('.lknotice')).toBeNull();
    expect(words(page.querySelector('.savebar__status'))).toBe('No unsaved changes');
    expect(TestBed.inject(Title).getTitle()).toBe('System types · Lookups · VITALS');
  });

  it('says why a save was refused, on the field when it has one', async () => {
    const { fixture, page } = await open();

    type(page, 'days-0', '9999');
    submit(page);
    http.expectOne('/api/v1/lookups/SystemClass').flush({ title: 'One or more validation errors occurred.', status: 400, errors: { 'values[0].reviewCycleDays': ['Use a number of days from 1 to 3650.'] } }, { status: 400, statusText: 'Bad Request' });
    await fixture.whenStable();

    expect(words(page.querySelector('.lknotice'))).toContain('The system classes weren’t saved Use a number of days from 1 to 3650.');
    expect(words(page.querySelector('#days-0-err'))).toBe('Use a number of days from 1 to 3650.');
    expect(input(page, 'days-0').getAttribute('aria-invalid')).toBe('true');

    type(page, 'days-0', '90');
    await fixture.whenStable();
    expect(page.querySelector('#days-0-err')).toBeNull();
  });

  it('says when a value left out is still in use', async () => {
    const { fixture, page } = await open();

    button(page, 'Delete D').click();
    submit(page);
    http.expectOne('/api/v1/lookups/SystemClass').flush({ title: 'D is in use, so it can’t be deleted. Deactivate it instead.', status: 409 }, { status: 409, statusText: 'Conflict' });
    await fixture.whenStable();

    expect(words(page.querySelector('.lknotice p'))).toBe('D is in use, so it can’t be deleted. Deactivate it instead.');
  });

  it('shows a link type’s inverse label and how it reads both ways', async () => {
    const links = { category: 'LinkType', values: [{ code: 'depends-on', label: 'Depends on', sortOrder: 10, isActive: true, reviewCycleDays: null, inverseLabel: 'Required by' }], version: 2 };
    const usage = { category: 'LinkType', values: [{ code: 'depends-on', uses: 6, records: 9 }], lastChange: null, today: '2026-10-03', reviews: [] };
    const { fixture, page } = await open('link-types', links, usage);

    expect([...page.querySelectorAll('thead th')].map((th) => words(th))).toContain('Inverse label');
    expect(words(page.querySelector('.lk-use'))).toBe('6 links Can’t be deleted');
    expect(page.querySelector('.lk-use a')).toBeNull();
    type(page, 'inverse-0', 'Needed by');
    await fixture.whenStable();
    expect(words(page.querySelector('app-link-reads'))).toBe('Record A depends on Record B Record B needed by Record A');
  });

  it('says when there is no such list', async () => {
    const { page } = await open('colours');

    expect(words(page.querySelector('.regmsg h2'))).toBe('There’s no lookup list called colours');
  });
});
