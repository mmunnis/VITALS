import { TestBed } from '@angular/core/testing';
import { words } from '../../testing';
import { EditContext } from '../edit-context';
import { provideFieldTypes } from '../field-types';
import { TestEditContext, part, placeErrors, renderEditor, typeInto } from './testing';

describe('the plain editors', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideFieldTypes(), { provide: EditContext, useClass: TestEditContext }] });
  });

  it('edits text with its label, marks and help, and writes what is typed into the draft', async () => {
    const editor = await renderEditor('text', 'Northwind', {
      label: 'Vendor name',
      help: 'The company, as on the contract.',
      marks: { required: true, local: false, edited: true, todo: false },
    });
    const input = editor.element.querySelector<HTMLInputElement>('input')!;

    expect(words(editor.element.querySelector('label'))).toBe('Vendor name * (required) Edited');
    expect(editor.element.querySelector('label')!.getAttribute('for')).toBe(input.id);
    expect(input.value).toBe('Northwind');
    expect(input.getAttribute('aria-describedby')).toBe(`${input.id}-help`);

    typeInto(input, 'Northwind Cloud Systems');
    expect(editor.value()).toBe('Northwind Cloud Systems');
  });

  it('counts characters against a limit, and uses a text area for multiline text', async () => {
    const limited = await renderEditor('text', 'abc', { settings: { maxLength: 5 } });
    expect(words(limited.element.querySelector('.counter'))).toBe('3 / 5');
    typeInto(limited.element.querySelector('input')!, 'abcdefg');
    await limited.settle();
    expect(limited.element.querySelector('.counter')!.classList).toContain('is-over');

    const notes = await renderEditor('text', 'Line one\nLine two', { settings: { multiline: true } });
    expect(notes.element.querySelector('textarea')!.value).toBe('Line one\nLine two');
  });

  it('shows the API’s message on the input it is about', async () => {
    const editor = await renderEditor('hostName', 'hrapp_i01');
    await placeErrors(editor.form, [{ node: editor.control, message: 'hrapp_i01 is not a valid host name.' }]);
    await editor.settle();
    const input = editor.element.querySelector('input')!;

    expect(input.classList).toContain('mono');
    expect(input.getAttribute('aria-invalid')).toBe('true');
    expect(words(editor.element.querySelector(`#${input.getAttribute('aria-describedby')}`))).toBe('hrapp_i01 is not a valid host name.');

    typeInto(input, 'hrapp-i01');
    await editor.settle();
    expect(input.getAttribute('aria-invalid')).toBeNull();
    expect(editor.element.querySelector('.ferror')).toBeNull();
  });

  it('shows the input alone, named for its place, inside a list or a table', async () => {
    const editor = await renderEditor('ipAddress', '10.20.4.11', { ariaLabel: 'IP address, row 2' });

    expect(editor.element.querySelector('label')).toBeNull();
    expect(editor.element.querySelector('input')!.getAttribute('aria-label')).toBe('IP address, row 2');
  });

  it('edits a number', async () => {
    const editor = await renderEditor('number', 2100, { label: 'License count', settings: { min: 0 } });
    const input = editor.element.querySelector<HTMLInputElement>('input')!;

    expect(input.type).toBe('number');
    typeInto(input, '2150');
    expect(editor.value()).toBe(2150);
    typeInto(input, '');
    expect(editor.value()).toBeNull();
  });

  it('edits a date with the browser’s date input', async () => {
    const editor = await renderEditor('date', '2027-06-30', { label: 'Renewal date' });
    const input = editor.element.querySelector<HTMLInputElement>('input')!;

    expect(input.type).toBe('date');
    expect(input.value).toBe('2027-06-30');
    typeInto(input, '2028-06-30');
    expect(editor.value()).toBe('2028-06-30');
  });

  it('leaves a yes-or-no value unset until it is ticked or cleared', async () => {
    const editor = await renderEditor('checkbox', null, { label: 'Has a test system' });
    const box = editor.element.querySelector<HTMLInputElement>('input[type=checkbox]')!;

    expect(editor.value()).toBeNull();
    expect(box.checked).toBe(false);
    expect(box.getAttribute('aria-labelledby')).toBe(`${box.id}-label`);
    expect(words(editor.element.querySelector(`#${box.id}-label`))).toBe('Has a test system');

    box.click();
    expect(editor.value()).toBe(true);
    box.click();
    expect(editor.value()).toBe(false);
  });

  it('edits a link’s text and address, each with its own messages', async () => {
    const editor = await renderEditor('url', { id: 'u-1', url: 'support.northwind', label: 'Northwind support portal' }, { label: 'Support portal' });
    await placeErrors(editor.form, [{ node: part(editor.control, 'url'), message: 'Enter a full address starting with http:// or https://.' }]);
    await editor.settle();

    expect(words(editor.element.querySelector('legend'))).toBe('Support portal');
    const [labelInput, address] = [...editor.element.querySelectorAll<HTMLInputElement>('input')];
    expect(words(editor.element.querySelector(`label[for="${labelInput!.id}"]`))).toBe('Link text');
    expect(words(editor.element.querySelector(`label[for="${address!.id}"]`))).toBe('Address');
    expect(address!.getAttribute('aria-invalid')).toBe('true');
    expect(labelInput!.getAttribute('aria-invalid')).toBeNull();

    typeInto(address!, 'https://support.northwind.example');
    expect(editor.value()).toEqual({ id: 'u-1', url: 'https://support.northwind.example', label: 'Northwind support portal' });
  });

  it('edits an external reference’s ID, name and address, and keeps its source', async () => {
    const editor = await renderEditor('externalReference', { id: 'x-1', source: 'ServiceNow CI', externalId: 'CI0004127', name: 'Harbor HR Production' }, {
      label: 'ServiceNow CI',
      settings: { source: 'ServiceNow CI' },
    });
    const inputs = [...editor.element.querySelectorAll<HTMLInputElement>('input')];

    expect(inputs.map((input) => words(editor.element.querySelector(`label[for="${input.id}"]`)))).toEqual(['ID', 'Name', 'Address']);
    expect(inputs.map((input) => input.value)).toEqual(['CI0004127', 'Harbor HR Production', '']);
    typeInto(inputs[0]!, 'CI0004128');
    expect(editor.value()).toMatchObject({ id: 'x-1', source: 'ServiceNow CI', externalId: 'CI0004128' });
  });
});
