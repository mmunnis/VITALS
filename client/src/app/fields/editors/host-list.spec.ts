import { TestBed } from '@angular/core/testing';
import { LookupsService } from '../../shared/lookups.service';
import { words } from '../../testing';
import { provideFieldTypes } from '../field-types';
import { part, placeErrors, renderEditor, typeInto } from './testing';

describe('the host-name chips', () => {
  beforeEach(() =>
    TestBed.configureTestingModule({
      providers: [provideFieldTypes(), { provide: LookupsService, useValue: { values: () => [], label: (_c: string, code: string) => code } }],
    }),
  );

  const aliases = () => renderEditor('list', ['sqlprod.corp.riverton.example'], { settings: { itemType: 'hostName' }, label: 'DNS aliases', help: 'Names that point at the cluster.' });

  function enter(input: HTMLInputElement, text: string, key = 'Enter'): void {
    typeInto(input, text);
    input.dispatchEvent(new KeyboardEvent('keydown', { key }));
  }

  it('shows a list of host names as chips in one labelled box', async () => {
    const editor = await aliases();
    const input = editor.element.querySelector<HTMLInputElement>('.hosts input')!;

    expect([...editor.element.querySelectorAll('.hchip__v')].map((chip) => chip.textContent)).toEqual(['sqlprod.corp.riverton.example']);
    expect(editor.element.querySelector(`label[for="${input.id}"]`)?.textContent?.trim()).toBe('DNS aliases');
    expect(input.getAttribute('aria-describedby')).toMatch(/-help$/);
    expect(input.placeholder).toBe('Add a host name, then Enter');
  });

  it('adds what is typed on Enter or a comma, several pasted names at once, and nothing twice', async () => {
    const editor = await aliases();
    const input = editor.element.querySelector<HTMLInputElement>('.hosts input')!;

    enter(input, 'payroll-db.corp.riverton.example');
    enter(input, 'SQLPROD.corp.riverton.example', ',');
    const paste = new Event('paste', { cancelable: true }) as ClipboardEvent;
    Object.defineProperty(paste, 'clipboardData', { value: { getData: () => 'grants-db.corp.riverton.example, permits-db.corp.riverton.example' } });
    input.dispatchEvent(paste);
    await editor.settle();

    expect(editor.value()).toEqual(['sqlprod.corp.riverton.example', 'payroll-db.corp.riverton.example', 'grants-db.corp.riverton.example', 'permits-db.corp.riverton.example']);
    expect(input.value).toBe('');
  });

  it('leaves Enter to an input method that is still composing a name', async () => {
    const editor = await aliases();
    const input = editor.element.querySelector<HTMLInputElement>('.hosts input')!;
    typeInto(input, 'payroll-db');
    input.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', isComposing: true }));
    await editor.settle();

    expect(editor.value()).toEqual(['sqlprod.corp.riverton.example']);
    expect(input.value).toBe('payroll-db');
  });

  it('takes a chip away with its cross, or the last one with Backspace in the empty box', async () => {
    const editor = await aliases();
    const input = editor.element.querySelector<HTMLInputElement>('.hosts input')!;
    enter(input, 'payroll-db.corp.riverton.example');
    await editor.settle();

    editor.element.querySelector<HTMLButtonElement>('[aria-label="Remove sqlprod.corp.riverton.example"]')!.click();
    await editor.settle();
    expect(editor.value()).toEqual(['payroll-db.corp.riverton.example']);

    input.dispatchEvent(new KeyboardEvent('keydown', { key: 'Backspace' }));
    await editor.settle();
    expect(editor.value()).toEqual([]);
  });

  it('marks the chip a message is about and says the message under the box', async () => {
    const editor = await aliases();
    await placeErrors(editor.form, [{ node: part(editor.control, '0'), message: 'sqlprod is not a valid host name.' }]);
    await editor.settle();

    expect(editor.element.querySelector('.hchip')?.classList).toContain('is-invalid');
    expect(words(editor.element.querySelector('.ferror'))).toBe('sqlprod is not a valid host name.');
    expect(editor.element.querySelector('.hosts input')?.getAttribute('aria-invalid')).toBe('true');
  });
});
