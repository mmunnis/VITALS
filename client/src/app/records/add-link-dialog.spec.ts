import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Component, signal, viewChild } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import type { LookupValue, RecordLink, RecordLookupItem } from '../api/types';
import { LookupsService } from '../shared/lookups.service';
import { TemplatesService } from '../shared/templates.service';
import { lookupItem, supportDialogs, words } from '../testing';
import { AddLinkDialog, foundBy } from './add-link-dialog';
import { RemoveLinkDialog } from './remove-link-dialog';
import { HARBOR_ID, HARBOR_LINKS, harbor, link } from './testing';

const type = (code: string, label: string, inverseLabel: string): LookupValue => ({ code, label, inverseLabel, sortOrder: 10, isActive: true, reviewCycleDays: null });
const LINK_TYPES = [type('depends-on', 'Depends on', 'Required by'), type('integrates-with', 'Integrates with', 'Integrated with'), type('replaced-by', 'Replaced by', 'Replaces')];

const PAYROLL_DB = lookupItem({ recordId: 'paydb', name: 'Payroll database', kind: 'component', systemId: 'sql', systemName: 'SQLCLUS01', templateId: '5eed0000-0000-7000-8000-000000000007', templateName: 'Database', typeCode: 'Infrastructure', shortDescription: 'Pay runs, pay history and deductions for Harbor HR.' });
const ERP = lookupItem({ recordId: 'erp', name: 'Riverton ERP', classCode: 'C' });

@Component({
  selector: 'app-host',
  imports: [AddLinkDialog, RemoveLinkDialog],
  template: `
    <app-add-link-dialog [record]="record" [links]="links()" (added)="added.set($event)" />
    <app-remove-link-dialog [record]="record" (removed)="removed.set($event)" />
  `,
})
class Host {
  readonly record = harbor();
  readonly links = signal<readonly RecordLink[]>(HARBOR_LINKS);
  readonly added = signal<RecordLink | null>(null);
  readonly removed = signal<RecordLink | null>(null);
  readonly add = viewChild.required(AddLinkDialog);
  readonly remove = viewChild.required(RemoveLinkDialog);
}

