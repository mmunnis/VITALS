import { TestBed } from '@angular/core/testing';
import { provideFieldTypes } from './field-types';
import { prepareRichText } from './rich-text';
import { renderValue } from './testing';

const diagram = '0199b1a0-0000-7000-8000-00000000d1a6';

describe('rich text', () => {
  const prepare = (html: string) => prepareRichText(html, document);

  it('keeps the sanitized subset as it is', () => {
    const html = '<h3>Steps</h3><ol><li>Confirm the plan year.</li></ol><p>Run <code>w32tm /resync</code>.</p><pre><code>Test-NetConnection</code></pre><blockquote>Quote</blockquote><table><thead><tr><th>A</th></tr></thead><tbody><tr><td>1</td></tr></tbody></table>';

    expect(prepare(html)).toBe(html);
  });

  it('shows attachment images from the API and drops images from anywhere else', () => {
    expect(prepare(`<p><img src="attachment:${diagram.toUpperCase()}" alt="Diagram"></p>`)).toBe(`<p><img src="/api/v1/attachments/${diagram}" alt="Diagram"></p>`);
    expect(prepare('<p>a<img src="https://tracker.example/pixel.gif">b<img src="attachment:not-a-guid">c</p>')).toBe('<p>abc</p>');
  });

  it('opens web links and attachments in a new tab without a referrer, and keeps mailto in place', () => {
    expect(prepare('<a href="https://status.northwind.example">status</a>')).toBe('<a href="https://status.northwind.example/" target="_blank" rel="noopener noreferrer">status</a>');
    expect(prepare(`<a href="attachment:${diagram}">runbook</a>`)).toBe(`<a href="/api/v1/attachments/${diagram}" target="_blank" rel="noopener noreferrer">runbook</a>`);
    expect(prepare('<a href="mailto:hris@riverton.example" target="_blank">HRIS</a>')).toBe('<a href="mailto:hris@riverton.example">HRIS</a>');
  });

  it('keeps the words of a link it won’t follow', () => {
    expect(prepare('<a href="javascript:alert(1)">click</a> <a href="https://bank.example@evil.example">bank</a>')).toBe('<a>click</a> <a>bank</a>');
  });

  it('keeps only the server’s tags and attributes: nothing else can load a resource or take a page’s class', () => {
    const url = 'https://tracker.example/x';

    expect(prepare(`<p class="toast" style="position:fixed" id="x" title="t" onclick="ran()">text</p>`)).toBe('<p>text</p>');
    expect(prepare(`<p><img srcset="${url} 2x" sizes="10px" src="attachment:${diagram}" alt="d" title="t" class="toast"></p>`)).toBe(`<p><img src="/api/v1/attachments/${diagram}" alt="d"></p>`);
    expect(prepare(`<p>a<video poster="${url}" src="${url}"><source src="${url}"></video>b</p>`)).toBe('<p>ab</p>');
    expect(prepare(`<p>a<audio src="${url}"></audio>b</p>`)).toBe('<p>ab</p>');
    expect(prepare(`<p><picture><source srcset="${url}"><img src="attachment:${diagram}" alt="d"></picture></p>`)).toBe(`<p><img src="/api/v1/attachments/${diagram}" alt="d"></p>`);
    expect(prepare(`<map name="m"><area href="${url}" shape="rect" coords="0,0,9,9"></map>`)).toBe('');
    expect(prepare('<div><span>kept <strong>words</strong></span></div>')).toBe('kept <strong>words</strong>');
    expect(prepare('<p>a<script>ran()</script><style>p{}</style><template><p>t</p></template><iframe src="https://x.example"></iframe>b</p>')).toBe('<p>ab</p>');
  });

  it('runs nothing while preparing', () => {
    const ran = vi.fn();
    (window as unknown as { ran: () => void }).ran = ran;

    prepare('<img src="x" onerror="ran()"><script>ran()</script>');

    expect(ran).not.toHaveBeenCalled();
  });

  describe('display', () => {
    beforeEach(() => TestBed.configureTestingModule({ providers: [provideFieldTypes()] }));

    it('renders through Angular’s sanitizer, which removes anything the server should already have', async () => {
      const page = await renderValue('richText', '<p onclick="alert(1)">Clock drift<script>alert(2)</script> on <strong>hrapp-p01</strong>.</p><a href="https://example.org">x</a>');
      const rte = page.querySelector('.rte')!;

      expect(rte.innerHTML).toBe('<p>Clock drift on <strong>hrapp-p01</strong>.</p><a href="https://example.org/" target="_blank" rel="noopener noreferrer">x</a>');
    });

    it('shows nothing for a value that isn’t text', async () => {
      expect((await renderValue('richText', { html: '<p>x</p>' })).querySelector('.rte')?.innerHTML).toBe('');
    });
  });
});
