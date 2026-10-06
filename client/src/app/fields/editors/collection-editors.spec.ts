import { TestBed } from '@angular/core/testing';
import type { LookupValue } from '../../api/types';
import { CLOCK } from '../../shared/dates';
import { LookupsService } from '../../shared/lookups.service';
import { words } from '../../testing';
import { EditContext } from '../edit-context';
import { provideFieldTypes } from '../field-types';
import { TestEditContext, part, placeErrors, renderEditor, typeInto } from './testing';

const environments: LookupValue[] = [{ code: 'Production', label: 'Production', sortOrder: 10, isActive: true, reviewCycleDays: null, inverseLabel: null }];
const plain = (value: unknown) => JSON.parse(JSON.stringify(value)) as unknown;

describe('lists and tables', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideFieldTypes(),
        { provide: EditContext, useClass: TestEditContext },
        { provide: CLOCK, useValue: () => new Date('2026-10-03T12:00:00Z') },
        { provide: LookupsService, useValue: { values: () => environments, label: (_c: string, code: string) => code } },
      ],
    });
  });

  it('edits a list of links one row each, named for their place', async () => {
    const editor = await renderEditor(
      'list',
      [
        { id: 'r-1', url: 'https://git.riverton.example/hr/harbor-sync', label: 'harbor-sync' },
        { id: 'r-2', url: 'https://git.riverton.example/hr/payroll-export' },
      ],
      { label: 'Repositories', settings: { itemType: 'url' }, help: 'Where the code lives.' },
    );
    const rows = [...editor.element.querySelectorAll('li.lrow')];

    expect(words(editor.element.querySelector('legend'))).toBe('Repositories');
    expect(rows).toHaveLength(2);
    expect(rows[1]!.querySelector('input.mono')!.getAttribute('aria-label')).toBe('Repositories, item 2, Address');
    expect(words(editor.element.querySelector('.help'))).toBe('Where the code lives.');

    typeInto(rows[1]!.querySelector<HTMLInputElement>('input:not(.mono)')!, 'payroll-export');
    expect(plain(editor.value())).toEqual([
      { id: 'r-1', url: 'https://git.riverton.example/hr/harbor-sync', label: 'harbor-sync' },
      { id: 'r-2', url: 'https://git.riverton.example/hr/payroll-export', label: 'payroll-export' },
    ]);
  });

  it('adds, moves and removes a list’s items', async () => {
    const editor = await renderEditor('list', ['10.20.4.11'], { label: 'Allowed addresses', settings: { itemType: 'ipAddress' } });

    [...editor.element.querySelectorAll<HTMLButtonElement>('button')].find((b) => words(b) === 'Add IP address')!.click();
    await editor.settle();
    await vi.waitFor(() => expect(document.activeElement?.getAttribute('aria-label')).toBe('Allowed addresses, item 2'));
    typeInto(document.activeElement as HTMLInputElement, '10.20.4.12');

    editor.element.querySelector<HTMLButtonElement>('[aria-label="Move item 2 up"]')!.click();
    await editor.settle();
    expect(editor.value()).toEqual(['10.20.4.12', '10.20.4.11']);

    editor.element.querySelector<HTMLButtonElement>('[aria-label="Remove item 1"]')!.click();
    await editor.settle();
    expect(editor.value()).toEqual(['10.20.4.11']);
  });

  it('hands a list of servers to the server editor whole', async () => {
    const editor = await renderEditor('list', [{ id: 's-1', host: 'hrapp-p01', environment: 'Production' }], {
      label: 'Servers',
      settings: { itemType: 'server' },
      alone: true,
    });

    expect(editor.element.querySelector('app-server-editor table.etable')).not.toBeNull();
    expect(editor.element.querySelector<HTMLInputElement>('input[id$="-host"]')!.value).toBe('hrapp-p01');
  });

  it('keeps a list whose item type it doesn’t know as it is', async () => {
    const editor = await renderEditor('list', [{ beams: 3 }], { label: 'Projectors', settings: { itemType: 'hologram' } });

    expect(editor.element.querySelector('pre')?.textContent).toContain('"beams": 3');
    expect(editor.element.querySelector('input')).toBeNull();
  });

  const columns = [
    { key: 'port', label: 'Port', type: 'number' },
    { key: 'host', label: 'Host', type: 'hostName' },
    { key: 'open', label: 'Open', type: 'checkbox' },
  ];

  it('edits a table’s cells by their columns’ types', async () => {
    const editor = await renderEditor('table', [{ id: 't-1', port: 443, host: 'harbor.riverton.example', open: true }], { label: 'Ports', settings: { columns } });
    const row = editor.element.querySelector('tbody tr')!;

    expect([...editor.element.querySelectorAll('thead th')].map((th) => words(th))).toEqual(['Port', 'Host', 'Open', 'Order and remove']);
    expect(row.querySelector<HTMLInputElement>('input[type=number]')!.value).toBe('443');
    expect(row.querySelector<HTMLInputElement>('input[type=checkbox]')!.checked).toBe(true);
    expect(row.querySelector('input.mono')!.getAttribute('aria-label')).toBe('Host, row 1');

    typeInto(row.querySelector<HTMLInputElement>('input[type=number]')!, '8443');
    expect(plain(editor.value())).toEqual([{ id: 't-1', port: 8443, host: 'harbor.riverton.example', open: true }]);
  });

  it('adds a row with an id and every cell, and shows a cell’s message in it', async () => {
    const editor = await renderEditor('table', [], { label: 'Ports', settings: { columns } });
    expect(words(editor.element.querySelector('.emptybox'))).toBe('No rows yet. Add row');

    editor.element.querySelector<HTMLButtonElement>('.emptybox button')!.click();
    await editor.settle();
    expect(plain(editor.value())).toEqual([{ id: expect.stringMatching(/^[0-9a-f-]{36}$/), port: null, host: '', open: null }]);

    await placeErrors(editor.form, [{ node: part(part(editor.control, '0'), 'host'), message: 'harbor_x is not a valid host name.' }]);
    await editor.settle();
    expect(words(editor.element.querySelector('tbody .ferror'))).toBe('harbor_x is not a valid host name.');
  });

  it('keeps a table with a column it doesn’t know as it is', async () => {
    const editor = await renderEditor('table', [{ id: 't-1', x: 1 }], { label: 'Odd', settings: { columns: [{ key: 'x', label: 'X', type: 'hologram' }] } });

    expect(editor.element.querySelector('pre')).not.toBeNull();
    expect(editor.element.querySelector('table')).toBeNull();
  });
});