describe('Add link', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    supportDialogs();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: LookupsService, useValue: { values: () => LINK_TYPES, find: (_c: string, code: string) => LINK_TYPES.find((t) => t.code === code) } },
        { provide: TemplatesService, useValue: { find: () => undefined } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  async function open() {
    const fixture = TestBed.createComponent(Host);
    await fixture.whenStable();
    fixture.componentInstance.add().open();
    await fixture.whenStable();
    return { fixture, dialog: (fixture.nativeElement as HTMLElement).querySelector<HTMLElement>('app-add-link-dialog dialog')! };
  }

  async function pick(fixture: { whenStable(): Promise<unknown> }, dialog: HTMLElement, q: string, answer: RecordLookupItem[], index = 0): Promise<void> {
    const box = dialog.querySelector<HTMLInputElement>('input[role="combobox"]')!;
    box.value = q;
    box.dispatchEvent(new Event('input'));
    (await vi.waitFor(() => http.expectOne((r) => r.url === '/api/v1/records/lookup' && r.params.get('q') === q))).flush(answer);
    await fixture.whenStable();
    dialog.querySelectorAll<HTMLElement>('.opt')[index]!.click();
    await fixture.whenStable();
  }

  it('offers each link type with what the other record will say, and reads the link both ways', async () => {
    const { dialog } = await open();

    expect(words(dialog.querySelector('#link-lede'))).toBe('From Harbor HR to another system, component or database. The link shows on both records.');
    expect([...dialog.querySelectorAll('.ltype')].map((t) => words(t))).toEqual(['Depends on Other side: Required by', 'Integrates with Other side: Integrated with', 'Replaced by Other side: Replaces']);
    expect(dialog.querySelector<HTMLInputElement>('.ltype input')!.checked).toBe(true);
    expect([...dialog.querySelectorAll('.ways li')].map((li) => words(li))).toEqual(['On Harbor HR Depends on The record you choose', 'On that record Required by A Harbor HR']);
    expect(document.activeElement).toBe(dialog.querySelector('input[role="combobox"]'));
    expect(words(dialog.querySelector('.modal__foot .help'))).toBe('Saved on its own. Your other changes aren’t affected.');
  });

  it('shows the record chosen, and adds the link with its type and note', async () => {
    const { fixture, dialog } = await open();
    await pick(fixture, dialog, 'payroll', [PAYROLL_DB]);

    expect(words(dialog.querySelector('.target'))).toBe('DB Payroll database Database in SQLCLUS01 · Pay runs, pay history and deductions for Harbor HR. Change the record to link to');
    expect([...dialog.querySelectorAll('.ways li')].map((li) => words(li))).toEqual(['On Harbor HR Depends on DB Payroll database · SQLCLUS01', 'On Payroll database Required by A Harbor HR']);
    const note = dialog.querySelector<HTMLTextAreaElement>('#link-note')!;
    note.value = ' Pay runs live here. ';
    note.dispatchEvent(new Event('input'));

    dialog.querySelector<HTMLButtonElement>('[type="submit"]')!.click();
    const post = http.expectOne({ method: 'POST', url: `/api/v1/records/${HARBOR_ID}/links` });
    expect(post.request.body).toEqual({ toRecordId: 'paydb', linkTypeCode: 'depends-on', note: 'Pay runs live here.' });
    const added = link({ id: 'l9', otherRecordId: 'paydb', otherRecordName: 'Payroll database', otherRecordKind: 'component' });
    post.flush(added);
    await fixture.whenStable();

    expect(fixture.componentInstance.added()).toEqual(added);
    expect(dialog.hasAttribute('open')).toBe(false);
  });

  it('goes back to the picker from the chosen record', async () => {
    const { fixture, dialog } = await open();
    await pick(fixture, dialog, 'payroll', [PAYROLL_DB]);

    dialog.querySelector<HTMLButtonElement>('.target .btn')!.click();
    await fixture.whenStable();

    const box = dialog.querySelector<HTMLInputElement>('input[role="combobox"]')!;
    expect(box.value).toBe('Payroll database');
    (await vi.waitFor(() => http.expectOne((r) => r.url === '/api/v1/records/lookup'))).flush([PAYROLL_DB]);
  });

  it('asks for the record first, and refuses the same link twice before sending it', async () => {
    const { fixture, dialog } = await open();
    dialog.querySelector<HTMLButtonElement>('[type="submit"]')!.click();
    await fixture.whenStable();
    expect(words(dialog.querySelector('#pick-err'))).toBe('Choose the record to link to.');

    await pick(fixture, dialog, 'erp', [ERP]);
    dialog.querySelector<HTMLButtonElement>('[type="submit"]')!.click();
    await fixture.whenStable();

    expect(words(dialog.querySelector('#pick-err'))).toBe('Harbor HR is already linked to Riverton ERP as “Depends on”. Choose another record or another link type.');
    http.expectNone({ method: 'POST' });
  });

  it('tags records already linked in the picker', async () => {
    const { fixture, dialog } = await open();
    const box = dialog.querySelector<HTMLInputElement>('input[role="combobox"]')!;
    box.value = 'erp';
    box.dispatchEvent(new Event('input'));
    (await vi.waitFor(() => http.expectOne((r) => r.url === '/api/v1/records/lookup'))).flush([ERP]);
    await fixture.whenStable();

    expect(words(dialog.querySelector('.opt .opt__end'))).toBe('System Linked · Depends on');
  });

  it('says why the API refused the link and keeps the dialog open', async () => {
    const { fixture, dialog } = await open();
    await pick(fixture, dialog, 'payroll', [PAYROLL_DB]);

    dialog.querySelector<HTMLButtonElement>('[type="submit"]')!.click();
    http.expectOne({ method: 'POST' }).flush({ title: 'Both records are archived. Restore one of them before changing their links.' }, { status: 409, statusText: 'Conflict' });
    await fixture.whenStable();

    expect(words(dialog.querySelector('.dlg-err'))).toBe('Both records are archived. Restore one of them before changing their links.');
    expect(dialog.hasAttribute('open')).toBe(true);
  });

  it('says how a host name found the record', () => {
    expect(foundBy(lookupItem({ recordId: 'sql', name: 'SQLCLUS01', match: 'host', host: { name: 'hrsql-p02.corp.riverton.example', fieldKey: 'environments', fieldLabel: 'Servers', source: 'serverAlias', serverHost: 'sqlclus01-n1.corp.riverton.example' } }))).toBe(
      'a DNS alias of sqlclus01-n1 in SQLCLUS01. Links go to records, so this links to SQLCLUS01.',
    );
    expect(foundBy(lookupItem({ recordId: 'sql', name: 'SQLCLUS01', match: 'host', host: { name: 'sqlclus01.corp.riverton.example', fieldKey: 'genericHostName', fieldLabel: 'Generic host name', source: 'field', serverHost: null } }))).toBe(
      'the generic host name of SQLCLUS01. Links go to records, so this links to SQLCLUS01.',
    );
    expect(foundBy(ERP)).toBeNull();
  });
});

