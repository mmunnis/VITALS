import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import type { MeResponse } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { CLOCK } from '../shared/dates';
import { OrganizationService } from '../shared/organization.service';
import { ToastService } from '../shared/toast.service';
import { UnsavedChanges } from '../shared/unsaved-changes';
import { supportDialogs, words } from '../testing';
import { ExportThemePage } from './export-theme-page';
import { type ExportTheme, contrastWithWhite, ratioText } from './export-theme.service';

const URL = '/api/v1/settings/export-theme';

const saved = (overrides: Partial<ExportTheme> = {}): ExportTheme => ({
  organizationName: null,
  logo: null,
  accent: '#111B27',
  headingFont: 'Barlow Condensed',
  bodyFont: 'Public Sans',
  footerLine: null,
  paper: 'letter',
  version: 3,
  ...overrides,
});

describe('the Export theme page', () => {
  let http: HttpTestingController;
  const toasts: string[] = [];
  const organization = signal<string | null>(null);

  beforeEach(() => {
    supportDialogs();
    toasts.length = 0;
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: CLOCK, useValue: () => new Date('2026-10-03T14:32:00Z') },
        { provide: AuthService, useValue: { user: signal<MeResponse | null>({ id: '1', userName: 'mlee', displayName: 'Marcus Lee', email: null, roles: ['Reader', 'Editor', 'Administrator'] }) } },
        { provide: ToastService, useValue: { show: (text: string) => toasts.push(text) } },
        { provide: OrganizationService, useValue: { name: organization } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  async function open(theme: ExportTheme = saved()) {
    const fixture = TestBed.createComponent(ExportThemePage);
    http.expectOne(URL).flush(theme);
    await fixture.whenStable();
    return { fixture, page: fixture.nativeElement as HTMLElement };
  }

  function type(page: HTMLElement, selector: string, value: string): void {
    const input = page.querySelector<HTMLInputElement>(selector)!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
  }

  it('shows the saved theme in the form and in the preview, with the export stylesheet linked', async () => {
    const { page } = await open(saved({ organizationName: 'Riverton County IT', accent: '#17406E', footerLine: 'Internal use', paper: 'a4' }));

    expect(page.querySelector<HTMLInputElement>('#org')!.value).toBe('Riverton County IT');
    expect(page.querySelector<HTMLInputElement>('#hex')!.value).toBe('#17406E');
    expect(page.querySelector<HTMLInputElement>('input[name="paper"][value="a4"]')!.checked).toBe(true);
    const preview = page.querySelector<HTMLElement>('.proof__desk')!;
    expect(preview.style.getPropertyValue('--d-accent')).toBe('#17406E');
    expect(preview.style.getPropertyValue('--d-paper-w')).toBe('var(--d-paper-a4)');
    expect(words(preview.querySelector('.d-run'))).toBe('Riverton County IT System record · Exported Oct 3, 2026');
    expect(words(preview.querySelector('.d-pagefoot'))).toBe('Exported Oct 3, 2026 by Marcus Lee · Internal use Page 1 of 8');
    expect(words(page.querySelector('.proof__strip'))).toBe('Preview Saved theme');
    expect(words(page.querySelector('.savebar__status'))).toBe('No unsaved changes');
    expect(document.getElementById('export-preview-css')?.getAttribute('href')).toBe('export-preview.css');
  });

  it('without a name of its own, shows the organization’s name from Settings, which exports use', async () => {
    organization.set('Riverton County IT');
    const { page } = await open();
    organization.set(null);

    expect(page.querySelector<HTMLInputElement>('#org')!.value).toBe('');
    expect(page.querySelector<HTMLInputElement>('#org')!.placeholder).toBe('Riverton County IT');
    expect(words(page.querySelector('#org-help'))).toBe('In the header of every page, beside the logo. Left empty, exports use the organization’s name from Settings.');
    expect(words(page.querySelector('.proof__desk .d-org__name'))).toBe('Riverton County IT');
  });

  it('checks the accent’s contrast with white text as it is typed', async () => {
    const { fixture, page } = await open();

    type(page, '#hex', '17406e');
    await fixture.whenStable();
    expect(words(page.querySelector('.cstrip'))).toBe('A Class · 01 Overview Readable White text on #17406E is easy to read, in print and on screen. It needs 4.5:1 or more. 10.5:1 Passes');
    expect(page.querySelector('.proof__live')?.textContent?.trim()).toBe('Your changes, not saved');

    type(page, '#hex', '#F2A900');
    await fixture.whenStable();
    expect(page.querySelector('.cstrip')?.classList).toContain('is-fail');
    expect(words(page.querySelector('.cstrip__txt'))).toBe('Too light for white text White on #F2A900 is 2.0:1. It needs 4.5:1 or more; pick a darker colour.');

    type(page, '#hex', '#12');
    await fixture.whenStable();
    expect(words(page.querySelector('.cstrip__txt'))).toBe('Not a colour yet Type six hex digits after #, for example #1D4E89.');
    expect(page.querySelector<HTMLElement>('.proof__desk')!.style.getPropertyValue('--d-accent')).toBe('#111B27');
  });

  it('rounds the ratio down, as the API words it', () => {
    expect(ratioText(contrastWithWhite('#777777'))).toBe('4.4:1');
    expect(ratioText(contrastWithWhite('#111B27'))).toBe('17.3:1');
  });

  it('refuses to save an accent white text can’t be read on, without asking the API', async () => {
    const { fixture, page } = await open();
    type(page, '#hex', '#F2A900');
    await fixture.whenStable();

    page.querySelector<HTMLButtonElement>('button[type="submit"]')!.click();
    await fixture.whenStable();

    expect(words(page.querySelector('#hex-err'))).toBe('The theme wasn’t saved: white text on this accent is 2.0:1. Pick a colour with 4.5:1 or more, such as Plate ink or Link blue.');
    expect(document.activeElement?.id).toBe('hex');
  });

  it('saves the whole theme with the version it read, and says so', async () => {
    const { fixture, page } = await open();
    type(page, '#org', 'Riverton County IT ');
    type(page, '#foot', 'Riverton County IT · Internal use');
    page.querySelector<HTMLButtonElement>('.preset:nth-of-type(2)')!.click();
    page.querySelector<HTMLInputElement>('input[name="fhead"][value="Public Sans"]')!.click();
    page.querySelector<HTMLInputElement>('input[name="paper"][value="a4"]')!.click();
    await fixture.whenStable();
    expect(words(page.querySelector('.savebar__status'))).toBe('Unsaved changes');

    page.querySelector<HTMLButtonElement>('button[type="submit"]')!.click();
    const request = http.expectOne({ method: 'PUT', url: URL });
    expect(request.request.body).toEqual({
      organizationName: 'Riverton County IT',
      logoId: null,
      accent: '#1D4E89',
      headingFont: 'Public Sans',
      bodyFont: 'Public Sans',
      footerLine: 'Riverton County IT · Internal use',
      paper: 'a4',
      expectedVersion: 3,
    });
    request.flush(saved({ organizationName: 'Riverton County IT', accent: '#1D4E89', headingFont: 'Public Sans', footerLine: 'Riverton County IT · Internal use', paper: 'a4', version: 4 }));
    await fixture.whenStable();

    expect(words(page.querySelector('.notice--go'))).toBe('Saved Export theme saved. Exports made from now on use it. Files people already downloaded keep the look they were made with.');
    expect(document.activeElement?.id).toBe('tn-saved');
    expect(words(page.querySelector('.savebar__status'))).toBe('No unsaved changes');
  });

  it('asks before leaving with unsaved changes, and lists them', async () => {
    const { fixture, page } = await open();
    const unsaved = TestBed.inject(UnsavedChanges);
    expect(await unsaved.canLeave()).toBe(true);
    type(page, '#org', 'Riverton County IT');
    page.querySelector<HTMLInputElement>('input[name="paper"][value="a4"]')!.click();
    await fixture.whenStable();

    const staying = unsaved.canLeave();
    await fixture.whenStable();
    const dialog = page.querySelector<HTMLDialogElement>('app-leave-dialog dialog')!;
    expect(dialog.open).toBe(true);
    expect(words(dialog.querySelector('#leave-text'))).toBe('You have 2 unsaved changes to the export theme. VITALS doesn’t keep drafts, so leaving throws them away.');
    expect([...dialog.querySelectorAll('.changes li')].map(words)).toEqual(['Organization Organization name', 'Paper Page size']);
    [...dialog.querySelectorAll('button')].find((b) => b.textContent?.trim() === 'Stay')!.click();
    expect(await staying).toBe(false);

    const leaving = unsaved.canLeave();
    await fixture.whenStable();
    [...dialog.querySelectorAll('button')].find((b) => b.textContent?.trim() === 'Leave and discard')!.click();
    expect(await leaving).toBe(true);
  });

  it('lets the browser ask when the tab closes with unsaved changes', async () => {
    const { fixture, page } = await open();
    const closing = () => {
      const event = new Event('beforeunload', { cancelable: true });
      window.dispatchEvent(event);
      return event.defaultPrevented;
    };
    expect(closing()).toBe(false);

    type(page, '#foot', 'Internal use');
    await fixture.whenStable();

    expect(closing()).toBe(true);
  });

  it('doesn’t save while a logo is uploading', async () => {
    const { fixture, page } = await open();
    const file = new File([new Uint8Array([0x89, 0x50, 0x4e, 0x47])], 'riverton-county-logo.png', { type: 'image/png' });
    const input = page.querySelector<HTMLInputElement>('input[type="file"]')!;
    Object.defineProperty(input, 'files', { value: [file], configurable: true });
    input.dispatchEvent(new Event('change'));
    const upload = http.expectOne({ method: 'PUT', url: `${URL}/logo` });
    await fixture.whenStable();

    const submit = page.querySelector<HTMLButtonElement>('button[type="submit"]')!;
    expect(submit.getAttribute('aria-disabled')).toBe('true');
    submit.click();
    http.expectNone({ method: 'PUT', url: URL });

    upload.flush({ id: 'logo-1', fileName: 'riverton-county-logo.png', contentType: 'image/png', sizeBytes: 18_000, uploadedAt: '2026-10-03T14:30:00Z', uploadedBy: 'Marcus Lee' });
    await vi.waitFor(() => expect(page.querySelector('.logo__name')).not.toBeNull());
  });

  it('uploads a chosen logo, shows it, and saves the theme with it', async () => {
    const { fixture, page } = await open();
    const file = new File([new Uint8Array([0x89, 0x50, 0x4e, 0x47])], 'riverton-county-logo.png', { type: 'image/png' });
    const input = page.querySelector<HTMLInputElement>('input[type="file"]')!;
    Object.defineProperty(input, 'files', { value: [file], configurable: true });

    input.dispatchEvent(new Event('change'));
    const upload = http.expectOne({ method: 'PUT', url: `${URL}/logo` });
    expect(((upload.request.body as FormData).get('file') as File).name).toBe('riverton-county-logo.png');
    upload.flush({ id: 'logo-1', fileName: 'riverton-county-logo.png', contentType: 'image/png', sizeBytes: 18_000, uploadedAt: '2026-10-03T14:30:00Z', uploadedBy: 'Marcus Lee' });
    await vi.waitFor(() => expect(page.querySelector('.logo__name')?.textContent).toBe('riverton-county-logo.png · PNG · 18 KB'));

    expect(page.querySelector<HTMLImageElement>('.logo__slot img')?.src).toMatch(/^data:image\/png;base64,/);
    expect(page.querySelector<HTMLImageElement>('.d-org img')?.src).toMatch(/^data:image\/png;base64,/);
    expect(toasts).toEqual(['Logo uploaded. Save the theme to use it.']);
    expect(words(page.querySelector('.logo .actions'))).toBe('Replace logo Remove');

    page.querySelector<HTMLButtonElement>('button[type="submit"]')!.click();
    const save = http.expectOne({ method: 'PUT', url: URL });
    expect(save.request.body.logoId).toBe('logo-1');
    save.flush(saved({ logo: { id: 'logo-1', fileName: 'riverton-county-logo.png', contentType: 'image/png', sizeBytes: 18_000, uploadedAt: '2026-10-03T14:30:00Z', uploadedBy: 'Marcus Lee' }, version: 4 }));
    await fixture.whenStable();
    expect(page.querySelector<HTMLImageElement>('.logo__slot img')?.src).toMatch(/^data:image\/png;base64,/);
  });

  it('refuses an SVG or a logo over 1 MB before uploading it', async () => {
    const { fixture, page } = await open();
    const input = page.querySelector<HTMLInputElement>('input[type="file"]')!;
    const choose = async (file: File) => {
      Object.defineProperty(input, 'files', { value: [file], configurable: true });
      input.dispatchEvent(new Event('change'));
      await fixture.whenStable();
      return words(page.querySelector('#logo-err'));
    };

    expect(await choose(new File(['<svg/>'], 'riverton-logo.svg', { type: 'image/svg+xml' }))).toBe('riverton-logo.svg is an SVG, and exports never embed SVG. Save it as a PNG (about 600 px wide) and upload that.');
    expect(await choose(new File([new Uint8Array(1024 * 1024 + 1)], 'big.png', { type: 'image/png' }))).toBe('big.png is 1.0 MB; a logo can be up to 1 MB. Save a smaller copy, about 600 px wide, and upload that.');
    http.expectNone(`${URL}/logo`);
  });

  it('shows why the API refused a logo', async () => {
    const { fixture, page } = await open();
    const input = page.querySelector<HTMLInputElement>('input[type="file"]')!;
    Object.defineProperty(input, 'files', { value: [new File(['x'], 'wide.png', { type: 'image/png' })], configurable: true });

    input.dispatchEvent(new Event('change'));
    http.expectOne(`${URL}/logo`).flush({ errors: { file: ['The logo is 9,000 × 200 pixels; it can be up to 2,000 a side. Save a smaller copy, about 600 px wide, and upload that.'] } }, { status: 400, statusText: 'Bad Request' });
    await vi.waitFor(() => expect(words(page.querySelector('#logo-err'))).toBe('The logo is 9,000 × 200 pixels; it can be up to 2,000 a side. Save a smaller copy, about 600 px wide, and upload that.'));
    await fixture.whenStable();
    expect(page.querySelector('.logo__name')).toBeNull();
  });

  it('puts the default theme back in the form, to be saved', async () => {
    const { fixture, page } = await open(saved({ organizationName: 'Riverton County IT', accent: '#1F7A5A' }));

    page.querySelector<HTMLButtonElement>('.savebar .btn:not([type="submit"])')!.click();
    await fixture.whenStable();

    expect(page.querySelector<HTMLInputElement>('#org')!.value).toBe('');
    expect(page.querySelector<HTMLInputElement>('#hex')!.value).toBe('#111B27');
    expect(words(page.querySelector('.savebar__status'))).toBe('Unsaved changes');
    expect(toasts).toEqual(['Default theme in the form. Save to use it.']);
    expect(page.querySelector<HTMLButtonElement>('.savebar .btn:not([type="submit"])')!.disabled).toBe(true);
  });

  it('says when someone else saved first, and loads theirs on request', async () => {
    const { fixture, page } = await open();
    type(page, '#org', 'Riverton County IT');

    page.querySelector<HTMLButtonElement>('button[type="submit"]')!.click();
    http.expectOne({ method: 'PUT', url: URL }).flush({ title: 'Someone else changed the export theme. Reload it and try again.', currentVersion: 4 }, { status: 409, statusText: 'Conflict' });
    await fixture.whenStable();

    expect(words(page.querySelector('.notice--err'))).toBe('Not saved The theme wasn’t saved. Someone else changed the export theme. Reload it and try again. Load the saved theme');
    page.querySelector<HTMLButtonElement>('.notice--err .btn')!.click();
    http.expectOne(URL).flush(saved({ organizationName: 'Harbor County', version: 4 }));
    await fixture.whenStable();
    expect(page.querySelector<HTMLInputElement>('#org')!.value).toBe('Harbor County');
  });
});
