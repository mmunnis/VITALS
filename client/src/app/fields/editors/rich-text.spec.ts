import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import type { Editor } from '@tiptap/core';
import type { Attachment } from '../../api/types';
import { supportDialogs, words } from '../../testing';
import { UploadLimitsService } from '../../records/attachments/uploads';
import { EditContext } from '../edit-context';
import { provideFieldTypes } from '../field-types';
import { TestEditContext, placeErrors, renderEditor } from './testing';

/** The Tiptap editor behind the editable area (Tiptap keeps it on the element). */
function tiptap(element: HTMLElement): Editor {
  return (element.querySelector('.ProseMirror') as unknown as { editor: Editor }).editor;
}

describe('the rich-text editor', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideFieldTypes(),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: EditContext, useClass: TestEditContext },
        { provide: UploadLimitsService, useValue: { value: () => null, ensure: () => undefined } },
      ],
    });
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
    expect([...editor.element.querySelectorAll('.rtx__btn')].map((b) => b.getAttribute('aria-label'))).toEqual(['Bold', 'Italic', 'Bulleted list', 'Numbered list', 'Add link', 'Code', 'Insert image']);
    expect([...editor.element.querySelectorAll('.rtx__btn')].map((b) => b.getAttribute('tabindex'))).toEqual(['0', '-1', '-1', '-1', '-1', '-1', '-1']);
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

    expect(document.activeElement).toBe(buttons[6]);
    expect(buttons[6]!.getAttribute('tabindex')).toBe('0');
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

  describe('Insert image', () => {
    const image = (id: string, fileName: string): Attachment =>
      ({ id, recordId: 'rec-1', fileName, contentType: 'image/png', sizeBytes: 98_304, sha256: 'x', inline: true, uploadedAt: '2026-09-30T15:00:00Z', uploadedBy: 'Marcus Lee' }) as Attachment;

    async function openDialog(cursor: number | 'end' = 'end') {
      const context = TestBed.inject(EditContext) as TestEditContext;
      context.attachments.set([image('0199b1a0-0000-7000-8000-00000000d1a6', 'harbor-architecture.png'), { ...image('f-1', 'runbook.pdf'), inline: false }]);
      const editor = await renderEditor('richText', '<p>Rules:</p>', { label: 'Long description' });
      tiptap(editor.element).commands.focus(cursor);
      editor.element.querySelector<HTMLButtonElement>('[aria-label="Insert image"]')!.click();
      await editor.settle();
      return { editor, dialog: editor.element.querySelector<HTMLDialogElement>('app-insert-image dialog')! };
    }

    beforeEach(() => {
      supportDialogs();
      // jsdom draws nothing: ProseMirror asks where the cursor is to scroll to it.
      const empty = () => Object.assign([], { item: () => null }) as unknown as DOMRectList;
      Range.prototype.getClientRects ??= empty;
      Range.prototype.getBoundingClientRect ??= () => new DOMRect();
      Element.prototype.getClientRects ??= empty;
    });

    it('offers the record’s images, with what each is, and asks what the image shows', async () => {
      const { dialog } = await openDialog();

      expect(dialog.hasAttribute('open')).toBe(true);
      expect(words(dialog.querySelector('.modal__lede'))).toBe('Into Long description , where your cursor is. Pick one of Harbor HR’s images, or upload a new one.');
      expect([...dialog.querySelectorAll('.thumb')].map((t) => words(t))).toEqual(['harbor-architecture.png PNG image · 96 KB']);
      expect(dialog.querySelector('.thumb img')?.getAttribute('src')).toBe('/api/v1/attachments/0199b1a0-0000-7000-8000-00000000d1a6');
      expect(words(dialog.querySelector('label.flabel'))).toBe('Alt text * (required)');
    });

    it('needs an image and its alt text before it inserts anything', async () => {
      const { editor, dialog } = await openDialog();

      dialog.querySelector<HTMLButtonElement>('[type="submit"]')!.click();
      await editor.settle();

      expect([...dialog.querySelectorAll('.ferror')].map((p) => words(p))).toEqual(['Choose an image, or upload one.', 'Describe the image for people who can’t see it.']);
      expect(dialog.hasAttribute('open')).toBe(true);
      expect(editor.value()).toBe('<p>Rules:</p>');
    });

    it('puts the chosen image into the text as the record’s own file, with its alt text', async () => {
      const { editor, dialog } = await openDialog();
      dialog.querySelector<HTMLInputElement>('.thumb input')!.click();
      const alt = dialog.querySelector<HTMLInputElement>('input.input')!;
      alt.value = 'How Harbor HR fits together';
      alt.dispatchEvent(new Event('input'));

      dialog.querySelector<HTMLButtonElement>('[type="submit"]')!.click();
      await editor.settle();

      expect(dialog.hasAttribute('open')).toBe(false);
      expect(editor.value()).toBe('<p>Rules:</p><img src="attachment:0199b1a0-0000-7000-8000-00000000d1a6" alt="How Harbor HR fits together">');
    });

    /** Chooses files with the dialog's "Upload image". */
    function upload(dialog: HTMLDialogElement, ...files: File[]): void {
      const input = dialog.querySelector<HTMLInputElement>('input[type="file"]')!;
      Object.defineProperty(input, 'files', { value: files, configurable: true });
      input.dispatchEvent(new Event('change'));
    }

    function writeAlt(dialog: HTMLDialogElement, text: string): void {
      const alt = dialog.querySelector<HTMLInputElement>('input.input')!;
      alt.value = text;
      alt.dispatchEvent(new Event('input'));
    }

    it('puts the image where the cursor is, in the middle of the text too', async () => {
      const { editor, dialog } = await openDialog(4);
      dialog.querySelector<HTMLInputElement>('.thumb input')!.click();
      writeAlt(dialog, 'How Harbor HR fits together');

      dialog.querySelector<HTMLButtonElement>('[type="submit"]')!.click();
      await editor.settle();

      expect(editor.value()).toBe('<p>Rul</p><img src="attachment:0199b1a0-0000-7000-8000-00000000d1a6" alt="How Harbor HR fits together"><p>es:</p>');
    });

    it('uploads a new image to the record and chooses it once it is in', async () => {
      const http = TestBed.inject(HttpTestingController);
      const { editor, dialog } = await openDialog();
      upload(dialog, new File([new Uint8Array(10)], 'fw-edge-02-rule.png'));
      await editor.settle();

      http.expectOne({ method: 'POST', url: '/api/v1/records/rec-1/attachments' }).flush(image('0199b1a0-0000-7000-8000-0000000000e1', 'fw-edge-02-rule.png'));
      writeAlt(dialog, 'Rule RIV-HR-SFTP allows port 22');
      dialog.querySelector<HTMLButtonElement>('[type="submit"]')!.click();
      await editor.settle();

      expect(editor.value()).toBe('<p>Rules:</p><img src="attachment:0199b1a0-0000-7000-8000-0000000000e1" alt="Rule RIV-HR-SFTP allows port 22">');
      http.verify();
    });

    it('refuses, before sending anything, a file the text can’t show and more than one image at a time', async () => {
      const http = TestBed.inject(HttpTestingController);
      const { editor, dialog } = await openDialog();

      upload(dialog, new File(['%PDF'], 'runbook.pdf'));
      await editor.settle();
      expect(words(dialog.querySelector('.ferror'))).toBe('runbook.pdf isn’t an image the text can show. Choose a PNG, JPEG, GIF or WebP image.');

      upload(dialog, new File(['a'], 'a.png'), new File(['b'], 'b.png'));
      await editor.settle();
      expect(words(dialog.querySelector('.ferror'))).toBe('One image at a time. Drop or choose just one.');
      http.verify();
    });
  });
});