describe('Remove link', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    supportDialogs();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: LookupsService, useValue: { values: () => LINK_TYPES, find: (_c: string, code: string) => LINK_TYPES.find((t) => t.code === code) } },
        { provide: TemplatesService, useValue: { find: () => undefined } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('reads the link both ways, asks first, and removes it', async () => {
    const fixture = TestBed.createComponent(Host);
    await fixture.whenStable();
    fixture.componentInstance.remove().open(HARBOR_LINKS[0]!);
    await fixture.whenStable();
    const dialog = (fixture.nativeElement as HTMLElement).querySelector<HTMLElement>('app-remove-link-dialog dialog')!;

    expect([...dialog.querySelectorAll('.ways li')].map((li) => words(li))).toEqual(['On Harbor HR Depends on C Riverton ERP', 'On Riverton ERP Required by A Harbor HR']);
    expect(words(dialog.querySelector('#rm-lede'))).toBe('Both records stop showing it, and its note goes with it. Nothing else on either record changes. You can add it again later.');
    expect(document.activeElement?.textContent?.trim()).toBe('Cancel');

    dialog.querySelector<HTMLButtonElement>('[type="submit"]')!.click();
    http.expectOne({ method: 'DELETE', url: '/api/v1/links/l1' }).flush(null, { status: 204, statusText: 'No Content' });
    await fixture.whenStable();

    expect(fixture.componentInstance.removed()).toBe(HARBOR_LINKS[0]);
    expect(dialog.hasAttribute('open')).toBe(false);
  });

  it('reads an incoming link from the other side', async () => {
    const fixture = TestBed.createComponent(Host);
    await fixture.whenStable();
    fixture.componentInstance.remove().open(HARBOR_LINKS[1]!);
    await fixture.whenStable();
    const dialog = (fixture.nativeElement as HTMLElement).querySelector<HTMLElement>('app-remove-link-dialog dialog')!;

    expect([...dialog.querySelectorAll('.ways li')].map((li) => words(li))).toEqual(['On Harbor HR Replaces C PeopleTrack', 'On PeopleTrack Replaced by A Harbor HR']);
  });

  it('treats a link someone else removed first as removed', async () => {
    const fixture = TestBed.createComponent(Host);
    await fixture.whenStable();
    fixture.componentInstance.remove().open(HARBOR_LINKS[0]!);
    await fixture.whenStable();

    (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('app-remove-link-dialog [type="submit"]')!.click();
    http.expectOne({ method: 'DELETE' }).flush({ title: 'This link does not exist.' }, { status: 404, statusText: 'Not Found' });
    await fixture.whenStable();

    expect(fixture.componentInstance.removed()).toBe(HARBOR_LINKS[0]);
  });
});
