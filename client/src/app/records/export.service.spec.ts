import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { type ExportedFile, ExportService, exportFileName, fileNameOf } from './export.service';

describe('export file names', () => {
  it.each([
    ['Harbor HR', 'Harbor-HR-2026-10-06.html'],
    ['  Payroll / export: feed?  ', 'Payroll-export-feed-2026-10-06.html'],
    ['Café Système', 'Cafe-Systeme-2026-10-06.html'],
    ['../../etc/passwd', 'etc-passwd-2026-10-06.html'],
    ['日本語', 'export-2026-10-06.html'],
  ])('names %j as the API does', (name, expected) => {
    expect(exportFileName(name, '2026-10-06', 'html')).toBe(expected);
  });

  it('cuts a long name at 80 characters', () => {
    expect(exportFileName('a'.repeat(200), '2026-10-06', 'md')).toHaveLength(80 + '-2026-10-06.md'.length);
  });

  it('reads the name from Content-Disposition, the UTF-8 form first', () => {
    expect(fileNameOf("attachment; filename=Harbor-HR-2026-10-06.html; filename*=UTF-8''Harbor-HR-2026-10-06.html")).toBe('Harbor-HR-2026-10-06.html');
    expect(fileNameOf('attachment; filename="SQLCLUS01-2026-10-06.zip"')).toBe('SQLCLUS01-2026-10-06.zip');
    expect(fileNameOf(null)).toBeNull();
  });
});

describe('ExportService', () => {
  it('posts the choices and gives back the file under the name the API sent', () => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    const http = TestBed.inject(HttpTestingController);
    let file: ExportedFile | undefined;

    TestBed.inject(ExportService)
      .export('r-1', { format: 'md', includeComponents: true, includeKnowledge: false, includeAttachments: true, includeSensitive: false }, 'fallback.md')
      .subscribe((f) => (file = f));

    const request = http.expectOne({ method: 'POST', url: '/api/v1/records/r-1/export' });
    expect(request.request.body).toEqual({ format: 'md', includeComponents: true, includeKnowledge: false, includeAttachments: true, includeSensitive: false });
    expect(request.request.responseType).toBe('blob');
    request.flush(new Blob(['zip'], { type: 'application/zip' }), { headers: { 'Content-Disposition': "attachment; filename*=UTF-8''Harbor-HR-2026-10-06.zip" } });

    expect(file?.fileName).toBe('Harbor-HR-2026-10-06.zip');
    expect(file?.blob.size).toBe(3);
    http.verify();
  });

  it('posts the format of an on-call summary to its own address', () => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    const http = TestBed.inject(HttpTestingController);
    let file: ExportedFile | undefined;

    TestBed.inject(ExportService).onCall('r-1', 'docx', 'Harbor-HR-on-call-2026-10-06.docx').subscribe((f) => (file = f));

    const request = http.expectOne({ method: 'POST', url: '/api/v1/records/r-1/export/on-call' });
    expect(request.request.body).toEqual({ format: 'docx' });
    request.flush(new Blob(['docx']));

    expect(file?.fileName).toBe('Harbor-HR-on-call-2026-10-06.docx');
    http.verify();
  });
});
