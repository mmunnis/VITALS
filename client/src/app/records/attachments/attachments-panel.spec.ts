import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Component, signal, viewChild } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import type { Attachment, RecordResponse } from '../../api/types';
import { supportDialogs, words } from '../../testing';
import { HARBOR_ID, UPLOAD_LIMITS, harbor } from '../testing';
import { AttachmentsPanel } from './attachments-panel';
import { DeleteFileDialog } from './delete-file-dialog';
import { UploadLimitsService, UploadQueue } from './uploads';

const diagram: Attachment = {
  id: '0199b1a0-0000-7000-8000-00000000d1a6', recordId: HARBOR_ID, fileName: 'harbor-architecture.png', contentType: 'image/png',
  sizeBytes: 188_416, sha256: 'ab', inline: true, uploadedAt: '2026-09-02T15:00:00Z', uploadedBy: 'Dana Whitfield', available: true,
};
const runbook: Attachment = { ...diagram, id: '0199b1a0-0000-7000-8000-0000000000f1', fileName: 'harbor-dr-runbook.pdf', contentType: 'application/pdf', sizeBytes: 1_258_291, inline: false, uploadedAt: '2026-09-30T15:00:00Z', uploadedBy: 'Marcus Lee' };

/** Harbor HR with its diagram in the long description. */
function record(): RecordResponse {
  const r = harbor();
  return { ...r, values: { ...r.values, longDescription: `<p>How it fits.</p><img src="attachment:${diagram.id}" alt="Diagram">` } };
}

@Component({
  selector: 'app-host',
  imports: [AttachmentsPanel, DeleteFileDialog],
  template: `
    <app-attachments-panel [record]="record" [attachments]="files()" [canEdit]="canEdit()" (added)="added.set($event)" (remove)="dialog().open($event)" />
    <app-delete-file-dialog [record]="record" (deleted)="deleted.set($event)" />
  `,
})
class Host {
  readonly record = record();
  readonly files = signal<readonly Attachment[]>([diagram, runbook]);
  readonly canEdit = signal(true);
  readonly added = signal<Attachment | null>(null);
  readonly deleted = signal<Attachment | null>(null);
  readonly dialog = viewChild.required(DeleteFileDialog);
  readonly panel = viewChild.required(AttachmentsPanel);
}

