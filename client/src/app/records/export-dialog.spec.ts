import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Component, inject, viewChild } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import type { Attachment, RecordResponse } from '../api/types';
import { FIELD_TYPE_REGISTRY } from '../fields/field-type';
import { provideFieldTypes } from '../fields/field-types';
import { CLOCK } from '../shared/dates';
import { DEFAULT_THEME, ExportThemes } from '../settings/export-theme.service';
import { ToastService } from '../shared/toast.service';
import { supportDialogs, words } from '../testing';
import { ExportDialog } from './export-dialog';
import { Downloads, type ExportedFile } from './export.service';
import { readingLayout } from './record-layout';
import { HARBOR_ENTRIES, HARBOR_ID, feed, harbor, link } from './testing';

const file = (name: string, inline: boolean): Attachment => ({
  id: `a-${name}`,
  recordId: HARBOR_ID,
  fileName: name,
  contentType: inline ? 'image/png' : 'application/pdf',
  sizeBytes: 1000,
  sha256: 'x',
  inline,
  uploadedAt: '2026-09-02T15:00:00Z',
  uploadedBy: 'Dana Whitfield',
  available: true,
});

@Component({
  selector: 'app-host',
  imports: [ExportDialog],
  template: `<app-export-dialog [record]="record" [system]="system" [sections]="sections" [entries]="entries" [links]="links" [files]="files" />`,
})
class Host {
  record: RecordResponse = harbor();
  system: RecordResponse | null = null;
  readonly sections = readingLayout(this.record, inject(FIELD_TYPE_REGISTRY));
  entries = HARBOR_ENTRIES;
  links = [link({ id: 'l1', otherRecordId: 'erp', otherRecordName: 'Riverton ERP' }), link({ id: 'l2', otherRecordId: 'ad', otherRecordName: 'Active Directory' })];
  files = [file('harbor-architecture.png', true), file('harbor-dr-runbook.pdf', false), file('contract.docx', false)];
  readonly dialog = viewChild.required(ExportDialog);
}

