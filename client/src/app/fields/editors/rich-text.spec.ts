import { TestBed } from '@angular/core/testing';
import type { Editor } from '@tiptap/core';
import { words } from '../../testing';
import { EditContext } from '../edit-context';
import { provideFieldTypes } from '../field-types';
import { TestEditContext, placeErrors, renderEditor } from './testing';

/** The Tiptap editor behind the editable area (Tiptap keeps it on the element). */
function tiptap(element: HTMLElement): Editor {
  return (element.querySelector('.ProseMirror') as unknown as { editor: Editor }).editor;
}

describe('the rich-text editor', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideFieldTypes(), { provide: EditContext, useClass: TestEditContext }] });
  });

  it('shows the value in an editable area named by the field’s label, with the sample’s toolbar', async () => {
    const editor = await renderEditor('richText', '<p>Northwind hosts the application.</p><ul><li><p>Payroll export</p></li></ul>', {
      label: 'Long description',
      help: 'What the system does.',
    });
    const area = editor.element.querySelector<HTMLElement>('.rtx__area')!;

    expect(area.getAttribute('contenteditable')).toBe('true');
    expect(area.getAttribute('role')).toBe('textbox');
    expect(words(editor.element.querySelector(`#${area.getAttribute('aria-labelledby')}`))).toBe('Long description');
    expect(words(editor.element.querySelector(`#${area.getAttribute('aria-describedby')}`))).toBe('What the system does.');
    expect(words(area)).toBe('Northwind hosts the application. Payroll export');
    expect([...editor.element.querySelectorAll('.rtx__btn')].map((b) => b.getAttribute('aria-label'))).toEqual(['Bold', 'Italic', 'Bulleted list', 'Numbered list', 'Add link', 'Code']);
    expect([...editor.element.querySelectorAll('.rtx__btn')].map((b) => b.getAttribute('tabindex'))).toEqual(['0', '-1', '-1', '-1', '-1', '-1']);
    expect(editor.element.ownerDocument.querySelector('style[data-tiptap-style]')).toBeNull();
  });

  it('writes what is typed into the draft, and an empty text as nothing', async () => {
    const editor = await renderEditor('richText', '');
    tiptap(editor.element).commands.setContent('<p>Clock drift on the badge readers.</p>', { emitUpdate: true });
    expect(editor.value()).toBe('<p>Clock drift on the badge readers.</p>');

    tiptap(editor.element).commands.clearContent(true);
    expect(editor.value()).toBe('');
  });

  it('keeps to the server’s sanitized subset whatever is pasted', async () => {
    const editor = await renderEditor('richText', '');
    tiptap(editor.element).commands.setContent(
      '<h1 style="color:red">Title</h1><h3>Steps</h3><p>Go <a href="javascript:alert(1)">here</a> or <a href="https://status.northwind.example" target="_blank">status</a>.' +
        '<s>old</s><u>under</u></p><img src="https://elsewhere.example/x.png"><img src="attachment:0199b1a0-0000-7000-8000-00000000d1a6" alt="Diagram">' +
        '<table><tr><th>Port</th></tr><tr><td>443</td></tr></table><pre><code>dig harbor</code></pre><blockquote><p>Quote</p></blockquote>',
      { emitUpdate: true },
    );
    const html = editor.value() as string;

    expect(html).toContain('<p>Title</p><h3>Steps</h3>');
    expect(html).toContain('Go here or <a href="https://status.northwind.example">status</a>.oldunder</p>');
    expect(html).not.toContain('elsewhere.example');
    expect(html).toContain('<img src="attachment:0199b1a0-0000-7000-8000-00000000d1a6" alt="Diagram">');
    expect(html).toContain('<table><tbody><tr><th><p>Port</p></th></tr><tr><td><p>443</p></td></tr></tbody></table>');
    expect(html).toContain('<pre><code>dig harbor</code></pre><blockquote><p>Quote</p></blockquote>');
    expect(html).not.toMatch(/style=|target=|rel=|colgroup|<s>|<u>|<h1/);
    expect(html.endsWith('<blockquote><p>Quote</p></blockquote>')).toBe(true);
  });

  it('shows a record’s image from the API in the editor, without changing the value', async () => {
    const editor = await renderEditor('richText', '<img src="attachment:0199B1A0-0000-7000-8000-00000000D1A6" alt="Diagram">');

    expect(editor.element.querySelector('.rtx__area img')!.getAttribute('src')).toBe('/api/v1/attachments/0199b1a0-0000-7000-8000-00000000d1a6');
    expect(editor.value()).toBe('<img src="attachment:0199B1A0-0000-7000-8000-00000000D1A6" alt="Diagram">');
  });

  it('takes a value set from outside without counting it as typing', async () => {
    const editor = await renderEditor('richText', '<p>Before</p>');
    editor.model.set({ values: { f: '<p>After discard</p>' } });
    await editor.settle();

    expect(words(editor.element.querySelector('.rtx__area'))).toBe('After discard');
    expect(editor.value()).toBe('<p>After discard</p>');
  });

  it('moves along the toolbar with the arrow keys', async () => {
    const editor = await renderEditor('richText', '');
    const buttons = [...editor.element.querySelectorAll<HTMLButtonElement>('.rtx__btn')];
    buttons[0]!.focus();
    buttons[0]!.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowLeft', bubbles: true }));
    await editor.settle();

    expect(document.activeElement).toBe(buttons[5]);
    expect(buttons[5]!.getAttribute('tabindex')).toBe('0');
    expect(buttons[0]!.getAttribute('tabindex')).toBe('-1');
  });

  it('links the selection to an address typed in its row', async () => {
    const editor = await renderEditor('richText', '<p>status page</p>');
    tiptap(editor.element).commands.selectAll();
    [...editor.element.querySelectorAll<HTMLButtonElement>('.rtx__btn')][4]!.click();
    await editor.settle();
    const href = editor.element.querySelector<HTMLInputElement>('.rtx__link input')!;
    expect(words(editor.element.querySelector(`label[for="${href.id}"]`))).toBe('Link address');

    href.value = 'status.northwind.example';
    [...editor.element.querySelectorAll<HTMLButtonElement>('.rtx__link button')].find((b) => words(b) === 'Apply')!.click();
    await editor.settle();
    expect(editor.value()).toBe('<p><a href="https://status.northwind.example">status page</a></p>');
    expect(editor.element.querySelector('.rtx__link')).toBeNull();
  });

  it('marks the field when the API found a problem in it', async () => {
    const editor = await renderEditor('richText', '<p>x</p>');
    await placeErrors(editor.form, [{ node: editor.control, message: 'This text is too long.' }]);
    await editor.settle();

    expect(editor.element.querySelector('.rtx')!.classList).toContain('is-invalid');
    expect(editor.element.querySelector('.rtx__area')!.getAttribute('aria-invalid')).toBe('true');
    expect(words(editor.element.querySelector('.ferror'))).toBe('This text is too long.');
  });
});
