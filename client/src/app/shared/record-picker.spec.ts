import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import type { RecordLookupItem } from '../api/types';
import { lookupItem, words } from '../testing';
import { hostPlace, lookupGroups } from './record-lookup';
import { RecordPicker, marked } from './record-picker';

const HARBOR = '0199b1a0-0000-7000-8000-0000000000aa';

const FEED = lookupItem({ recordId: 'feed', name: 'Payroll export feed', kind: 'component', systemId: HARBOR, systemName: 'Harbor HR', templateId: '5eed0000-0000-7000-8000-000000000003', templateName: 'Interface', typeCode: 'Developed', shortDescription: 'Sends the payroll file to the bank.' });
const PAYROLL_DB = lookupItem({ recordId: 'paydb', name: 'Payroll database', kind: 'component', systemId: 'sql', systemName: 'SQLCLUS01', templateId: '5eed0000-0000-7000-8000-000000000007', templateName: 'Database', typeCode: 'Infrastructure', shortDescription: 'Pay runs.' });
const ALIAS_HOST = lookupItem({ recordId: 'sql', name: 'SQLCLUS01', typeCode: 'Infrastructure', match: 'host', host: { name: 'payroll-db.corp.riverton.example', fieldKey: 'dnsAliases', fieldLabel: 'DNS aliases', source: 'field', serverHost: null } });
const HARBOR_ALIAS = lookupItem({ recordId: HARBOR, name: 'Harbor HR', match: 'alias', alias: 'Payroll platform' });
const PAYROLL_SYSTEM = lookupItem({ recordId: 'rp', name: 'Riverton Pay', match: 'alias', alias: 'Payroll platform' });

@Component({
  selector: 'app-host',
  imports: [RecordPicker],
  template: `<app-record-picker [exclude]="exclude()" [linked]="linked()" [delay]="0" (chosen)="chosen.set($event)" />`,
})
class Host {
  readonly exclude = signal<string | null>(HARBOR);
  readonly linked = signal<ReadonlyMap<string, string>>(new Map([['paydb', 'Depends on']]));
  readonly chosen = signal<RecordLookupItem | null>(null);
}