describe('the export dialog', () => {
  let http: HttpTestingController;
  let saved: ExportedFile[];

  beforeEach(() => {
    supportDialogs();
    saved = [];
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideFieldTypes(),
        { provide: CLOCK, useValue: () => new Date('2026-10-06T15:00:00Z') },
        { provide: Downloads, useValue: { save: (f: ExportedFile) => saved.push(f) } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  async function open(change?: (host: Host) => void, paper: 'letter' | 'a4' = 'letter') {
    const fixture = TestBed.createComponent(Host);
    change?.(fixture.componentInstance);
    await fixture.whenStable();
    fixture.componentInstance.dialog().open();
    http.match('/api/v1/settings/export-theme').forEach((request) => request.flush({ ...DEFAULT_THEME, paper, version: 0 }));
    await fixture.whenStable();
    const dialog = (fixture.nativeElement as HTMLElement).querySelector<HTMLDialogElement>('dialog.xdlg')!;
    return { fixture, dialog };
  }

  const lines = (dialog: HTMLElement) => [...dialog.querySelectorAll('.xline')].map((l) => words(l));
  const switchFor = (dialog: HTMLElement, label: string) => dialog.querySelector<HTMLButtonElement>(`button[aria-labelledby="${label}"]`)!;
  const goButton = (dialog: HTMLElement) => dialog.querySelector<HTMLButtonElement>('button[type="submit"]')!;

  it('opens on HTML with everything but sensitive fields, and says what the file will hold', async () => {
    const { dialog } = await open();

    expect(words(dialog.querySelector('h2'))).toBe('Export Harbor HR');
    expect((document.activeElement as HTMLInputElement).value).toBe('html');
    expect([...dialog.querySelectorAll('.fcard')].map((c) => words(c.querySelector('.fcard__name')))).toEqual(['HTML .html', 'PDF .pdf', 'Word .docx', 'Markdown .md', 'JSON .json']);
    expect([...dialog.querySelectorAll('.incl')].map((i) => [words(i.querySelector('.incl__name')), i.querySelector('.switch')!.getAttribute('aria-checked')])).toEqual([
      ['Components', 'true'],
      ['Knowledge entries', 'true'],
      ['Attachments', 'true'],
      ['Sensitive fields', 'false'],
    ]);
    expect(words(dialog.querySelector('#inc-sens-d'))).toBe('1 certificate and 1 secret: names, locations, owners and dates');
    expect(words(dialog.querySelector('#inc-att-d'))).toBe('The image inside the file; 2 other files listed by name');
    expect(words(dialog.querySelector('.xlabel__name'))).toBe('Harbor-HR-2026-10-06.html');
    expect(lines(dialog)).toEqual([
      'Title block Class A, type, owner, review dates, ServiceNow CI',
      '5 sections, in template order Overview, Environments, Support contacts, Vendor, Operations',
      'Components · 1 Payroll export feed',
      'Knowledge entries · 4 KB-0031 to KB-0019, newest first',
      'Links · 2 Riverton ERP, Active Directory',
      'Attachments · 3 1 image inside the file · 2 files listed by name',
      'Certificates and secrets , left out Left out; the file says so',
      'Export record Date, your name and these options',
    ]);
    expect(words(goButton(dialog))).toBe('Download HTML');
    expect(dialog.querySelector('.notice--sens')).toBeNull();
  });

  it('shows the sensitive notice and puts certificates and secrets in when sensitive fields are chosen', async () => {
    const { fixture, dialog } = await open();

    switchFor(dialog, 'inc-sens').click();
    await fixture.whenStable();

    expect(switchFor(dialog, 'inc-sens').getAttribute('aria-checked')).toBe('true');
    expect(words(dialog.querySelector('.notice--sens h3'))).toBe('Contains sensitive fields: secrets and certificates, metadata only.');
    expect(lines(dialog)[1]).toBe('Sensitive notice At the top of the file');
    expect(lines(dialog)[2]).toBe('6 sections, in template order Overview, Environments, Support contacts, Vendor, Certificates and secrets, Operations');
    expect(lines(dialog)).not.toContain('Certificates and secrets , left out Left out; the file says so');
  });

  it('says a PDF’s pages are the export theme’s paper, reading the theme once', async () => {
    const { fixture, dialog } = await open(undefined, 'a4');

    dialog.querySelector<HTMLInputElement>('input[value="pdf"]')!.click();
    await fixture.whenStable();
    expect(words(dialog.querySelector('.xlabel__what'))).toBe('A4 pages, with page numbers');
    fixture.componentInstance.dialog().open();
    http.expectNone('/api/v1/settings/export-theme');
    expect(TestBed.inject(ExportThemes).current()?.paper).toBe('a4');
  });

  it('says what a PDF and a Word file hold, and that a PDF repeats the sensitive notice on every page', async () => {
    const { fixture, dialog } = await open((host) => (host.files = [...host.files, { ...file('flow.gif', true), contentType: 'image/gif' }]));

    dialog.querySelector<HTMLInputElement>('input[value="pdf"]')!.click();
    switchFor(dialog, 'inc-sens').click();
    await fixture.whenStable();
    expect(words(dialog.querySelector('.xlabel__name'))).toBe('Harbor-HR-2026-10-06.pdf');
    expect(words(dialog.querySelector('.xlabel__what'))).toBe('Letter pages, with page numbers');
    expect(words(dialog.querySelector('.notice--sens p'))).toContain('The file says so at the top and on every page, and the audit log records it.');
    expect(lines(dialog)[1]).toBe('Sensitive notice At the top, and in the header of every page');
    expect(words(dialog.querySelector('#inc-att-d'))).toBe('The image on the page; 3 other files listed by name');
    expect(lines(dialog)).toContain('Attachments · 4 1 image on the page · 3 files listed by name');
    expect(words(goButton(dialog))).toBe('Download PDF');

    dialog.querySelector<HTMLInputElement>('input[value="docx"]')!.click();
    await fixture.whenStable();
    expect(words(dialog.querySelector('.xlabel__name'))).toBe('Harbor-HR-2026-10-06.docx');
    expect(words(dialog.querySelector('.xlabel__what'))).toBe('Word headings, so the navigation pane works');
    expect(words(dialog.querySelector('.notice--sens p'))).toContain('The file says so at the top, and the audit log records it.');
    expect(lines(dialog)[1]).toBe('Sensitive notice At the top of the document');
    expect(words(dialog.querySelector('#inc-att-d'))).toBe('2 images in the document; 2 other files listed by name');
    expect(words(goButton(dialog))).toBe('Download Word');
  });

  it('names a Markdown export with attachments a zip, and JSON its envelope', async () => {
    const { fixture, dialog } = await open();

    dialog.querySelector<HTMLInputElement>('input[value="md"]')!.click();
    await fixture.whenStable();
    expect(words(dialog.querySelector('.xlabel__name'))).toBe('Harbor-HR-2026-10-06.zip');
    expect(words(dialog.querySelector('.xlabel__what'))).toBe('Harbor-HR-2026-10-06.md and an attachments folder');
    expect(words(goButton(dialog))).toBe('Download Markdown');

    switchFor(dialog, 'inc-att').click();
    await fixture.whenStable();
    expect(words(dialog.querySelector('.xlabel__name'))).toBe('Harbor-HR-2026-10-06.md');

    dialog.querySelector<HTMLInputElement>('input[value="json"]')!.click();
    await fixture.whenStable();
    expect(lines(dialog).slice(0, 2)).toEqual(['Envelope vitals.export/v1: when, by whom, and these options', 'The record Every field as stored, with its template version']);
  });

  it('downloads the file, says so, and offers to download again', async () => {
    const { fixture, dialog } = await open();
    switchFor(dialog, 'inc-kb').click();
    await fixture.whenStable();

    goButton(dialog).click();
    await fixture.whenStable();
    expect(words(goButton(dialog))).toBe('Preparing…');
    expect(words(dialog.querySelector('.xfoot__status'))).toBe('Making Harbor-HR-2026-10-06.html');
    expect(dialog.querySelector('fieldset.xopts')!.hasAttribute('disabled')).toBe(true);
    const request = http.expectOne({ method: 'POST', url: `/api/v1/records/${HARBOR_ID}/export` });
    expect(request.request.body).toEqual({ format: 'html', includeComponents: true, includeKnowledge: false, includeAttachments: true, includeSensitive: false });
    request.flush(new Blob(['x'.repeat(2048)], { type: 'text/html' }), { headers: { 'Content-Disposition': "attachment; filename*=UTF-8''Harbor-HR-2026-10-06.html" } });
    await fixture.whenStable();

    expect(saved.map((f) => f.fileName)).toEqual(['Harbor-HR-2026-10-06.html']);
    expect(words(dialog.querySelector('.notice--go h3'))).toBe('Downloaded Harbor-HR-2026-10-06.html · 2 KB');
    expect(document.activeElement?.id).toBe('xn-h');
    expect(words(goButton(dialog))).toBe('Download again');
    expect([...dialog.querySelectorAll('.modal__foot .btn--primary')].map((b) => words(b))).toEqual(['Close']);

    dialog.querySelector<HTMLInputElement>('input[value="json"]')!.click();
    await fixture.whenStable();
    expect(dialog.querySelector('.notice--go')).toBeNull();
  });

  it('says a file that couldn’t be made wasn’t downloaded, and tries again', async () => {
    const { fixture, dialog } = await open();

    goButton(dialog).click();
    http.expectOne({ method: 'POST' }).flush(new Blob([JSON.stringify({ title: 'The export couldn’t be made.' })], { type: 'application/problem+json' }), { status: 500, statusText: 'Server Error' });
    await fixture.whenStable();

    expect(words(dialog.querySelector('.notice--err h3'))).toBe('The HTML file couldn’t be made.');
    expect(words(dialog.querySelector('.notice--err p'))).toContain('nothing was downloaded');
    expect(saved).toEqual([]);
    dialog.querySelector<HTMLButtonElement>('.notice--err .btn')!.click();
    await fixture.whenStable();
    expect(document.activeElement).toBe(goButton(dialog));
    http.expectOne({ method: 'POST' }).flush(new Blob(['ok']));
    await fixture.whenStable();
    expect(saved).toHaveLength(1);
  });

  it('stops a slow export, says nothing was downloaded, and won’t close on Escape meanwhile', async () => {
    const { fixture, dialog } = await open();
    const toasts = TestBed.inject(ToastService);

    goButton(dialog).click();
    await fixture.whenStable();
    const request = http.expectOne({ method: 'POST' });
    const escape = new Event('cancel', { cancelable: true });
    dialog.dispatchEvent(escape);
    expect(escape.defaultPrevented).toBe(true);

    const stop = [...dialog.querySelectorAll<HTMLButtonElement>('.modal__foot .btn')].find((b) => words(b) === 'Stop')!;
    stop.click();
    await fixture.whenStable();

    expect(request.cancelled).toBe(true);
    expect(toasts.toasts().map((t) => t.text)).toEqual(['Stopped. Nothing was downloaded.']);
    expect(words(goButton(dialog))).toBe('Download HTML');
    expect(document.activeElement).toBe(goButton(dialog));
    expect(dialog.open).toBe(true);
  });

  it('stops the export and says so if the browser closes the dialog while a file is being made', async () => {
    const { fixture, dialog } = await open();
    const toasts = TestBed.inject(ToastService);

    goButton(dialog).click();
    await fixture.whenStable();
    const request = http.expectOne({ method: 'POST' });
    expect(dialog.querySelector('.modal__head button')!.getAttribute('aria-label')).toBe('Stop');
    dialog.close();
    await fixture.whenStable();

    expect(request.cancelled).toBe(true);
    expect(toasts.toasts().map((t) => t.text)).toEqual(['Stopped. Nothing was downloaded.']);
    expect(saved).toEqual([]);
  });

  it('offers no components on a component’s page, and counts its class from its system', async () => {
    const { dialog } = await open((host) => {
      host.record = feed();
      host.system = harbor();
      host.entries = [];
      host.files = [];
      host.links = [];
    });

    expect(words(dialog.querySelector('h2'))).toBe('Export Payroll export feed');
    expect(dialog.querySelector('#inc-comp')).toBeNull();
    expect(lines(dialog)[0]).toBe('Title block Class A, type, owner, review dates');
    expect(words(dialog.querySelector('#inc-att-d'))).toBe('No attachments');
    expect(words(dialog.querySelector('#inc-sens-d'))).toBe('1 secret: names, locations, owners and dates');
  });
});
