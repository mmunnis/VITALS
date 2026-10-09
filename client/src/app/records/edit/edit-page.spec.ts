import { HttpTestingController, type TestRequest } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Title } from '@angular/platform-browser';
import { Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import type { RecordResponse } from '../../api/types';
import { typeInto } from '../../fields/editors/testing';
import { Handover } from '../../shared/handover';
import { supportDialogs, words } from '../../testing';
import { FEED_ID, HARBOR_ID, SFTP_SECRET_ID, feed, harbor } from '../testing';
import { UploadQueue } from '../attachments/uploads';
import { editPageProviders, editUser, openEditPage, shownToasts } from './testing';

const attachmentOf = (fileName: string) => ({
  id: '0199b1a0-0000-7000-8000-0000000000f1', recordId: HARBOR_ID, fileName, contentType: 'application/pdf', sizeBytes: 1, sha256: 'x', inline: false, uploadedAt: '2026-10-06T12:00:00Z', uploadedBy: 'Marcus Lee',
});

/** Harbor HR as the API sends it: its own Operations section is in its layout and its definitions alike. */
function harborHr(overrides: Partial<RecordResponse> = {}): RecordResponse {
  return harbor({
    extraSections: [{ key: 'operations', title: 'Operations', order: 90 }],
    extraFields: [{ key: 'maintenanceWindow', section: 'operations', label: 'Maintenance window', type: 'text', settings: null, help: null, required: false, order: 10, pinned: false }],
    ...overrides,
  });
}

describe('EditPage', () => {
  let http: HttpTestingController;
  let harness: RouterTestingHarness;

  beforeEach(async () => {
    supportDialogs();
    TestBed.configureTestingModule({ providers: editPageProviders() });
    http = TestBed.inject(HttpTestingController);
    harness = await RouterTestingHarness.create();
  });

  afterEach(() => http.verify());

  function button(page: HTMLElement, name: string): HTMLButtonElement {
    return [...page.querySelectorAll<HTMLButtonElement>('button')].find((b) => words(b) === name)!;
  }

  it('shows the whole record as a form: Identity, then every section with its fields, empty ones included', async () => {
    const page = await openEditPage(harness, harborHr());

    expect(TestBed.inject(Title).getTitle()).toBe('Editing Harbor HR · VITALS');
    expect(words(page.querySelector('.crumbs'))).toBe('Systems Harbor HR Edit');
    expect(words(page.querySelector('.edit-head'))).toBe('A Editing Harbor HR Template: Vended System (v1) · 1 field added to this record View record');
    expect([...page.querySelectorAll('.fset .rsec__title')].map((h) => h.textContent?.trim())).toEqual([
      'Identity', 'Overview', 'Environments', 'Support contacts', 'Vendor', 'License and contract', 'Certificates and secrets', 'Operations',
    ]);
    expect(page.querySelector<HTMLInputElement>('#id-name')!.value).toBe('Harbor HR');
    expect(page.querySelector<HTMLInputElement>('#id-aliases')!.value).toBe('HRIS, Harbor');
    expect(page.querySelector<HTMLInputElement>('#w-column-classCode input[aria-label="Class A, reviewed every 90 days"]')!.checked).toBe(true);
    expect(words(page.querySelector('#w-column-ownerName'))).toBe('Owner DW Dana Whitfield dana.whitfield@riverton.example Change');
    expect(page.querySelector<HTMLInputElement>('#w-renewalDate input')!.value).toBe('');
    expect(words(page.querySelector('#es-environments .fset__head'))).toBe('03 Environments');
    expect(page.querySelector('#es-operations')!.classList).toContain('fset--local');
    expect(words(page.querySelector('#es-operations .fset__desc'))).toBe('Not part of the Vended System template. Other records don’t get these fields.');
    expect([...page.querySelectorAll('.outline li')].map((li) => words(li))).toEqual([
      '01 Identity OK', '02 Overview OK', '03 Environments OK', '04 Support contacts OK', '05 Vendor OK', '06 License and contract Empty', '07 Certificates and secrets OK', '08 Operations OK',
    ]);
    expect(words(page.querySelector('.savebar__status'))).toBe('No unsaved changes Last saved 3 days ago by Marcus Lee');
  });

  it('marks what changed: the field, its section, the outline and the unsaved changes', async () => {
    const page = await openEditPage(harness, harborHr());
    typeInto(page.querySelector('#w-vendorName input')!, 'Northwind');
    await harness.fixture.whenStable();

    expect(words(page.querySelector('#w-vendorName label'))).toBe('Vendor name Edited');
    expect(words(page.querySelector('#es-vendor .fset__end'))).toBe('Edited');
    expect(words(page.querySelectorAll('.outline li')[4]!)).toBe('05 Vendor Edited');
    expect(words(page.querySelector('.savebar__status'))).toBe('1 unsaved change Last saved 3 days ago by Marcus Lee');

    const chip = page.querySelector<HTMLButtonElement>('.dirtychip')!;
    chip.click();
    await harness.fixture.whenStable();
    expect(chip.getAttribute('aria-expanded')).toBe('true');
    expect(words(page.querySelector('#changes'))).toBe('Vendor Vendor name');
  });

  it('saves the whole record and opens its page', async () => {
    const page = await openEditPage(harness, harborHr());
    typeInto(page.querySelector('#w-vendorName input')!, 'Northwind');
    button(page, 'Save changes').click();

    const put = await vi.waitFor(() => http.expectOne({ method: 'PUT', url: `/api/v1/systems/${HARBOR_ID}` }));
    expect(put.request.body).toMatchObject({ name: 'Harbor HR', classCode: 'A', concurrencyStamp: 'stamp', values: expect.objectContaining({ vendorName: 'Northwind' }) });
    put.flush(harborHr({ values: { ...harborHr().values, vendorName: 'Northwind' }, concurrencyStamp: 'stamp-2' }));
    await vi.waitFor(() => expect(TestBed.inject(Router).url).toBe(`/systems/${HARBOR_ID}`));

    expect(shownToasts).toHaveBeenCalledWith('Saved 1 change to Harbor HR.');
  });

  it('keeps what was typed while a save was on its way', async () => {
    const page = await openEditPage(harness, harborHr());
    typeInto(page.querySelector('#w-vendorName input')!, 'Northwind ');
    button(page, 'Save changes').click();
    const put = await vi.waitFor(() => http.expectOne({ method: 'PUT', url: `/api/v1/systems/${HARBOR_ID}` }));
    typeInto(page.querySelector('#w-maintenanceWindow input')!, 'Saturdays');
    put.flush(harborHr({ values: { ...harborHr().values, vendorName: 'Northwind' }, concurrencyStamp: 'stamp-2' }));
    await vi.waitFor(() => expect(shownToasts).toHaveBeenCalledWith('Saved 1 change to Harbor HR. What you typed since isn’t saved yet.'));
    await harness.fixture.whenStable();

    expect(TestBed.inject(Router).url).toBe(`/systems/${HARBOR_ID}/edit`);
    expect(page.querySelector<HTMLInputElement>('#w-maintenanceWindow input')!.value).toBe('Saturdays');
    // The value as the server saved it ("Northwind", trimmed) isn't a change.
    expect(page.querySelector<HTMLInputElement>('#w-vendorName input')!.value).toBe('Northwind');
    expect(words(page.querySelector('.savebar__status'))).toMatch(/^1 unsaved change/);
  });

  it('places the API’s problems on their fields, lists them, counts them in the outline and keeps the edits', async () => {
    const page = await openEditPage(harness, harborHr());
    typeInto(page.querySelector('#es-environments input[id$="-0-ips"]')!, '10.20.4.311');
    button(page, 'Save changes').click();
    (await vi.waitFor(() => http.expectOne({ method: 'PUT', url: `/api/v1/systems/${HARBOR_ID}` }))).flush(
      {
        title: 'One or more validation errors occurred.',
        status: 400,
        errors: { 'values.environments[s1].ips[0]': ['10.20.4.311 is not a valid IPv4 address.'], ownerEmail: ['Enter a valid email address.'] },
      },
      { status: 400, statusText: 'Bad Request' },
    );
    await harness.fixture.whenStable();

    expect(words(page.querySelector('#err-summary'))).toBe(
      '2 To fix Harbor HR wasn’t saved. 2 values need fixing. Your change is still here. Fix these values, then save again. ' +
        'Environments · row 1 IP address 10.20.4.311 is not a valid IPv4 address. Identity Owner Enter a valid email address.',
    );
    expect(document.activeElement?.id).toBe('errors-title');
    const ips = page.querySelector<HTMLInputElement>('#es-environments input[id$="-0-ips"]')!;
    expect(ips.value).toBe('10.20.4.311');
    expect(ips.getAttribute('aria-invalid')).toBe('true');
    expect(words(page.querySelectorAll('.outline li')[2]!)).toBe('03 Environments 1 error');
    expect(words(page.querySelector('#es-environments .fset__end'))).toBe('1 error');
    expect(page.querySelector('#id-owner-email')!.getAttribute('aria-invalid')).toBe('true');
    expect(words(page.querySelector('.savebar__status'))).toContain('2 errors to fix');

    page.querySelector<HTMLAnchorElement>('#err-summary .plist a')!.click();
    expect(document.activeElement).toBe(ips);

    typeInto(ips, '10.20.4.31');
    await harness.fixture.whenStable();
    expect(ips.getAttribute('aria-invalid')).toBeNull();
    expect(words(page.querySelectorAll('.outline li')[2]!)).toBe('03 Environments Edited');
    expect(words(page.querySelector('#errors-title'))).toBe('Harbor HR wasn’t saved. 1 value needs fixing.');

    // The owner's form stays open while its problem is fixed.
    const email = page.querySelector<HTMLInputElement>('#id-owner-email')!;
    typeInto(email, 'dana@riverton.example');
    await harness.fixture.whenStable();
    expect(page.querySelector('#id-owner-email')).toBe(email);
    expect(page.querySelector('#err-summary')).toBeNull();
  });

  it('drops a problem with the row it was on, and the page goes on working', async () => {
    const page = await openEditPage(harness, harborHr());
    typeInto(page.querySelector('#es-environments input[id$="-0-ips"]')!, '10.20.4.311');
    button(page, 'Save changes').click();
    (await vi.waitFor(() => http.expectOne({ method: 'PUT', url: `/api/v1/systems/${HARBOR_ID}` }))).flush(
      { title: 'One or more validation errors occurred.', status: 400, errors: { 'values.environments[s1].ips[0]': ['10.20.4.311 is not a valid IPv4 address.'] } },
      { status: 400, statusText: 'Bad Request' },
    );
    await harness.fixture.whenStable();
    expect(words(page.querySelectorAll('.outline li')[2]!)).toBe('03 Environments 1 error');

    page.querySelector<HTMLButtonElement>('#es-environments button[aria-label="Remove row 1"]')!.click();
    await harness.fixture.whenStable();

    expect(page.querySelectorAll('#es-environments tbody tr:not(.etable__notes)')).toHaveLength(1);
    expect(words(page.querySelectorAll('.outline li')[2]!)).toBe('03 Environments Edited');
    expect(page.querySelector('#err-summary')).toBeNull();
    typeInto(page.querySelector('#w-vendorName input')!, 'Northwind');
    await harness.fixture.whenStable();
    expect(words(page.querySelector('.savebar__status'))).toContain('2 unsaved changes');
  });

  it('says why a save was refused when it isn’t about a value, and keeps the edits', async () => {
    const page = await openEditPage(harness, harborHr());
    typeInto(page.querySelector('#w-vendorName input')!, 'Northwind');
    button(page, 'Save changes').click();
    (await vi.waitFor(() => http.expectOne({ method: 'PUT', url: `/api/v1/systems/${HARBOR_ID}` }))).flush(
      { title: 'This record is archived. Restore it before changing it.', status: 409 },
      { status: 409, statusText: 'Conflict' },
    );
    await harness.fixture.whenStable();

    expect(words(page.querySelector('[aria-labelledby="failure-title"]'))).toBe('Not saved Harbor HR wasn’t saved This record is archived. Restore it before changing it.');
    expect(page.querySelector<HTMLInputElement>('#w-vendorName input')!.value).toBe('Northwind');
    expect(TestBed.inject(Router).url).toBe(`/systems/${HARBOR_ID}/edit`);
  });

  it('saves nothing when nothing changed', async () => {
    const page = await openEditPage(harness, harborHr());
    button(page, 'Save changes').click();
    await harness.fixture.whenStable();

    expect(shownToasts).toHaveBeenCalledWith('There are no changes to save.');
  });

  it('waits for files on their way into an attachment field before saving', async () => {
    const page = await openEditPage(harness, harborHr());
    TestBed.inject(UploadQueue).add(HARBOR_ID, [new File(['x'], 'harbor-dr-runbook.pdf')], 'w-runbooks');
    const upload = http.expectOne({ method: 'POST', url: `/api/v1/records/${HARBOR_ID}/attachments` });
    await harness.fixture.whenStable();
    const waiting = words(page.querySelector('.savebar__status'));
    const disabled = button(page, 'Save changes').getAttribute('aria-disabled');
    button(page, 'Save changes').click();
    await harness.fixture.whenStable();

    // The file arrives, and the page reads the record's files again.
    upload.flush(attachmentOf('harbor-dr-runbook.pdf'));
    const reads: TestRequest[] = [];
    await vi
      .waitFor(() => {
        reads.push(...http.match(`/api/v1/records/${HARBOR_ID}/attachments`));
        expect(reads).toHaveLength(1);
      })
      .catch(() => undefined);
    reads.forEach((read) => read.flush([attachmentOf('harbor-dr-runbook.pdf')]));
    await harness.fixture.whenStable();

    expect(waiting).toBe('No unsaved changes Wait for 1 upload to finish, then save.');
    expect(disabled).toBe('true');
    expect(shownToasts).toHaveBeenCalledWith('Wait for 1 upload to finish, then save.');
    expect(reads).toHaveLength(1);
    expect(words(page.querySelector('.savebar__status'))).not.toContain('Wait for');
  });

  it('stores a new secret value after the record, and keeps one that wasn’t stored to try again', async () => {
    const page = await openEditPage(harness, feed(), { system: harborHr() });
    expect(words(page.querySelector('#w-column-classCode, .fset .vstate'))).toBe('A Class A, set by Harbor HR. Reviewed every 90 days.');
    expect(words(page.querySelector('.crumbs'))).toBe('Systems Harbor HR Payroll export feed Edit');

    button(page, 'Replace value').click();
    await harness.fixture.whenStable();
    typeInto(page.querySelector<HTMLInputElement>('#w-secrets input[id$="-value"]')!, 'n3w-p@ss');
    await harness.fixture.whenStable();
    expect(words(page.querySelector('.savebar__status'))).toContain('1 unsaved change');
    button(page, 'Save changes').click();

    // Only the value changed, so the record isn't saved again.
    const store = await vi.waitFor(() => http.expectOne({ method: 'PUT', url: `/api/v1/records/${FEED_ID}/secrets/secrets/${SFTP_SECRET_ID}` }));
    expect(store.request.body).toEqual({ value: 'n3w-p@ss' });
    store.flush({ title: 'The server had a problem.' }, { status: 500, statusText: 'Server Error' });
    await vi.waitFor(() => expect(page.querySelector('#notstored-title')).not.toBeNull());
    await harness.fixture.whenStable();

    expect(words(page.querySelector('[aria-labelledby="notstored-title"]'))).toBe(
      'Not stored Payroll export feed saved, but one secret value wasn’t stored The new value of svc_harbor_sftp is still on this page, not in VITALS. Try again before you leave. Go to svc_harbor_sftp',
    );
    expect(words(page.querySelector('.savebar__status'))).toMatch(/^1 secret value not stored Everything else saved at /);
    expect(page.querySelector<HTMLInputElement>('#w-secrets input[id$="-value"]')!.value).toBe('n3w-p@ss');

    [...page.querySelectorAll<HTMLButtonElement>('.savebar button')].find((b) => words(b) === 'Try again')!.click();
    (await vi.waitFor(() => http.expectOne({ method: 'PUT', url: `/api/v1/records/${FEED_ID}/secrets/secrets/${SFTP_SECRET_ID}` }))).flush(null, {
      status: 204,
      statusText: 'No Content',
    });
    await vi.waitFor(() => expect(shownToasts).toHaveBeenCalledWith('Stored the new secret value.'));
    await harness.fixture.whenStable();
    expect(words(page.querySelector('.vok'))).toBe('Stored the new value of svc_harbor_sftp just now.');
    expect(words(page.querySelector('.savebar__status'))).toMatch(/^No unsaved changes/);
  });

  it('saves the record first, then its new secret values', async () => {
    const page = await openEditPage(harness, feed(), { system: harborHr() });
    typeInto(page.querySelector('#w-protocol input')!, 'SFTP (port 2222)');
    button(page, 'Replace value').click();
    await harness.fixture.whenStable();
    typeInto(page.querySelector<HTMLInputElement>('#w-secrets input[id$="-value"]')!, 'n3w-p@ss');
    button(page, 'Save changes').click();

    const put = await vi.waitFor(() => http.expectOne({ method: 'PUT', url: `/api/v1/components/${FEED_ID}` }));
    expect(JSON.stringify(put.request.body)).not.toContain('n3w-p@ss');
    put.flush(feed({ values: { ...feed().values, protocol: 'SFTP (port 2222)' }, concurrencyStamp: 'stamp-2' }));
    (await vi.waitFor(() => http.expectOne({ method: 'PUT', url: `/api/v1/records/${FEED_ID}/secrets/secrets/${SFTP_SECRET_ID}` }))).flush(null, { status: 204, statusText: 'No Content' });
    await vi.waitFor(() => expect(TestBed.inject(Router).url).toBe(`/components/${FEED_ID}`));

    expect(shownToasts).toHaveBeenCalledWith('Saved 2 changes to Payroll export feed.');
  });

  it('won’t save a new secret value until its secret has a name', async () => {
    const page = await openEditPage(harness, feed(), { system: harborHr() });
    button(page, 'Add secret').click();
    await harness.fixture.whenStable();
    const store = [...page.querySelectorAll<HTMLInputElement>('#w-secrets input[type="checkbox"]')].at(-1)!;
    store.click();
    await harness.fixture.whenStable();
    typeInto([...page.querySelectorAll<HTMLInputElement>('#w-secrets input[id$="-value"]')].at(-1)!, 's3cret');
    await harness.fixture.whenStable();
    button(page, 'Save changes').click();
    await harness.fixture.whenStable();

    http.expectNone({ method: 'PUT' });
    expect(words(page.querySelector('#err-summary .plist'))).toBe('Certificates and secrets · row 2 Name Name this secret, so its new value has somewhere to be stored.');
    const name = [...page.querySelectorAll<HTMLInputElement>('#w-secrets input[id$="-name"]')].at(-1)!;
    expect(name.getAttribute('aria-invalid')).toBe('true');

    typeInto(name, 'svc_payroll_backup');
    button(page, 'Save changes').click();
    const put = await vi.waitFor(() => http.expectOne({ method: 'PUT', url: `/api/v1/components/${FEED_ID}` }));
    const secrets = put.request.body.values.secrets as { id: string; name: string }[];
    expect(secrets.map((secret) => secret.name)).toEqual(['svc_harbor_sftp', 'svc_payroll_backup']);
    put.flush(feed({ values: { ...feed().values, secrets }, concurrencyStamp: 'stamp-2' }));
    const value = await vi.waitFor(() => http.expectOne({ method: 'PUT', url: `/api/v1/records/${FEED_ID}/secrets/secrets/${secrets[1]!.id}` }));
    expect(value.request.body).toEqual({ value: 's3cret' });
    value.flush(null, { status: 204, statusText: 'No Content' });
    await vi.waitFor(() => expect(TestBed.inject(Router).url).toBe(`/components/${FEED_ID}`));
  });

  it('says why a record can’t be edited here: a Reader, or an archived record', async () => {
    editUser.set({ id: 'u-2', userName: 'pr', displayName: 'Priya Raman', email: null, roles: ['Reader'] });
    const page = await openEditPage(harness, harborHr());
    expect(words(page.querySelector('.regmsg__body'))).toBe('Harbor HR can’t be edited here Your role can’t edit records. Ask a VITALS administrator if you need to. View record');
    expect(page.querySelector('form')).toBeNull();
  });

  it('says an archived record can’t be edited', async () => {
    const page = await openEditPage(harness, harborHr({ isArchived: true }));
    expect(words(page.querySelector('.regmsg__body p'))).toBe('This system is archived. Restore it before changing it.');
  });

  it('says a record just created is new, and goes to its first required field', async () => {
    const fresh = harborHr({ name: 'Beacon Evidence', values: {}, createdBy: 'Marcus Lee' });
    const required = { ...fresh.layout[2]!, fields: fresh.layout[2]!.fields.map((f) => ({ ...f, required: true })) };
    const http = TestBed.inject(HttpTestingController);
    TestBed.inject(Handover).give(HARBOR_ID, 'created', true);
    void TestBed.inject(Router).navigateByUrl(`/systems/${HARBOR_ID}/edit`);
    (await vi.waitFor(() => http.expectOne(`/api/v1/systems/${HARBOR_ID}`))).flush({ ...fresh, layout: fresh.layout.map((s, i) => (i === 2 ? required : s)) });
    http.expectOne(`/api/v1/records/${HARBOR_ID}/attachments`).flush([]);
    await vi.waitFor(() => expect(harness.routeNativeElement!.querySelector('[aria-labelledby="new-title"]')).not.toBeNull());
    await harness.fixture.whenStable();
    const page = harness.routeNativeElement!;

    expect(words(page.querySelector('.edit-head'))).toBe('A New system Beacon Evidence Template: Vended System (v1) · Created just now View record');
    expect(words(page.querySelector('[aria-labelledby="new-title"]'))).toBe(
      'New Created just now New record — fill in what you know Beacon Evidence is saved, on Vended System v1. One required field is empty and marked below. ' +
        'You can save at any point; until it is filled, Beacon Evidence counts as incomplete. Go to the first required field',
    );
    expect(words(page.querySelectorAll('.outline li')[3]!)).toBe('04 Support contacts 1 to fill');
    expect(words(page.querySelector('.savebar__status'))).toBe('No unsaved changes Created just now by Marcus Lee');

    await vi.waitFor(() => expect(page.querySelector('#w-supportContacts .emptybox button')).not.toBeNull());
    button(page, 'Go to the first required field').click();
    expect(document.activeElement).toBe(page.querySelector('#w-supportContacts .emptybox button'));
  });

  it('marks the values a template update found breaking the new rules', async () => {
    const upgraded = {
      templateName: 'Vended System', from: 1, to: 2, empty: [],
      moved: [{ key: 'licenseModel', where: 'License and contract', label: 'License model', value: 'Named users', why: 'Removed from the template.' }],
      errors: { 'values.vendorName': ['Must be 10 characters or fewer.'] },
    };
    TestBed.inject(Handover).give(HARBOR_ID, 'upgraded', upgraded);
    void TestBed.inject(Router).navigateByUrl(`/systems/${HARBOR_ID}/edit`);
    (await vi.waitFor(() => http.expectOne(`/api/v1/systems/${HARBOR_ID}`))).flush(harborHr({ templateVersion: 2, templateCurrentVersion: 2 }));
    http.expectOne(`/api/v1/records/${HARBOR_ID}/attachments`).flush([]);
    await vi.waitFor(() => expect(harness.routeNativeElement!.querySelector('#errors-title')).not.toBeNull());
    await harness.fixture.whenStable();
    const page = harness.routeNativeElement!;

    expect(words(page.querySelector('#err-summary .notice__txt'))).toBe(
      'Harbor HR now uses Vended System v2. One value breaks its rules. The update is saved. Fix this value, then save: Vendor Vendor name Must be 10 characters or fewer. ' +
        'One value moved to fields added to this record only: License model (Named users). They are marked “This record only” below.',
    );
    expect(page.querySelector('#w-vendorName input')!.getAttribute('aria-invalid')).toBe('true');
    expect(words(page.querySelector('.savebar__status'))).toBe('No unsaved changes 1 error to fix Updated just now by Marcus Lee');
  });

  it('says when the record doesn’t exist', async () => {
    void harness.navigateByUrl(`/systems/${HARBOR_ID}/edit`);
    (await vi.waitFor(() => http.expectOne(`/api/v1/systems/${HARBOR_ID}`))).flush({ title: 'Not found' }, { status: 404, statusText: 'Not Found' });
    http.expectOne(`/api/v1/records/${HARBOR_ID}/attachments`).flush([]);
    await harness.fixture.whenStable();

    expect(words(harness.routeNativeElement!.querySelector('h1'))).toBe('This record doesn’t exist or was deleted');
  });

  describe('someone else saved first', () => {
    it('says so, keeps the edits, and saves after a review of their changes beside yours', async () => {
      const page = await openEditPage(harness, harborHr());
      typeInto(page.querySelector('#w-vendorName input')!, 'Northwind LLC');
      typeInto(page.querySelector('#w-maintenanceWindow input')!, 'Sundays 01:00–05:00 Central');
      button(page, 'Save changes').click();
      (await vi.waitFor(() => http.expectOne({ method: 'PUT', url: `/api/v1/systems/${HARBOR_ID}` }))).flush(
        { title: 'Someone else changed this record. Reload it and make your changes again.', status: 409, currentConcurrencyStamp: 'stamp-2' },
        { status: 409, statusText: 'Conflict' },
      );
      const theirs = harborHr({
        values: { ...harborHr().values, vendorName: 'Northwind Inc.', renewalDate: '2028-06-30' },
        updatedBy: 'Dana Whitfield',
        updatedAt: '2026-10-03T19:14:00Z',
        concurrencyStamp: 'stamp-2',
      });
      (await vi.waitFor(() => http.expectOne({ method: 'GET', url: `/api/v1/systems/${HARBOR_ID}` }))).flush(theirs);
      await vi.waitFor(() => expect(page.querySelector('#conflict-title')).not.toBeNull());
      await harness.fixture.whenStable();

      expect(words(page.querySelector('[aria-labelledby="conflict-title"] .notice__txt'))).toMatch(
        /^Dana Whitfield saved this record at \d{1,2}:14 [AP]M while you were editing Nothing was overwritten, and your 2 changes are still here\. Before you save, compare their changes with yours: you both changed 1 of the same fields\.$/,
      );
      expect(document.activeElement?.id).toBe('conflict-title');
      expect(page.querySelector<HTMLInputElement>('#w-vendorName input')!.value).toBe('Northwind LLC');
      expect(button(page, 'Review and save')).toBeDefined();

      button(page, 'Review their changes').click();
      await harness.fixture.whenStable();
      expect(document.activeElement?.id).toBe('review-title');
      expect([...page.querySelectorAll('.cmpgroup h2')].map((h) => words(h))).toEqual(['Changed by both of you', 'Changed only by Dana Whitfield', 'Changed only by you']);
      expect([...page.querySelectorAll('.cmp .cmp__field')].map((f) => words(f))).toEqual(['Vendor name', 'Renewal date', 'Maintenance window']);
      expect(words(page.querySelector('#cmp-vendorName legend'))).toBe('Vendor name Vendor · before either change: Northwind Cloud Systems');
      expect([...page.querySelectorAll('#cmp-vendorName .diff')].map((d) => d.textContent)).toEqual(['Inc.', 'LLC']);
      expect(words(page.querySelector('.review .savebar__status'))).toBe('1 field needs your choice 2 more are set for you');

      button(page, 'Save with these choices').click();
      await harness.fixture.whenStable();
      expect(page.querySelector('#cmp-vendorName')!.classList).toContain('is-missing');
      expect(document.activeElement).toBe(page.querySelector('#cmp-vendorName input'));

      page.querySelectorAll<HTMLInputElement>('#cmp-vendorName input')[1]!.click();
      await harness.fixture.whenStable();
      button(page, 'Save with these choices').click();
      const put = await vi.waitFor(() => http.expectOne({ method: 'PUT', url: `/api/v1/systems/${HARBOR_ID}` }));
      expect(put.request.body).toMatchObject({
        concurrencyStamp: 'stamp-2',
        values: expect.objectContaining({ vendorName: 'Northwind LLC', renewalDate: '2028-06-30', maintenanceWindow: 'Sundays 01:00–05:00 Central' }),
      });
      put.flush({ ...theirs, concurrencyStamp: 'stamp-3' });
      await vi.waitFor(() => expect(TestBed.inject(Router).url).toBe(`/systems/${HARBOR_ID}`));
    });
    it('asks before leaving while their changes are reviewed', async () => {
      const page = await openEditPage(harness, harborHr());
      typeInto(page.querySelector('#w-vendorName input')!, 'Northwind LLC');
      button(page, 'Save changes').click();
      (await vi.waitFor(() => http.expectOne({ method: 'PUT', url: `/api/v1/systems/${HARBOR_ID}` }))).flush(
        { title: 'Someone else changed this record. Reload it and make your changes again.', status: 409, currentConcurrencyStamp: 'stamp-2' },
        { status: 409, statusText: 'Conflict' },
      );
      (await vi.waitFor(() => http.expectOne({ method: 'GET', url: `/api/v1/systems/${HARBOR_ID}` }))).flush(harborHr({ updatedBy: 'Dana Whitfield', concurrencyStamp: 'stamp-2' }));
      await vi.waitFor(() => expect(page.querySelector('#conflict-title')).not.toBeNull());
      button(page, 'Review their changes').click();
      await harness.fixture.whenStable();

      const leaving = TestBed.inject(Router).navigateByUrl('/systems/other');
      const dialog = page.querySelector('dialog')!;
      await vi.waitFor(() => expect(dialog.hasAttribute('open')).toBe(true));
      button(dialog, 'Stay').click();
      expect(await leaving).toBe(false);
      expect(page.querySelector('#review-title')).not.toBeNull();
    });
  });

  describe('adding a field to this record', () => {
    const fieldTypes = [
      { key: 'text', displayName: 'Text', description: 'Plain text, on one line or several.', isSensitive: false, isScalar: true, settingsSchema: {} },
      { key: 'list', displayName: 'List', description: 'A repeating list of one kind of value.', isSensitive: false, isScalar: false, settingsSchema: {} },
      { key: 'hologram', displayName: 'Hologram', description: 'Not known here.', isSensitive: false, isScalar: false, settingsSchema: {} },
    ];

    it('asks for a type, then its label and section, and adds the field empty to the record', async () => {
      const page = await openEditPage(harness, harborHr());
      button(page, 'Add field to this record').click();
      (await vi.waitFor(() => http.expectOne('/api/v1/field-types'))).flush(fieldTypes);
      await harness.fixture.whenStable();
      const dialog = page.querySelector('app-add-field-dialog dialog')!;

      expect(words(dialog.querySelector('#af-lede'))).toBe('The field is added to Harbor HR only. To add it to every Vended System, edit the template instead.');
      expect([...dialog.querySelectorAll('.type')].map((tile) => words(tile))).toEqual(['TXT Text Plain text, on one line or several.', 'LIST List A repeating list of one kind of value.']);

      (dialog.querySelector('.type') as HTMLButtonElement).click();
      await harness.fixture.whenStable();
      expect([...dialog.querySelectorAll<HTMLOptionElement>('#af-section option')].map((o) => o.textContent?.trim())).toEqual([
        'Overview', 'Environments', 'Support contacts', 'Vendor', 'License and contract', 'Certificates and secrets', 'Operations', 'A new section…',
      ]);
      button(dialog as HTMLElement, 'Add field').click();
      await harness.fixture.whenStable();
      expect(words(dialog.querySelector('.ferror'))).toBe('Enter a label.');

      typeInto(dialog.querySelector('#af-label')!, 'Disaster recovery site');
      const section = dialog.querySelector<HTMLSelectElement>('#af-section')!;
      section.value = '';
      section.dispatchEvent(new Event('input'));
      await harness.fixture.whenStable();
      typeInto(dialog.querySelector('#af-section-title')!, 'Continuity');
      button(dialog as HTMLElement, 'Add field').click();
      await harness.fixture.whenStable();

      expect(dialog.hasAttribute('open')).toBe(false);
      expect(words(page.querySelector('#es-continuity .fset__head'))).toBe(
        '09 Continuity This record only Edited Not part of the Vended System template. Other records don’t get these fields.',
      );
      await vi.waitFor(() => expect(document.activeElement).toBe(page.querySelector('#w-disasterRecoverySite input')));
      expect(words(page.querySelector('.edit-head__meta'))).toBe('Template: Vended System (v1) · 2 fields added to this record');
      expect(words(page.querySelector('.savebar__status'))).toContain('1 unsaved change');

      button(page, 'Remove “Disaster recovery site”').click();
      await harness.fixture.whenStable();
      expect(page.querySelector('#es-continuity')).toBeNull();
      expect(words(page.querySelector('.savebar__status'))).toContain('No unsaved changes');
    });
  });

  describe('unsaved changes', () => {
    async function changed(): Promise<HTMLElement> {
      const page = await openEditPage(harness, harborHr());
      typeInto(page.querySelector('#w-vendorName input')!, 'Northwind');
      await harness.fixture.whenStable();
      return page;
    }

    it('asks before leaving, and stays when asked to', async () => {
      const page = await changed();
      const router = TestBed.inject(Router);
      const leaving = router.navigateByUrl('/systems/other');
      const dialog = page.querySelector('dialog')!;
      await vi.waitFor(() => expect(dialog.hasAttribute('open')).toBe(true));
      expect(words(dialog)).toBe(
        'Leave without saving? You have 1 unsaved change to Harbor HR. VITALS doesn’t keep drafts, so leaving throws them away. Vendor Vendor name Leave and discard Stay',
      );
      expect(document.activeElement).toBe(button(dialog, 'Stay'));

      button(dialog, 'Stay').click();
      expect(await leaving).toBe(false);
      expect(router.url).toBe(`/systems/${HARBOR_ID}/edit`);
      expect(page.querySelector<HTMLInputElement>('#w-vendorName input')!.value).toBe('Northwind');
    });

    it('leaves and throws the changes away when asked to', async () => {
      const page = await changed();
      const router = TestBed.inject(Router);
      const leaving = router.navigateByUrl(`/systems/${HARBOR_ID}`);
      await vi.waitFor(() => expect(page.querySelector('dialog')!.hasAttribute('open')).toBe(true));

      button(page.querySelector('dialog')!, 'Leave and discard').click();
      expect(await leaving).toBe(true);
      expect(router.url).toBe(`/systems/${HARBOR_ID}`);
    });

    it('leaves without asking when nothing changed', async () => {
      await openEditPage(harness, harborHr());
      expect(await TestBed.inject(Router).navigateByUrl(`/systems/${HARBOR_ID}`)).toBe(true);
    });

    it('discards the changes after asking, and puts back what is saved', async () => {
      const page = await changed();
      button(page, 'Discard changes').click();
      await harness.fixture.whenStable();
      const dialog = page.querySelector('dialog')!;
      expect(words(dialog.querySelector('h2'))).toBe('Discard your changes?');

      button(dialog, 'Discard changes').click();
      await vi.waitFor(() => expect(page.querySelector<HTMLInputElement>('#w-vendorName input')!.value).toBe('Northwind Cloud Systems'));
      await harness.fixture.whenStable();
      expect(words(page.querySelector('.savebar__status'))).toMatch(/^No unsaved changes/);
      expect(document.activeElement?.id).toBe('edit-title');
    });

    it('asks the browser to confirm closing the tab only when there are changes', async () => {
      const page = await openEditPage(harness, harborHr());
      const quiet = new Event('beforeunload', { cancelable: true });
      window.dispatchEvent(quiet);
      expect(quiet.defaultPrevented).toBe(false);

      typeInto(page.querySelector('#w-vendorName input')!, 'Northwind');
      const asking = new Event('beforeunload', { cancelable: true });
      window.dispatchEvent(asking);
      expect(asking.defaultPrevented).toBe(true);
    });
  });
});