describe('the record picker', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  async function search(q: string, answer: RecordLookupItem[]) {
    const fixture = TestBed.createComponent(Host);
    await fixture.whenStable();
    const element = fixture.nativeElement as HTMLElement;
    const box = element.querySelector<HTMLInputElement>('input[role="combobox"]')!;
    box.value = q;
    box.dispatchEvent(new Event('input'));
    (await vi.waitFor(() => http.expectOne((r) => r.url === '/api/v1/records/lookup' && r.params.get('q') === q.trim()))).flush(answer);
    await fixture.whenStable();
    return { fixture, element, box };
  }

  function press(box: HTMLInputElement, key: string): void {
    box.dispatchEvent(new KeyboardEvent('keydown', { key, cancelable: true }));
  }

  it('groups the results as systems, components and databases, and host names, saying what each is', async () => {
    const { element, box } = await search('payroll', [PAYROLL_SYSTEM, FEED, PAYROLL_DB, ALIAS_HOST]);

    expect(box.getAttribute('aria-expanded')).toBe('true');
    expect(words(element.querySelector('.results__strip'))).toBe('4 matches for “payroll” ↑ ↓ to move · Enter to choose · Esc to close');
    expect([...element.querySelectorAll('.ogroup__k')].map((k) => words(k))).toEqual(['Systems 1', 'Components and databases 2', 'Host names 1']);
    expect([...element.querySelectorAll('.opt')].map((option) => words(option))).toEqual([
      'A Riverton Pay Also known as Payroll platform System',
      'IFC Payroll export feed · Harbor HR Sends the payroll file to the bank. Interface',
      'DB Payroll database · SQLCLUS01 Pay runs. Database Depends on',
      'payroll -db.corp.riverton.example DNS alias of SQLCLUS01 (SQLCLUS01)',
    ]);
    expect([...element.querySelectorAll('.opt mark')].map((m) => m.textContent)).toEqual(['Payroll', 'Payroll', 'Payroll', 'payroll']);
    expect(element.querySelectorAll('.opt')[2]!.getAttribute('aria-label')).toBe('Payroll database, Database in SQLCLUS01. Already linked: Depends on');
    expect(words(element.querySelector('[aria-live]'))).toBe('4 matches: 1 system, 2 components or databases, 1 host name. Use the up and down arrows to move through them.');
  });

  it('leaves the record itself out, whether found by name or by a host name', async () => {
    const harborHost = lookupItem({ recordId: HARBOR.toUpperCase(), name: 'Harbor HR', match: 'host', host: { name: 'hrapp-p01.corp.riverton.example', fieldKey: 'environments', fieldLabel: 'Environments', source: 'server', serverHost: null } });
    const { element } = await search('payroll', [HARBOR_ALIAS, FEED, harborHost]);

    expect([...element.querySelectorAll('.opt')].map((option) => words(option))).toEqual(['IFC Payroll export feed · Harbor HR Sends the payroll file to the bank. Interface']);
    expect(words(element.querySelector('[aria-live]'))).toBe('1 match: 1 component or database. Use the up and down arrows to move through them.');
  });

  it('moves with the arrows, round from the last result to the first, and chooses with Enter', async () => {
    const { fixture, element, box } = await search('payroll', [FEED, PAYROLL_DB]);

    press(box, 'ArrowDown');
    await fixture.whenStable();
    expect(box.getAttribute('aria-activedescendant')).toBe(element.querySelectorAll('.opt')[0]!.id);
    press(box, 'ArrowDown');
    press(box, 'ArrowDown');
    await fixture.whenStable();
    expect(box.getAttribute('aria-activedescendant')).toBe(element.querySelectorAll('.opt')[0]!.id);
    press(box, 'ArrowUp');
    await fixture.whenStable();
    expect(box.getAttribute('aria-activedescendant')).toBe(element.querySelectorAll('.opt')[1]!.id);

    press(box, 'Enter');
    await fixture.whenStable();
    expect(fixture.componentInstance.chosen()).toBe(PAYROLL_DB);
    expect(element.querySelector('.results')).toBeNull();
    expect(words(element.querySelector('[aria-live]'))).toBe('Chosen: SQLCLUS01 › Payroll database.');
  });

  it('chooses with a click', async () => {
    const { fixture, element } = await search('payroll', [FEED, PAYROLL_DB]);

    element.querySelectorAll<HTMLElement>('.opt')[1]!.click();
    expect(fixture.componentInstance.chosen()).toBe(PAYROLL_DB);
  });

  it('says what it looks for when nothing matches', async () => {
    const { element, box } = await search('pyroll', []);

    expect(box.getAttribute('aria-expanded')).toBe('false');
    expect(words(element.querySelector('.results__empty strong'))).toBe('Nothing matches “pyroll”');
    expect(words(element.querySelector('[aria-live]'))).toBe('No matches for pyroll.');
  });

  it('asks for two characters before it searches, and Escape closes the results, then clears the box', async () => {
    const { fixture, element, box } = await search('payroll', [FEED]);

    press(box, 'Escape');
    await fixture.whenStable();
    expect(element.querySelector('.results')).toBeNull();
    press(box, 'Escape');
    await fixture.whenStable();
    expect(box.value).toBe('');

    box.value = 'p';
    box.dispatchEvent(new Event('input'));
    await fixture.whenStable();
    expect(words(element.querySelector('.picker__hint'))).toBe('Type at least 2 characters.');
    expect(element.querySelector('.picker__hint')?.classList).toContain('is-warn');
    http.expectNone('/api/v1/records/lookup');
  });

  it('says when the search fails, and tries again', async () => {
    const fixture = TestBed.createComponent(Host);
    await fixture.whenStable();
    const element = fixture.nativeElement as HTMLElement;
    const box = element.querySelector<HTMLInputElement>('input')!;
    box.value = 'harbor';
    box.dispatchEvent(new Event('input'));
    (await vi.waitFor(() => http.expectOne((r) => r.url === '/api/v1/records/lookup'))).flush({ title: 'Boom' }, { status: 500, statusText: 'Server error' });
    await fixture.whenStable();

    expect(words(element.querySelector('.results__empty[role="alert"]'))).toContain('The search didn’t work The server had a problem (error 500).');
    element.querySelector<HTMLButtonElement>('.results__empty .linkbtn')!.click();
    (await vi.waitFor(() => http.expectOne((r) => r.url === '/api/v1/records/lookup'))).flush([FEED]);
    await fixture.whenStable();
    expect(element.querySelectorAll('.opt')).toHaveLength(1);
  });

  it('drops the answer to a search the person has typed past', async () => {
    const fixture = TestBed.createComponent(Host);
    await fixture.whenStable();
    const element = fixture.nativeElement as HTMLElement;
    const box = element.querySelector<HTMLInputElement>('input')!;
    box.value = 'pay';
    box.dispatchEvent(new Event('input'));
    const first = await vi.waitFor(() => http.expectOne((r) => r.params.get('q') === 'pay'));
    box.value = 'payroll';
    box.dispatchEvent(new Event('input'));
    const second = await vi.waitFor(() => http.expectOne((r) => r.params.get('q') === 'payroll'));

    second.flush([FEED]);
    first.flush([FEED, PAYROLL_DB]);
    await fixture.whenStable();

    expect(element.querySelectorAll('.opt')).toHaveLength(1);
  });
});

describe('the picker’s words', () => {
  it('marks where the text matched, and a host only from its start', () => {
    expect(marked('Payroll export feed', 'EXPORT')).toEqual({ before: 'Payroll ', mark: 'export', after: ' feed' });
    expect(marked('hrsql-p01', 'sql', true)).toEqual({ before: 'hrsql-p01', mark: '', after: '' });
  });

  it('says where a host name sits', () => {
    const server = lookupItem({ recordId: 'feed', name: 'Payroll export feed', kind: 'component', systemName: 'Harbor HR', match: 'host', host: { name: 'hrsql-p01.corp.riverton.example', fieldKey: 'environments', fieldLabel: 'Servers', source: 'server', serverHost: null } });
    const nodeAlias = lookupItem({ recordId: 'sql', name: 'SQLCLUS01', match: 'host', host: { name: 'hrsql-p02.corp.riverton.example', fieldKey: 'environments', fieldLabel: 'Servers', source: 'serverAlias', serverHost: 'sqlclus01-n1.corp.riverton.example' } });
    const generic = lookupItem({ recordId: 'sql', name: 'SQLCLUS01', match: 'host', host: { name: 'sqlclus01.corp.riverton.example', fieldKey: 'genericHostName', fieldLabel: 'Generic host name', source: 'field', serverHost: null } });

    expect([server, nodeAlias, generic, ALIAS_HOST].map(hostPlace)).toEqual([
      { before: 'Server in Harbor HR › ', strong: 'Payroll export feed' },
      { before: 'DNS alias of sqlclus01-n1, a server in ', strong: 'SQLCLUS01' },
      { before: 'Generic host name of ', strong: 'SQLCLUS01' },
      { before: 'DNS alias of ', strong: 'SQLCLUS01' },
    ]);
  });

  it('leaves out empty groups', () => {
    expect(lookupGroups([ALIAS_HOST]).map((g) => g.key)).toEqual(['hosts']);
  });
});
