import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import type { MeResponse, TemplateEditor } from '../../api/types';
import { AuthService } from '../../auth/auth.service';
import { provideFieldTypes } from '../../fields/field-types';
import { PreferencesService } from '../../preferences/preferences.service';
import { FIXED_UPLOAD_LIMITS } from '../../records/testing';
import { CLOCK } from '../../shared/dates';
import { Handover } from '../../shared/handover';
import { LookupsService } from '../../shared/lookups.service';
import { ToastService } from '../../shared/toast.service';
import { supportDialogs, words } from '../../testing';
import { MARCUS, NOW } from '../testing';
import { SAVE_DELAY_MS } from './draft-store';
import { TemplatePage } from './template-page';
import { editorOf, templateRecord, templateRecords } from './testing';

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
        FIXED_UPLOAD_LIMITS,
        { provide: PreferencesService, useValue: { pageSize: (_list: string, fallback: number) => fallback, setPageSize: vi.fn() } },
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

  describe('a field’s settings', () => {
    async function chosen(key: string, editor?: TemplateEditor) {
      const rendered = await render(editor);
      rendered.page.querySelector<HTMLButtonElement>(`[data-id="${key}"] .frow__btn`)!.click();
      await settle(rendered.fixture);
      return { ...rendered, panel: rendered.page.querySelector<HTMLElement>('app-field-panel')! };
    }

    function type(panel: HTMLElement, selector: string, value: string): void {
      const box = panel.querySelector<HTMLInputElement | HTMLTextAreaElement>(selector)!;
      box.value = value;
      box.dispatchEvent(new Event('input'));
    }

    it('opens a published field’s settings with its key and type fixed', async () => {
      const { page, panel } = await chosen('f:escalationNotes');

      expect(words(panel.querySelector('.plate__strip'))).toBe('Field settings Vendor · 2 of 3');
      expect(words(panel.querySelector('.fpanel__head'))).toBe('TXT Escalation path Text · in Vendor');
      expect(document.activeElement?.id).toBe('fp-title');
      expect(words(panel.querySelector('#p-label-was'))).toBe('Was “Escalation notes” in v3. Records show the new label once they take the update.');
      expect(words(panel.querySelector('.pair'))).toBe('Key escalationNotes Type TXT Text');
      expect(words(panel.querySelector('.keylock'))).toBe('Both fixed since version 1 published this field: records store their values under the key. To change the type, remove the field and add a new one.');
      expect(words(panel.querySelector('.fpanel__foot'))).toBe('Records keep its values as fields of their own. Remove field');
      expect(page.querySelector('[data-id="f:escalationNotes"]')!.classList.contains('is-sel')).toBe(true);
    });

    it('says why a core field stays, and keeps its section', async () => {
      const { panel } = await chosen('f:environments');

      expect(words(panel.querySelector('.coreline'))).toBe(
        'A core field. Every template has it, so search, the on-call summary and the dashboard can rely on it. You can relabel it and change its help and which columns its servers show; it can’t be removed, retyped or moved out of Environments.',
      );
      expect(panel.querySelector('#p-section')).toBeNull();
      expect(words(panel.querySelector('.fpanel__foot'))).toBe('Core fields can’t be removed.');
    });

    it('keeps a core field’s key when it is relabelled, even before anything is published', async () => {
      const { fixture, panel } = await chosen('f:longDescription', { ...editorOf(), publishedFields: [] });
      type(panel, '#p-label', 'Overview text');
      await settle(fixture);

      const body = await saves(fixture);
      expect(body.fields.find((f) => f.section === 'overview')).toMatchObject({ key: 'longDescription', label: 'Overview text' });
    });

    it('won’t review while a new field has a key another field has, or a published version had', async () => {
      const { fixture, page, panel } = await chosen('f:escalationContacts');
      const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
      type(panel, '#p-key', 'licenseNotes');
      await settle(fixture);
      await saves(fixture);

      page.querySelector<HTMLButtonElement>('app-draft-bar .btn--primary')!.click();
      await settle(fixture);
      expect(navigate).not.toHaveBeenCalled();
      expect(show).toHaveBeenCalledWith('Escalation contacts’s key is taken. Choose another before publishing.');
      expect(document.activeElement?.id).toBe('p-key');
    });

    it('lets a new field’s key follow its label until it is typed, and saves the change', async () => {
      const { fixture, page, panel } = await chosen('f:escalationContacts');
      expect(words(panel.querySelector('.affix__end'))).toBe('From the label');

      type(panel, '#p-label', 'Account team');
      await settle(fixture);
      expect(panel.querySelector<HTMLInputElement>('#p-key')!.value).toBe('accountTeam');
      expect(words(page.querySelector('[data-id="f:escalationContacts"] .frow__label'))).toBe('Account team');

      type(panel, '#p-key', 'vendorName');
      await settle(fixture);
      expect(words(panel.querySelector('.affix__end'))).toBe('Edited');
      expect(words(panel.querySelector('#p-key-err'))).toBe('Another field has this key, or a published version had it. Choose another.');
      panel.querySelector<HTMLButtonElement>('#p-key-h .linkbtn')!.click();
      await settle(fixture);
      expect(panel.querySelector<HTMLInputElement>('#p-key')!.value).toBe('accountTeam');

      type(panel, '#p-help', 'Who to call at the vendor.');
      panel.querySelector<HTMLInputElement>('#p-req')!.click();
      await settle(fixture);
      const body = await saves(fixture);
      expect(body.fields.find((f) => f.key === 'accountTeam')).toMatchObject({ label: 'Account team', help: 'Who to call at the vendor.', required: true });
    });

    it('moves a field to another section and shows the draft’s problems on its inputs', async () => {
      const problems = [{ path: 'fields[4].label', message: 'Enter a label.' }];
      const { fixture, page, panel } = await chosen('f:escalationNotes', editorOf({ problems }));
      expect(words(panel.querySelector('#p-label-err'))).toBe('Enter a label.');
      expect(panel.querySelector('#p-label')!.getAttribute('aria-invalid')).toBe('true');

      const select = panel.querySelector<HTMLSelectElement>('#p-section')!;
      select.value = 'license';
      select.dispatchEvent(new Event('change'));
      await settle(fixture);

      expect(rows(page, 'license').map((r) => r.split(' ,')[0])).toEqual(['License count Number', 'Escalation path Text']);
      expect(show).toHaveBeenCalledWith('Escalation path moved to the end of License and contract.');
      await saves(fixture);
    });

    it('removes a published field into a hatched row, and a new one altogether', async () => {
      const { fixture, page, panel } = await chosen('f:vendorName');
      panel.querySelector<HTMLButtonElement>('.fpanel__foot .btn--danger')!.click();
      await settle(fixture);

      expect(show).toHaveBeenCalledWith('Vendor name will be removed when you publish. Records keep their values.');
      expect(words(page.querySelector('#sec-vendor app-gone-row .gone__label'))).toBe('Vendor name');
      expect(page.querySelector('[data-id="f:escalationNotes"]')!.classList.contains('is-sel')).toBe(true);

      page.querySelector<HTMLButtonElement>('[data-id="f:escalationContacts"] .frow__btn')!.click();
      await settle(fixture);
      page.querySelector<HTMLButtonElement>('app-field-panel .fpanel__foot .btn--danger')!.click();
      await settle(fixture);
      expect(show).toHaveBeenCalledWith('Escalation contacts removed.');
      expect(page.querySelectorAll('#sec-vendor app-gone-row')).toHaveLength(1);
      await saves(fixture);
    });
  });

  describe('Add field', () => {
    it('adds a field of a chosen type to a section, its key from its label', async () => {
      const { fixture, page } = await render();
      page.querySelector<HTMLButtonElement>('#sec-vendor .addfield')!.click();
      await settle(fixture);
      const dialog = page.querySelector('app-field-dialog dialog')!;
      expect(words(dialog.querySelector('h2'))).toBe('Add field to Vendor');
      expect(words(dialog.querySelector('#af-lede'))).toBe('The field goes into the draft. Records get it when you publish version 4 and each record’s editor accepts the update.');
      expect([...dialog.querySelectorAll('.type__name')].map((t) => words(t))).toEqual([
        'Text', 'Rich text', 'Number', 'Date', 'Checkbox', 'Link', 'IP address', 'Host name', 'Contact', 'Server', 'Secret', 'Certificate', 'Attachment', 'List', 'Table', 'Link to a system', 'External reference',
      ]);

      [...dialog.querySelectorAll<HTMLButtonElement>('.type')].find((b) => words(b.querySelector('.type__name')) === 'List')!.click();
      await settle(fixture);
      dialog.querySelector<HTMLButtonElement>('[type=submit]')!.click();
      await settle(fixture);
      expect(words(dialog.querySelector('#af-label-err'))).toBe('Enter a label.');

      const label = dialog.querySelector<HTMLInputElement>('#af-label')!;
      label.value = 'Account team';
      label.dispatchEvent(new Event('input'));
      await settle(fixture);
      expect(dialog.querySelector<HTMLInputElement>('#af-key')!.value).toBe('accountTeam');
      const key = dialog.querySelector<HTMLInputElement>('#af-key')!;
      key.value = 'licenseNotes';
      key.dispatchEvent(new Event('input'));
      await settle(fixture);
      expect(words(dialog.querySelector('#af-key-err'))).toBe('Another field has this key, or a published version had it. Choose another.');
      key.value = 'accountTeam';
      key.dispatchEvent(new Event('input'));
      dialog.querySelector<HTMLButtonElement>('[type=submit]')!.click();
      await settle(fixture);
      expect(words(dialog.querySelector('#af-item-err'))).toBe('Choose the type of item this list holds.');
      const item = dialog.querySelector<HTMLSelectElement>('#af-item')!;
      item.value = 'contact';
      item.dispatchEvent(new Event('change'));
      dialog.querySelector<HTMLButtonElement>('[type=submit]')!.click();
      await settle(fixture);

      expect(show).toHaveBeenCalledWith('Account team added to Vendor.');
      expect(rows(page, 'vendor').at(-1)).toBe('Account team List of contacts , key accountTeam New');
      expect(words(page.querySelector('app-field-panel h2'))).toBe('Account team');
      const body = await saves(fixture);
      expect(body.fields.find((f) => f.key === 'accountTeam')).toMatchObject({ section: 'vendor', type: 'list', settings: { itemType: 'contact' } });
    });

    it('adds a table with its columns, and changes a new field’s type', async () => {
      const { fixture, page } = await render();
      page.querySelector<HTMLButtonElement>('#sec-license .addfield')!.click();
      await settle(fixture);
      const dialog = page.querySelector('app-field-dialog dialog')!;
      [...dialog.querySelectorAll<HTMLButtonElement>('.type')].find((b) => words(b.querySelector('.type__name')) === 'Table')!.click();
      await settle(fixture);
      const label = dialog.querySelector<HTMLInputElement>('#af-label')!;
      label.value = 'License entitlements';
      label.dispatchEvent(new Event('input'));
      const column = dialog.querySelector<HTMLInputElement>('.cols input')!;
      column.value = 'Module';
      column.dispatchEvent(new Event('input'));
      dialog.querySelector<HTMLButtonElement>('[type=submit]')!.click();
      await settle(fixture);
      const body = await saves(fixture);
      expect(body.fields.find((f) => f.key === 'licenseEntitlements')).toMatchObject({ type: 'table', settings: { columns: [{ key: 'module', label: 'Module', type: 'text' }] } });

      page.querySelector<HTMLButtonElement>('app-field-panel #p-type-l + .fixed + .help .linkbtn')!.click();
      await settle(fixture);
      const retype = page.querySelector('app-field-dialog dialog')!;
      expect(words(retype.querySelector('h2'))).toBe('Choose another type for License entitlements');
      [...retype.querySelectorAll<HTMLButtonElement>('.type')].find((b) => words(b.querySelector('.type__name')) === 'List')!.click();
      await settle(fixture);

      expect(show).toHaveBeenCalledWith('License entitlements is now a list.');
      expect(rows(page, 'license').at(-1)).toBe('License entitlements List of contacts , key licenseEntitlements New');
      await saves(fixture);
    });
  });

  it('says a version was just published, and starts a new draft from the notice', async () => {
    TestBed.inject(Handover).give(id, 'published', { from: 3, to: 4 });
    const { fixture, page } = await render(editorOf({ draft: null, template: { currentVersion: 4, records: [{ version: 3, records: 5 }, { version: 2, records: 2 }] } }));

    expect(words(page.querySelector('#published-n'))).toBe(
      '3 4 Published Version 4 of Vended System is published New Vended Systems start from it. The 7 systems below are on older versions; each shows “Review template update” until its editor accepts it. Nothing on them has changed yet. Start a new draft',
    );
    expect(document.activeElement).toBe(page.querySelector('#published-n'));
    expect(page.querySelector('app-template-head .rev__v.is-filled')).not.toBeNull();

    page.querySelector<HTMLButtonElement>('#published-n .btn')!.click();
    TestBed.tick();
    http.expectOne({ method: 'PUT', url }).flush(editorOf());
    await settle(fixture);
    expect(page.querySelector('#published-n')).toBeNull();
    expect(show).toHaveBeenCalledWith('Draft started. It saves itself as you go; only Administrators see it.');
  });

  it('lists the records made with the template on Records', async () => {
    const fixture = TestBed.createComponent(TemplatePage);
    fixture.componentRef.setInput('id', id);
    fixture.componentRef.setInput('view', 'records');
    TestBed.tick();
    http.expectOne({ method: 'GET', url }).flush(editorOf());
    await new Promise((resolve) => setTimeout(resolve, 0));
    TestBed.tick();
    http.expectOne(`/api/v1/templates/${id}/records?page=1&pageSize=25&olderThan=3`).flush(templateRecords([templateRecord()], { allRecords: 7, onOlderVersions: 2 }));
    await settle(fixture);
    const page = fixture.nativeElement as HTMLElement;

    expect(page.querySelector('#view')!.getAttribute('aria-labelledby')).toBe('tab-records');
    expect(words(page.querySelector('app-template-records [role=status]'))).toBe('2 on older versions · oldest first');
    expect(words(page.querySelector('app-template-records tbody tr .rrow__name'))).toBe('Courtroom Recording');
  });

  describe('Preview', () => {
    it('shows the edit page of a new record made with the draft, its new and changed fields marked', async () => {
      const { page } = await render(editorOf(), 'preview');
      const preview = page.querySelector<HTMLElement>('app-template-preview')!;

      expect(words(preview.querySelector('.pframe__strip'))).toBe('Preview · the edit page of a new Vended System New in v4 Changed Built from the draft');
      expect(words(preview.querySelector('.phead'))).toBe('? New Vended System Vended System v4 (draft) · nothing typed here is saved');
      expect(preview.querySelector('.pframe__body')!.hasAttribute('inert')).toBe(true);
      expect([...preview.querySelectorAll('app-edit-section')].map((s) => words(s.querySelector('.fset__head')))).toEqual([
        '01 Overview', '02 Environments', '03 Support contacts', '04 Vendor', '05 License and contract',
      ]);
      expect(words(preview.querySelector('#w-escalationNotes app-field-marks'))).toBe('Changed');
      expect(words(preview.querySelector('#w-escalationContacts app-field-marks'))).toBe('New in v4');
      expect(preview.querySelector('#w-vendorName app-field-marks .addmark, #w-vendorName app-field-marks .edited')).toBeNull();
      expect([...preview.querySelectorAll('.poutline li')].map((l) => words(l))).toEqual([
        '01 Overview 1', '02 Environments 1', '03 Support contacts 1', '04 Vendor 3 · 1 new', '05 License and contract 1',
      ]);
    });

    it('draws the chosen field as the edit page will, live as it changes, and outlines it in Preview', async () => {
      const { fixture, page } = await render();
      page.querySelector<HTMLButtonElement>('[data-id="f:licenseCount"] .frow__btn')!.click();
      await settle(fixture);
      const preview = page.querySelector<HTMLElement>('app-field-preview')!;
      expect(words(preview.querySelector('.k'))).toBe('On the edit page Live');
      expect(preview.querySelector('.win')!.getAttribute('aria-hidden')).toBe('true');
      expect(words(preview.querySelector('app-field-editor label'))).toBe('License count');
      expect(preview.querySelector('app-field-editor input')).not.toBeNull();

      const label = page.querySelector<HTMLInputElement>('app-field-panel #p-label')!;
      label.value = 'Seats';
      label.dispatchEvent(new Event('input'));
      await settle(fixture);
      expect(words(preview.querySelector('app-field-editor label'))).toBe('Seats');
      await saves(fixture);

      fixture.componentRef.setInput('view', 'preview');
      await settle(fixture);
      expect([...page.querySelectorAll('app-template-preview .is-previewed')].map((f) => f.id)).toEqual(['w-licenseCount']);
    });
  });
});
