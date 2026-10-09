import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import type { TemplateRecords as RecordsPage, TemplateRegisterItem } from '../../api/types';
import { PreferencesService } from '../../preferences/preferences.service';
import { SEEDED_TEMPLATES } from '../../shared/template-codes';
import { ToastService } from '../../shared/toast.service';
import { words } from '../../testing';
import { at } from '../testing';
import { TemplateRecords } from './template-records';
import { registerItem, templateRecord, templateRecords } from './testing';

describe('TemplateRecords', () => {
  const show = vi.fn();
  const setPageSize = vi.fn();
  let http: HttpTestingController;
  const url = `/api/v1/templates/${SEEDED_TEMPLATES.vendedSystem}/records`;

  const OLDER = [templateRecord(), templateRecord({ id: 'r-fleetwise', name: 'Fleetwise Maintenance', classCode: 'C', ownerName: 'Rob Tanaka', updatedAt: at(9, 18, 9, 0, 2025), updatedBy: 'Rob Tanaka' })];
  const CURRENT = templateRecord({ id: 'r-harbor', name: 'Harbor HR', ownerName: 'Dana Whitfield', templateVersion: 3, updatedAt: at(9, 30), updatedBy: 'Marcus Lee' });

  beforeEach(() => {
    show.mockClear();
    setPageSize.mockClear();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: PreferencesService, useValue: { pageSize: (_list: string, fallback: number) => fallback, setPageSize } },
        { provide: ToastService, useValue: { show } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  async function render(template: TemplateRegisterItem = registerItem(), page?: RecordsPage, query = `${url}?page=1&pageSize=25&olderThan=3`) {
    const fixture = TestBed.createComponent(TemplateRecords);
    fixture.componentRef.setInput('template', template);
    TestBed.tick();
    if (page) {
      http.expectOne(query).flush(page);
      await fixture.whenStable();
    }

    return { fixture, element: fixture.nativeElement as HTMLElement };
  }

  async function answer(fixture: ComponentFixture<TemplateRecords>, query: string, page: RecordsPage): Promise<void> {
    TestBed.tick();
    http.expectOne(query).flush(page);
    await fixture.whenStable();
  }

  const rowsOf = (element: HTMLElement) => [...element.querySelectorAll('tbody tr')].map((r) => words(r));

  it('lists the records on older versions, oldest first, each linking to its update', async () => {
    const { element } = await render(registerItem(), templateRecords(OLDER, { allRecords: 7, onOlderVersions: 2 }));

    expect(words(element.querySelector('.reg__strip'))).toBe('VITALS · Vended System · Records by version Each record moves to v3 when its editor accepts the update 7 systems');
    expect(words(element.querySelector('[role=status]'))).toBe('2 on older versions · oldest first');
    expect(words(element.querySelector('.vfilter'))).toBe('On older versions 2 All 7');
    expect(rowsOf(element)).toEqual([
      'A Courtroom Recording Class A · Ana Okafor v2 1 behind Jul 10, 2026 by Ana Okafor Review update on Courtroom Recording',
      'C Fleetwise Maintenance Class C · Rob Tanaka v2 1 behind Sep 18, 2025 by Rob Tanaka Review update on Fleetwise Maintenance',
    ]);
    expect(element.querySelector('.t-act a')!.getAttribute('href')).toBe('/systems/r-courtroom/template-update');
    expect(words(element.querySelector('.reg__foot'))).toBe('There’s no bulk upgrade. Each record shows “Review template update” until its editor accepts it. Show 10 25 50 Saved');
    expect(element.querySelector('app-pager')).toBeNull();
  });

  it('lists every record with All, a current one opening the record itself', async () => {
    const { fixture, element } = await render(registerItem(), templateRecords(OLDER, { allRecords: 3, onOlderVersions: 2 }));

    element.querySelectorAll<HTMLButtonElement>('.vfilter button')[1]!.click();
    await answer(fixture, `${url}?page=1&pageSize=25`, templateRecords([...OLDER, CURRENT], { onOlderVersions: 2 }));

    expect(element.querySelectorAll('.vfilter button')[1]!.getAttribute('aria-pressed')).toBe('true');
    expect(words(element.querySelector('[role=status]'))).toBe('3 systems · oldest version first');
    expect(rowsOf(element)[2]).toBe('A Harbor HR Class A · Dana Whitfield v3 current Sep 30, 2026 by Marcus Lee Open Harbor HR');
    expect(element.querySelectorAll('.t-act a')[2]!.getAttribute('href')).toBe('/systems/r-harbor');
  });

  it('shows the system each component is part of', async () => {
    const template = registerItem({ id: SEEDED_TEMPLATES.interface, name: 'Interface', appliesTo: 'component', currentVersion: 2 });
    const component = templateRecord({ id: 'c-payroll', kind: 'component', name: 'Payroll export feed', classCode: null, ownerName: null, system: { id: 'r-harbor', name: 'Harbor HR', classCode: 'A' }, templateVersion: 1 });
    const { element } = await render(template, templateRecords([component], { currentVersion: 2, onOlderVersions: 1 }), `/api/v1/templates/${SEEDED_TEMPLATES.interface}/records?page=1&pageSize=25&olderThan=2`);

    expect([...element.querySelectorAll('thead th')].map((th) => words(th))).toEqual(['Kind', 'Component', 'Part of', 'On version', 'Last changed', 'Open']);
    expect(rowsOf(element)).toEqual(['IFC Payroll export feed Interface A Harbor HR v1 1 behind Jul 10, 2026 by Ana Okafor Review update on Payroll export feed']);
    expect(element.querySelector('.syslink a')!.getAttribute('href')).toBe('/systems/r-harbor');
    expect(element.querySelector('.t-act a')!.getAttribute('href')).toBe('/components/c-payroll/template-update');
  });

  it('says when every record is on the current version, or none uses the template yet', async () => {
    const current = await render(registerItem(), templateRecords([], { allRecords: 5, onOlderVersions: 0 }));
    expect(words(current.element.querySelector('.regmsg__body'))).toBe('Every system is on version 3 Nothing is waiting for an update.');

    const unused = await render(registerItem({ records: [] }), templateRecords([], { allRecords: 0, onOlderVersions: 0 }));
    expect(words(unused.element.querySelector('.regmsg__body'))).toBe('No system uses Vended System yet New systems made with it are listed here, with the version each is on.');
  });

  it('says nobody can choose a template not yet published, without asking for its records', async () => {
    const { fixture, element } = await render(registerItem({ currentVersion: 0, publishedAt: null, publishedBy: null, records: [] }));
    await fixture.whenStable();

    expect(words(element.querySelector('.regmsg__body'))).toBe('No records yet Nobody can choose Vended System until you publish version 1.');
    expect(element.querySelector('.vfilter')).toBeNull();
  });

  it('pages through many records and remembers how many a page shows', async () => {
    const { fixture, element } = await render(registerItem(), templateRecords(OLDER, { total: 40, allRecords: 40, onOlderVersions: 40 }));
    expect(words(element.querySelector('.pager__pos'))).toBe('1–25 of 40');

    element.querySelector<HTMLButtonElement>('[aria-label="Page 2"]')!.click();
    await answer(fixture, `${url}?page=2&pageSize=25&olderThan=3`, templateRecords(OLDER, { total: 40, page: 2, allRecords: 40, onOlderVersions: 40 }));
    expect(words(element.querySelector('.pager__pos'))).toBe('26–40 of 40');

    const size = element.querySelector<HTMLSelectElement>('[aria-label="Records per page"]')!;
    size.value = '50';
    size.dispatchEvent(new Event('change'));
    await answer(fixture, `${url}?page=1&pageSize=50&olderThan=3`, templateRecords(OLDER, { total: 40, pageSize: 50, allRecords: 40, onOlderVersions: 40 }));

    expect(setPageSize).toHaveBeenCalledWith('templates.records', 50);
    expect(show).toHaveBeenCalledWith('Showing 50 records a page. VITALS remembers this for you.');
    expect(element.querySelector('app-pager')).toBeNull();
  });

  it('says when the records didn’t load, and tries again', async () => {
    const { fixture, element } = await render();
    http.expectOne(`${url}?page=1&pageSize=25&olderThan=3`).flush({ title: 'Boom' }, { status: 500, statusText: 'Server Error' });
    await fixture.whenStable();
    expect(words(element.querySelector('[role=alert] h3'))).toBe('The records didn’t load');

    element.querySelector<HTMLButtonElement>('[role=alert] .btn')!.click();
    await answer(fixture, `${url}?page=1&pageSize=25&olderThan=3`, templateRecords(OLDER));
    expect(rowsOf(element)).toHaveLength(2);
  });
});
