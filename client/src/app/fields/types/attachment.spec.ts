import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import type { Attachment } from '../../api/types';
import { provideFieldTypes } from '../field-types';
import { RecordContext } from '../record-context';
import { renderValue, shownText } from '../testing';
import { fileKind, fileSize } from './attachment';

const diagram: Attachment = {
  id: '0199b1a0-0000-7000-8000-00000000d1a6',
  recordId: 'r-1',
  fileName: 'harbor-architecture.png',
  contentType: 'image/png',
  sizeBytes: 188_416,
  sha256: 'ab',
  inline: true,
  uploadedAt: '2026-09-30T15:00:00Z',
  uploadedBy: 'Marcus Lee',
  available: true,
};
const runbook: Attachment = { ...diagram, id: '0199b1a0-0000-7000-8000-0000000000f1', fileName: 'cutover runbook.docx', contentType: 'application/vnd.openxmlformats-officedocument.wordprocessingml.document', sizeBytes: 2_516_582, inline: false };

describe('attachment display', () => {
  beforeEach(() =>
    TestBed.configureTestingModule({
      providers: [provideFieldTypes(), { provide: RecordContext, useValue: { recordId: signal('r-1'), attachments: signal([diagram, runbook]) } }],
    }),
  );

  it('shows an image in place, with its caption and a link to open it full size', async () => {
    const page = await renderValue('attachment', { attachmentIds: [diagram.id] });
    const image = page.querySelector('figure img')!;

    expect(image.getAttribute('src')).toBe(`/api/v1/attachments/${diagram.id}`);
    // The caption names the file, so the image adds nothing for a screen reader to hear twice.
    expect(image.getAttribute('alt')).toBe('');
    expect([...page.querySelectorAll('figcaption > span, figcaption > a')].map((e) => e.textContent)).toEqual([
      'harbor-architecture.png',
      'PNG · 184 KB',
      'Open full size (opens in a new tab)',
    ]);
    expect(page.querySelector('figcaption a')?.getAttribute('rel')).toBe('noopener noreferrer');
  });

  it('links any other file for download', async () => {
    const page = await renderValue('attachment', { attachmentIds: [runbook.id] });

    expect(page.querySelector('img')).toBeNull();
    expect(page.querySelector('a')?.getAttribute('href')).toBe(`/api/v1/attachments/${runbook.id}`);
    expect(page.querySelector('a')?.hasAttribute('download')).toBe(true);
    expect(page.querySelector('a')?.textContent).toBe('cutover runbook.docx');
    expect(page.querySelector('.file .muted')?.textContent).toBe('DOCX · 2.4 MB');
  });

  it('says when a file is no longer attached', async () => {
    expect(shownText(await renderValue('attachment', { attachmentIds: ['0199b1a0-0000-7000-8000-000000000000'] }))).toBe('A file that is no longer attached to this record');
  });

  it('writes sizes and kinds as people read them', () => {
    expect([500, 188_416, 2_516_582].map(fileSize)).toEqual(['1 KB', '184 KB', '2.4 MB']);
    expect(['diagram.PNG', 'notes', '.env'].map(fileKind)).toEqual(['PNG', 'File', 'File']);
  });
});

describe('attachment display outside a record page', () => {
  beforeEach(() => TestBed.configureTestingModule({ providers: [provideFieldTypes()] }));

  it('says the files can’t be shown here, rather than that they are no longer attached', async () => {
    const page = await renderValue('attachment', { attachmentIds: [diagram.id] });

    expect(shownText(page)).toBe('These files can’t be shown outside a record page');
  });
});