describe('the Attachments panel', () => {
  let http: HttpTestingController;
  const limits = signal<typeof UPLOAD_LIMITS | null>(UPLOAD_LIMITS);
  const ensure = vi.fn();

  beforeEach(() => {
    supportDialogs();
    limits.set(UPLOAD_LIMITS);
    ensure.mockClear();
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([]), { provide: UploadLimitsService, useValue: { value: limits, ensure } }],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  async function render() {
    const fixture = TestBed.createComponent(Host);
    await fixture.whenStable();
    return { fixture, page: fixture.nativeElement as HTMLElement };
  }

  it('offers Editors a drop bay, then shows images in place and other files to download, each saying where it is used', async () => {
    const { page } = await render();

    expect(words(page.querySelector('.bay'))).toBe('Drop files here to attach them Images (PNG, JPEG, GIF, WebP) show on this page; other files are downloads. Up to 25 MB each. Add files');
    expect(words(page.querySelector('.figure figcaption'))).toBe('PNG harbor-architecture.png PNG image · 184 KB Used in Long description Open full size harbor-architecture.png (opens in a new tab)');
    expect(page.querySelector('.figure img')?.getAttribute('src')).toBe(`/api/v1/attachments/${diagram.id}`);
    expect(words(page.querySelector('.files li'))).toBe('PDF harbor-dr-runbook.pdf PDF · 1.2 MB Added Sep 30 by Marcus Lee Download harbor-dr-runbook.pdf');
    expect(page.querySelector('.files a')?.getAttribute('href')).toBe(`/api/v1/attachments/${runbook.id}`);
    expect(page.querySelector('.files a')?.hasAttribute('download')).toBe(true);
  });

  it('lists an unavailable file with the files, with nothing to open or download but Delete', async () => {
    const { fixture, page } = await render();
    fixture.componentInstance.files.set([{ ...diagram, available: false }, runbook]);
    await fixture.whenStable();

    expect(page.querySelector('.figure')).toBeNull();
    expect(words(page.querySelector('.files li'))).toBe('PNG harbor-architecture.png PNG image · 184 KB Added Sep 2 by Dana Whitfield Used in Long description File unavailable: upload it again');
    expect(page.querySelector('.files li button')?.getAttribute('aria-label')).toBe('Delete harbor-architecture.png');
    expect(page.querySelectorAll('.files a')).toHaveLength(1);
    expect(page.querySelector('.files a')?.getAttribute('href')).toBe(`/api/v1/attachments/${runbook.id}`);
  });

  it('leaves the size limit out until it is known, and asks for it again', async () => {
    limits.set(null);
    const { page } = await render();

    expect(words(page.querySelector('.bay__txt'))).toBe('Drop files here to attach them Images (PNG, JPEG, GIF, WebP) show on this page; other files are downloads.');
    expect(ensure).toHaveBeenCalled();
  });

  it('shows Readers the files only', async () => {
    const { fixture, page } = await render();
    fixture.componentInstance.canEdit.set(false);
    await fixture.whenStable();

    expect(page.querySelector('.bay')).toBeNull();
    expect(page.querySelector('[aria-label^="Delete"]')).toBeNull();
  });

  it('lists files on their way in, then shows each file that arrived and clears the list', async () => {
    const { fixture, page } = await render();
    const queue = fixture.debugElement.injector.get(UploadQueue);
    queue.add(HARBOR_ID, [new File([new Uint8Array(10)], 'fw-edge-02-rule.png'), new File(['<svg/>'], 'harbor-network.svg')]);
    await fixture.whenStable();

    expect(words(page.querySelector('.intake__strip'))).toBe('Adding files to Harbor HR 1 uploading · 1 refused');
    expect([...page.querySelectorAll('.up')].map((li) => words(li))).toEqual([
      'PNG fw-edge-02-rule.png PNG image · 1 KB Uploading Cancel fw-edge-02-rule.png 0% · 0 KB of 1 KB',
      'SVG harbor-network.svg SVG image · 1 KB Refused SVG files aren’t allowed. They can run scripts in a browser. Save it as PNG or PDF and add that instead.',
    ]);
    expect(page.querySelector('.up.is-bad [aria-label="Dismiss harbor-network.svg"]')).not.toBeNull();
    expect(page.querySelector('.intake [aria-live="polite"]')?.textContent).toBe('harbor-network.svg refused. SVG files aren’t allowed.');

    queue.dismiss(queue.uploads()[1]!.id);
    const added = { ...diagram, id: 'new-1', fileName: 'fw-edge-02-rule.png' };
    http.expectOne({ method: 'POST', url: `/api/v1/records/${HARBOR_ID}/attachments` }).flush(added);
    await fixture.whenStable();

    expect(fixture.componentInstance.added()).toEqual(added);
    expect(page.querySelector('.intake')).toBeNull();
  });

  it('asks before deleting a file nothing uses, and deletes it', async () => {
    const { fixture, page } = await render();
    page.querySelector<HTMLButtonElement>('[aria-label="Delete harbor-dr-runbook.pdf"]')!.click();
    await fixture.whenStable();
    const dialog = page.querySelector<HTMLDialogElement>('app-delete-file-dialog dialog')!;

    expect(words(dialog.querySelector('h2'))).toBe('Delete this file?');
    expect(words(dialog.querySelector('#del-lede'))).toBe('Nothing on Harbor HR uses it. Deleting it removes it for everyone, and it can’t be brought back.');
    expect(document.activeElement?.textContent?.trim()).toBe('Cancel');

    dialog.querySelector<HTMLButtonElement>('[type="submit"]')!.click();
    http.expectOne({ method: 'DELETE', url: `/api/v1/attachments/${runbook.id}` }).flush(null, { status: 204, statusText: 'No Content' });
    await fixture.whenStable();

    expect(fixture.componentInstance.deleted()).toEqual(runbook);
  });

  it('says where a file is still used instead of deleting it', async () => {
    const { fixture, page } = await render();
    page.querySelector<HTMLButtonElement>('[aria-label="Delete harbor-architecture.png"]')!.click();
    await fixture.whenStable();
    const dialog = page.querySelector<HTMLDialogElement>('app-delete-file-dialog dialog')!;

    expect(words(dialog.querySelector('h2'))).toBe('This file is in use');
    expect(words(dialog.querySelector('#del-lede'))).toBe('Harbor HR still uses harbor-architecture.png, so it can’t be deleted. Take it out of Long description, save the record, then delete the file.');
    expect(words(dialog.querySelector('.plist'))).toBe('Overview Long description Image in the text');
    expect(dialog.querySelector('.modal__foot a')?.getAttribute('href')).toBe(`/systems/${HARBOR_ID}/edit`);
    expect(dialog.querySelector('[type="submit"]')).toBeNull();
  });

  it('opens the file chooser from the page', async () => {
    const { fixture, page } = await render();
    const click = vi.spyOn(page.querySelector<HTMLInputElement>('input[type="file"]')!, 'click');

    fixture.componentInstance.panel().choose();

    expect(click).toHaveBeenCalled();
  });
});

