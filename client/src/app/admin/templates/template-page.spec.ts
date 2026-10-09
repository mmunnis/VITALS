import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import type { MeResponse, TemplateEditor } from '../../api/types';
import { AuthService } from '../../auth/auth.service';
import { provideFieldTypes } from '../../fields/field-types';
import { CLOCK } from '../../shared/dates';
import { LookupsService } from '../../shared/lookups.service';
import { ToastService } from '../../shared/toast.service';
import { supportDialogs, words } from '../../testing';
import { MARCUS, NOW } from '../testing';
import { SAVE_DELAY_MS } from './draft-store';
import { TemplatePage } from './template-page';
import { editorOf } from './testing';

describe('TemplatePage', () => {
  const user = signal<MeResponse | null>(MARCUS);
  const show = vi.fn();
  let http: HttpTestingController;
  const id = editorOf().template.id;
  const url = `/api/v1/templates/${id}/draft`;

  beforeEach(() => {
    supportDialogs();
    show.mockClear();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        provideFieldTypes(),
        { provide: CLOCK, useValue: () => NOW },
        { provide: AuthService, useValue: { user } },
        { provide: ToastService, useValue: { show } },
        { provide: LookupsService, useValue: { values: () => [], label: () => null } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  async function settle(fixture: ComponentFixture<unknown>): Promise<void> {
    await new Promise((resolve) => setTimeout(resolve, 0));
    TestBed.tick();
    await fixture.whenStable();
  }

  async function render(editor: TemplateEditor = editorOf(), view?: string) {
    const fixture = TestBed.createComponent(TemplatePage);
    fixture.componentRef.setInput('id', id);
    if (view) {
      fixture.componentRef.setInput('view', view);
    }

    TestBed.tick();
    http.expectOne({ method: 'GET', url }).flush(editor);
    await settle(fixture);
    return { fixture, page: fixture.nativeElement as HTMLElement };
  }

  /** Lets the draft save itself, and answers. */
  async function saves(fixture: ComponentFixture<unknown>, answer: TemplateEditor = editorOf({ stamp: 'stamp-2' })) {
    await new Promise((resolve) => setTimeout(resolve, SAVE_DELAY_MS + 50));
    const request = http.expectOne({ method: 'PUT', url });
    request.flush(answer);
    await settle(fixture);
    return request.request.body as { sections: { key: string; title: string }[]; fields: { key: string; section: string; order: number }[] };
  }

  const sections = (page: HTMLElement) => [...page.querySelectorAll('app-template-section')].map((s) => words(s.querySelector('.tsec__title')));
  const rows = (page: HTMLElement, key: string) => [...page.querySelectorAll(`#sec-${key} app-field-row`)].map((r) => words(r.querySelector('.frow__btn')));

  it('shows the draft’s head, its sections and fields with their marks, and a removed field held in place', async () => {
    const { page } = await render();

    expect(words(page.querySelector('app-template-head'))).toBe(
      'v 3 v 4 Published Draft Template for systems · VND Vended System Version 3 published Jun 12, 2026 by Sam Whitaker 7 systems use it, 2 on an older version Draft started Oct 1 by you Name and description View Fields Preview Records 7',
    );
    expect(sections(page)).toEqual(['01 Overview Core 1', '02 Environments Core 1', '03 Support contacts Core 1', '04 Vendor 3', '05 License and contract 1']);
    expect(rows(page, 'vendor')).toEqual([
      'Vendor name Text , key vendorName',
      'Escalation path Text , key escalationNotes was “Escalation notes” Changed',
      'Escalation contacts List of contacts , key escalationContacts New',
    ]);
    expect(words(page.querySelector('#sec-license app-gone-row'))).toBe('TXT Notes Removed in this draft Records keep their values, as fields of their own Put back Notes');
    expect(words(page.querySelector('app-draft-bar .draftst'))).toBe('v 4 Draft · saved today at 14:30 · started from v3');
    expect(words(page.querySelector('app-draft-bar .dirtychip'))).toBe('4 changes since v3');
    expect(page.querySelector('.tsec__end')).not.toBeNull();
  });

  it('moves a field and a section, says where it went, and saves the draft', async () => {
    const { fixture, page } = await render();

    page.querySelector<HTMLButtonElement>('[data-id="f:vendorName"] [data-mv="1"]')!.click();
    await settle(fixture);
    expect(rows(page, 'vendor')[0]).toContain('Escalation path');
    expect(words(page.querySelector('[aria-live]'))).toBe('Moved Vendor name to position 2 of 3 in Vendor.');
    expect(words(page.querySelector('app-draft-bar .saving'))).toBe('Saving the draft…');

    page.querySelector<HTMLButtonElement>('#sec-license [data-smv="-1"]')!.click();
    await settle(fixture);
    expect(sections(page)[3]).toBe('04 License and contract 1');
    expect(document.activeElement).toBe(page.querySelector('#sec-license [data-smv="-1"]'));

    const body = await saves(fixture);
    expect(body.sections.map((s) => s.key)).toEqual(['overview', 'environments', 'supportContacts', 'license', 'vendor']);
    expect(body.fields.filter((f) => f.section === 'vendor').map((f) => [f.key, f.order])).toEqual([['escalationNotes', 10], ['vendorName', 20], ['escalationContacts', 30]]);
  });

  it('adds, renames and removes a section, and puts a removed field back', async () => {
    const { fixture, page } = await render();

    [...page.querySelectorAll<HTMLButtonElement>('.addfield')].at(-1)!.click();
    await settle(fixture);
    const title = page.querySelector<HTMLInputElement>('#st-section')!;
    expect(document.activeElement).toBe(title);
    title.value = 'Operations';
    title.dispatchEvent(new Event('input'));
    title.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
    await settle(fixture);
    expect(sections(page).at(-1)).toBe('06 Operations New 0');

    page.querySelector<HTMLButtonElement>('#sec-vendor .tsec__end [aria-disabled]')!.click();
    expect(show).toHaveBeenCalledWith('Move or remove its 3 fields first: a section is removed only when it’s empty.');
    page.querySelector<HTMLButtonElement>('#sec-section .tsec__end button:last-child')!.click();
    await settle(fixture);
    expect(sections(page)).toHaveLength(5);
    expect(show).toHaveBeenCalledWith('Operations removed.');

    page.querySelector<HTMLButtonElement>('#sec-license app-gone-row button')!.click();
    await settle(fixture);
    expect(rows(page, 'license')).toEqual(['License count Number , key licenseCount Changed', 'Notes Text , key licenseNotes']);
    expect(show).toHaveBeenCalledWith('Notes is back, as it was in v3.');
    await saves(fixture);
  });

  it('shows the published version read-only until Edit template starts a draft', async () => {
    const { fixture, page } = await render(editorOf({ draft: null }));

    expect(words(page.querySelector('.tintro'))).toBe('Version 3, as records made with it show it.');
    expect(page.querySelector('.tsec__end')).toBeNull();
    expect(page.querySelector<HTMLButtonElement>('[data-mv="1"]')!.disabled).toBe(true);
    expect(words(page.querySelector('app-draft-bar'))).toBe('Version 3 is published. Changes go into a draft that only Administrators see. Edit template');

    page.querySelector<HTMLButtonElement>('app-draft-bar .btn--primary')!.click();
    const request = http.expectOne({ method: 'PUT', url });
    expect(request.request.body).toMatchObject({ concurrencyStamp: null, baseVersion: 3 });
    request.flush(editorOf());
    await settle(fixture);

    expect(show).toHaveBeenCalledWith('Draft started. It saves itself as you go; only Administrators see it.');
    expect(page.querySelector('.tsec__end')).not.toBeNull();
  });

  it('says someone else changed the draft, keeps the changes and reloads theirs', async () => {
    const { fixture, page } = await render();
    page.querySelector<HTMLButtonElement>('[data-id="f:vendorName"] [data-mv="1"]')!.click();
    await new Promise((resolve) => setTimeout(resolve, SAVE_DELAY_MS + 50));
    http.expectOne({ method: 'PUT', url }).flush({ title: 'Sam Whitaker changed this draft…', currentConcurrencyStamp: 'stamp-9' }, { status: 409, statusText: 'Conflict' });
    await settle(fixture);
    const theirs = editorOf({ stamp: 'stamp-9' });
    http.expectOne({ method: 'GET', url }).flush({ ...theirs, draft: { ...theirs.draft!, updatedBy: 'Sam Whitaker', updatedAt: new Date(2026, 9, 3, 14, 36).toISOString() } });
    await settle(fixture);

    expect(words(page.querySelector('#conflict-n h2'))).toBe('Sam Whitaker changed this draft at 14:36');
    expect(words(page.querySelector('app-draft-bar .savebar__status'))).toContain('Not saved Sam Whitaker changed the draft, today at 14:36');
    page.querySelector<HTMLButtonElement>('#conflict-n .btn')!.click();
    await settle(fixture);

    expect(page.querySelector('#conflict-n')).toBeNull();
    expect(rows(page, 'vendor')[0]).toContain('Vendor name');
    expect(document.activeElement?.id).toBe('t-title');
  });

  it('shows the problems instead of reviewing, and reviews a draft without any', async () => {
    const problems = [{ path: 'fields[6].settings.min', message: 'The minimum must not be greater than the maximum.' }];
    const { fixture, page } = await render(editorOf({ problems }));
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);

    expect(words(page.querySelector('[data-id="f:licenseCount"] .ferror'))).toBe('The minimum must not be greater than the maximum.');
    page.querySelector<HTMLButtonElement>('app-draft-bar .btn--primary')!.click();
    await settle(fixture);

    expect(navigate).not.toHaveBeenCalled();
    expect(words(page.querySelector('#problems-n'))).toBe(
      '1 To fix 1 problem to fix before you can publish The draft is saved as it is, problems and all, so you can come back to it. License and contract › License count › Smallest The minimum must not be greater than the maximum.',
    );
    expect(document.activeElement?.id).toBe('problems-n');

    fixture.destroy();
    const clean = await render();
    clean.page.querySelector<HTMLButtonElement>('app-draft-bar .btn--primary')!.click();
    await settle(clean.fixture);
    expect(navigate).toHaveBeenCalledWith(['/admin/templates', id, 'publish']);
  });

  it('discards the draft after saying what it throws away', async () => {
    const { fixture, page } = await render();
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    page.querySelector<HTMLButtonElement>('app-draft-bar .btn--danger')!.click();
    await settle(fixture);
    const dialog = page.querySelector('app-discard-dialog dialog')!;

    expect(words(dialog.querySelector('.modal__body'))).toBe(
      'This throws away its 4 changes. Version 3 stays as it is, and no record is affected. Vendor Escalation path: renamed from “Escalation notes”, text settings Vendor Escalation contacts: added License and contract License count: number settings License and contract Notes: removed Discarding is recorded in the audit log.',
    );
    expect(document.activeElement).toBe(dialog.querySelector('[data-keep]'));
    dialog.querySelector<HTMLButtonElement>('[type=submit]')!.click();
    await settle(fixture);
    const request = http.expectOne((r) => r.method === 'DELETE' && r.url === url);
    expect(request.request.params.get('concurrencyStamp')).toBe('stamp-1');
    request.flush(null);
    await settle(fixture);

    expect(show).toHaveBeenCalledWith('Draft discarded. Vended System is at version 3, with no draft.');
    expect(navigate).toHaveBeenCalledWith(['/admin/templates']);
  });

  it('changes the name and description at once, keeping the draft’s changes', async () => {
    const { fixture, page } = await render();
    page.querySelector<HTMLButtonElement>('[data-id="f:vendorName"] [data-mv="1"]')!.click();
    await settle(fixture);
    page.querySelector<HTMLButtonElement>('app-template-head .btn--quiet')!.click();
    await settle(fixture);
    const dialog = page.querySelector('app-details-dialog dialog')!;
    const name = dialog.querySelector<HTMLInputElement>('#td-name')!;
    expect(name.value).toBe('Vended System');

    name.value = 'Bought System';
    name.dispatchEvent(new Event('input'));
    dialog.querySelector<HTMLButtonElement>('[type=submit]')!.click();
    const request = http.expectOne({ method: 'PUT', url: `/api/v1/templates/${id}/details` });
    expect(request.request.body).toEqual({ name: 'Bought System', description: 'A system a vendor builds and supports: vendor, contract and license details.' });
    request.flush({ ...editorOf().template, name: 'Bought System', updatedAt: NOW.toISOString(), updatedBy: 'Marcus Lee' });
    await settle(fixture);

    expect(words(page.querySelector('h1'))).toBe('Bought System');
    expect(rows(page, 'vendor')[0]).toContain('Escalation path');
    await saves(fixture);
  });

  it('moves along the views with the arrow keys', async () => {
    const { fixture, page } = await render();
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const fields = page.querySelector<HTMLButtonElement>('#tab-fields')!;
    expect(fields.getAttribute('aria-selected')).toBe('true');

    fields.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowLeft', bubbles: true }));
    await settle(fixture);

    expect(navigate).toHaveBeenCalledWith([], { queryParams: { view: 'records' }, queryParamsHandling: 'merge', replaceUrl: true });
  });

  it('tries again after the template didn’t load', async () => {
    const fixture = TestBed.createComponent(TemplatePage);
    fixture.componentRef.setInput('id', id);
    TestBed.tick();
    http.expectOne({ method: 'GET', url }).flush({ title: 'Boom' }, { status: 500, statusText: 'Server Error' });
    await settle(fixture);
    const page = fixture.nativeElement as HTMLElement;
    expect(words(page.querySelector('h1'))).toBe('The template didn’t load');

    page.querySelector<HTMLButtonElement>('[role=alert] .btn')!.click();
    TestBed.tick();
    http.expectOne({ method: 'GET', url }).flush(editorOf());
    await settle(fixture);
    expect(words(page.querySelector('h1'))).toBe('Vended System');
  });

  it('says an archived template can’t be changed, and a missing one doesn’t exist', async () => {
    const { page } = await render(editorOf({ template: { isArchived: true, archivedAt: new Date(2026, 3, 2).toISOString(), archivedBy: 'Sam Whitaker' } }));

    expect(words(page.querySelector('app-draft-notices .notice__txt h2'))).toBe('Archived Apr 2, 2026 by Sam Whitaker');
    expect(page.querySelector('.tsec__end')).toBeNull();
    expect(page.querySelector('app-template-head .btn--quiet')).toBeNull();
    expect(words(page.querySelector('app-draft-bar'))).toBe('Archived: restore it on the Templates page to change it.');

    const fixture = TestBed.createComponent(TemplatePage);
    fixture.componentRef.setInput('id', id);
    TestBed.tick();
    http.expectOne({ method: 'GET', url }).flush({ title: 'This template does not exist.' }, { status: 404, statusText: 'Not Found' });
    await settle(fixture);
    expect(words(fixture.nativeElement.querySelector('h1'))).toBe('This template doesn’t exist');
  });
});
