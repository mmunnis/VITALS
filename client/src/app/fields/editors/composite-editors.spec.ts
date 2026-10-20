import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import type { Attachment, LookupValue } from '../../api/types';
import { CLOCK } from '../../shared/dates';
import { LookupsService } from '../../shared/lookups.service';
import { UploadLimitsService } from '../../records/attachments/uploads';
import { RecordNames } from '../../shared/record-names.service';
import { lookupItem, words } from '../../testing';
import { EditContext } from '../edit-context';
import { provideFieldTypes } from '../field-types';
import { TestEditContext, part, placeErrors, renderEditor, typeInto } from './testing';

const lookup = (code: string, label: string, isActive = true): LookupValue => ({ code, label, sortOrder: 10, isActive, reviewCycleDays: null, inverseLabel: null });
const values: Record<string, LookupValue[]> = {
  Environment: [lookup('Production', 'Production'), lookup('Integration', 'Integration'), lookup('Training', 'Training', false)],
  LinkType: [lookup('depends-on', 'Depends on'), lookup('replaced-by', 'Replaced by')],
};

const DANA = { id: 'c-1', name: 'Dana Whitfield', role: 'System owner', phone: 'x4412', email: 'dana.whitfield@riverton.example', isInternal: true };
const HRIS = { id: 'c-2', name: 'HRIS Team', role: 'Primary support (team)', phone: 'x4400', isInternal: true };

describe('the composite editors', () => {
  let context: TestEditContext;
  const find = vi.fn();

  beforeEach(() => {
    find.mockReset();
    TestBed.configureTestingModule({
      providers: [
        provideFieldTypes(),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: EditContext, useClass: TestEditContext },
        { provide: CLOCK, useValue: () => new Date('2026-10-03T12:00:00Z') },
        { provide: LookupsService, useValue: { values: (category: string) => values[category] ?? [], label: (_c: string, code: string) => code } },
        { provide: RecordNames, useValue: { find } },
        { provide: UploadLimitsService, useValue: { value: () => null, ensure: () => undefined } },
      ],
    });
    context = TestBed.inject(EditContext) as TestEditContext;
  });

  describe('contacts', () => {
    it('shows each contact as a card, in the order to call them', async () => {
      const editor = await renderEditor('contact', [DANA, HRIS], { list: true, label: 'Support contacts', alone: true });
      const cards = [...editor.element.querySelectorAll('li.contact')];

      expect(cards.map((card) => words(card.querySelector('.contact__name')))).toEqual(['Dana Whitfield', 'HRIS Team']);
      expect(words(cards[0]!.querySelector('.contact__meta'))).toBe('System owner · x4412 · dana.whitfield@riverton.example · Internal');
      expect(words(cards[0]!.querySelector('.avatar'))).toBe('DW');
      expect(editor.element.querySelector('.subfield__k')).toBeNull();
      expect(cards[0]!.querySelector('[aria-label="Move Dana Whitfield up"]')).toBeNull();
      expect(cards[0]!.querySelector('[aria-label="Move Dana Whitfield down"]')).not.toBeNull();
    });

    it('moves, edits, adds and removes contacts', async () => {
      const editor = await renderEditor('contact', [DANA, HRIS], { list: true, label: 'Support contacts' });

      editor.element.querySelector<HTMLButtonElement>('[aria-label="Move Dana Whitfield down"]')!.click();
      await editor.settle();
      expect((editor.value() as { name: string }[]).map((c) => c.name)).toEqual(['HRIS Team', 'Dana Whitfield']);

      editor.element.querySelector<HTMLButtonElement>('[aria-label="Edit HRIS Team"]')!.click();
      await editor.settle();
      const role = editor.element.querySelector<HTMLInputElement>('li.cardfield input[id$="-role"]')!;
      expect(role.value).toBe('Primary support (team)');
      typeInto(role, 'Primary support');
      expect((editor.value() as { role: string }[])[0]!.role).toBe('Primary support');

      const add = [...editor.element.querySelectorAll<HTMLButtonElement>('button')].find((b) => words(b) === 'Add contact')!;
      add.click();
      await editor.settle();
      const added = (editor.value() as { id: string; name: string }[])[2]!;
      expect(added.name).toBe('');
      expect(added.id).toMatch(/^[0-9a-f-]{36}$/);
      expect(document.activeElement?.id).toMatch(/-2-name$/);

      editor.element.querySelector<HTMLButtonElement>('[aria-label="Remove contact 3"]')!.click();
      await editor.settle();
      expect((editor.value() as unknown[]).length).toBe(2);
    });

    it('marks a contact internal or external, and reads one not marked as external', async () => {
      const editor = await renderEditor('contact', [{ id: 'c-3', name: 'Northwind Support Desk' }], { list: true });
      const card = editor.element.querySelector('li.contact')!;
      expect(words(card.querySelector('.contact__meta'))).toBe('External');

      editor.element.querySelector<HTMLButtonElement>('[aria-label="Edit Northwind Support Desk"]')!.click();
      await editor.settle();
      const fieldset = [...editor.element.querySelectorAll('li.cardfield fieldset')].find((f) => words(f.querySelector('legend')) === 'Internal or external')!;
      const [internal, external] = [...fieldset.querySelectorAll<HTMLInputElement>('input[type="radio"]')];
      expect([words(internal!.parentElement), words(external!.parentElement)]).toEqual(['Internal', 'External']);
      expect([internal!.checked, external!.checked]).toEqual([false, true]);

      internal!.click();
      await editor.settle();
      expect((editor.value() as { isInternal: boolean }[])[0]!.isInternal).toBe(true);

      external!.click();
      await editor.settle();
      expect((editor.value() as { isInternal: boolean }[])[0]!.isInternal).toBe(false);
    });

    it('opens a contact the API found a problem in, with the message on its input', async () => {
      const editor = await renderEditor('contact', [DANA], { list: true });
      const email = part(part(editor.control, '0'), 'email');
      await placeErrors(editor.form, [{ node: email, message: 'Enter a valid email address.' }]);
      await editor.settle();
      const input = editor.element.querySelector<HTMLInputElement>('input[id$="-email"]')!;

      expect(input.getAttribute('aria-invalid')).toBe('true');
      expect(words(editor.element.querySelector(`#${input.getAttribute('aria-describedby')}`))).toBe('Enter a valid email address.');
    });

    it('offers to add the first contact when there are none', async () => {
      const editor = await renderEditor('contact', [], { list: true });

      expect(words(editor.element.querySelector('.emptybox'))).toBe('No contacts yet. Add who to call first; the on-call panel lists them in this order. Add contact');
    });
  });

  describe('servers', () => {
    const P01 = { id: 's-1', host: 'hrapp-p01.corp.riverton.example', ips: ['10.20.4.11'], role: 'App', environment: 'Production', url: 'https://harbor.riverton.example' };

    it('shows the servers as the sample’s table and writes what is typed', async () => {
      const editor = await renderEditor('server', [P01], { list: true, label: 'Servers', alone: true });
      const row = editor.element.querySelector('tbody tr')!;
      const select = row.querySelector('select')!;

      expect(words(editor.element.querySelector('thead'))).toBe('Environment Host name * (required) IP address Role URL Notes, order and remove');
      expect([...select.options].map((o) => o.textContent?.trim())).toEqual(['—', 'Production', 'Integration']);
      expect(select.value).toBe('Production');
      expect(row.querySelector<HTMLInputElement>('input[id$="-ips"]')!.value).toBe('10.20.4.11');

      typeInto(row.querySelector<HTMLInputElement>('input[id$="-ips"]')!, '10.20.4.11, 10.20.4.12');
      expect((editor.value() as { ips: string }[])[0]!.ips).toBe('10.20.4.11, 10.20.4.12');
    });

    it('keeps a retired environment a server already has', async () => {
      const editor = await renderEditor('server', [{ ...P01, environment: 'Training' }], { list: true });

      expect([...editor.element.querySelector('select')!.options].map((o) => o.value)).toEqual(['', 'Production', 'Integration', 'Training']);
    });

    it('opens a server’s notes under its row', async () => {
      const editor = await renderEditor('server', [P01], { list: true });
      expect(editor.element.querySelector('textarea')).toBeNull();

      const toggle = editor.element.querySelector<HTMLButtonElement>('[aria-label="Notes, row 1"]')!;
      expect(toggle.getAttribute('aria-expanded')).toBe('false');
      toggle.click();
      await editor.settle();
      typeInto(editor.element.querySelector('textarea')!, 'Patched monthly.');
      expect((editor.value() as { notes: string }[])[0]!.notes).toBe('Patched monthly.');
    });

    it('puts a message about one IP address on the addresses’ input', async () => {
      const editor = await renderEditor('server', [P01], { list: true });
      await placeErrors(editor.form, [{ node: part(part(editor.control, '0'), 'ips'), message: '10.20.4.311 is not a valid IPv4 address.' }]);
      await editor.settle();

      expect(editor.element.querySelector('input[id$="-ips"]')!.getAttribute('aria-invalid')).toBe('true');
      expect(words(editor.element.querySelector('td.col-ip .ferror'))).toBe('10.20.4.311 is not a valid IPv4 address.');
    });

    it('asks only for the parts a template chooses, with DNS aliases as chips and the platform as Physical or Virtual', async () => {
      const cluster = { id: 's-n1', host: 'sqlclus01-n1.corp.riverton.example', aliases: ['hrsql-p02.corp.riverton.example'], platform: 'virtual', environment: 'Production', role: 'Kept', notes: 'Its name before the 2025 move' };
      const editor = await renderEditor('server', [cluster], { list: true, settings: { columns: ['host', 'aliases', 'platform', 'environment'] } });
      const row = editor.element.querySelector('tbody tr')!;

      expect(words(editor.element.querySelector('thead'))).toBe('Environment Host name * (required) DNS aliases Platform Order and remove');
      expect(words(editor.element.querySelector('.colnote'))).toBe('This template asks for host, DNS aliases, platform and environment. IP, role and URL aren’t used here.');
      expect([...row.querySelectorAll('.hchip__v')].map((chip) => chip.textContent)).toEqual(['hrsql-p02.corp.riverton.example']);
      expect(row.querySelector<HTMLInputElement>('.lampsel input[value="virtual"]')!.checked).toBe(true);
      expect(row.querySelector('[aria-label="Notes, row 1"]')).toBeNull();

      row.querySelector<HTMLInputElement>('.lampsel input[value="physical"]')!.click();
      const box = row.querySelector<HTMLInputElement>('.hosts input')!;
      typeInto(box, 'sqlprod.corp.riverton.example');
      box.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
      await editor.settle();

      expect(JSON.parse(JSON.stringify(editor.value()))).toEqual([{ ...cluster, platform: 'physical', aliases: ['hrsql-p02.corp.riverton.example', 'sqlprod.corp.riverton.example'], ips: '', url: '' }]);
    });

    it('adds a server with an id of its own, and offers the first one when there are none', async () => {
      const editor = await renderEditor('server', [], { list: true });
      expect(words(editor.element.querySelector('.emptybox'))).toContain('No servers yet.');

      editor.element.querySelector<HTMLButtonElement>('.emptybox button')!.click();
      await editor.settle();
      expect(JSON.parse(JSON.stringify(editor.value()))).toEqual([{ id: expect.stringMatching(/^[0-9a-f-]{36}$/), host: '', platform: '', ips: '', aliases: [], role: '', environment: '', url: '', notes: '' }]);
      expect(document.activeElement?.id).toMatch(/-0-host$/);
    });
  });

  describe('certificates', () => {
    it('shows each certificate as a card with its days tag, and adds one', async () => {
      const editor = await renderEditor('certificate', [{ id: 'k-1', subject: 'harbor.riverton.example', issuer: 'Sectigo RSA OV', expiresOn: '2026-10-15' }], {
        list: true,
        label: 'Certificates',
      });
      const card = editor.element.querySelector('.cardfield')!;

      expect(words(card.querySelector('.cardfield__head'))).toContain('Certificate harbor.riverton.example Expires 12 d');
      expect(card.querySelector<HTMLInputElement>('input[type=date]')!.value).toBe('2026-10-15');
      expect(words(editor.element.querySelector('.subfield__k'))).toBe('Certificates');

      [...editor.element.querySelectorAll<HTMLButtonElement>('button')].find((b) => words(b) === 'Add certificate')!.click();
      await editor.settle();
      expect((editor.value() as unknown[]).length).toBe(2);
      expect(words(editor.element.querySelectorAll('.cardfield')[1]!.querySelector('.cs__name'))).toBe('New certificate');
    });
  });

  describe('secrets', () => {
    const SFTP = { id: '5eed0000-0000-7000-8000-0000000000a1', name: 'svc_harbor_sftp', usedBy: 'Payroll export', location: 'kv/harbor/sftp', expiresOn: '2026-10-31', hasStoredValue: true };

    it('keeps a new value out of the record, on the page, until it is saved', async () => {
      const editor = await renderEditor('secret', [SFTP], { list: true, label: 'Secrets' });
      expect(words(editor.element.querySelector('.vstate'))).toBe('Value stored Replace value');

      [...editor.element.querySelectorAll<HTMLButtonElement>('button')].find((b) => words(b) === 'Replace value')!.click();
      await editor.settle();
      const value = editor.element.querySelector<HTMLInputElement>('input[id$="-value"]')!;
      expect(value.type).toBe('password');
      expect(document.activeElement).toBe(value);
      expect(words(editor.element.querySelector(`#${value.getAttribute('aria-describedby')}`))).toBe(
        'Stored, encrypted, when you save. The current value stays until then.',
      );

      typeInto(value, 'n3w-secret');
      expect(context.secrets.get('f', SFTP.id)).toMatchObject({ value: 'n3w-secret', state: 'typed' });
      expect(JSON.stringify(editor.value())).not.toContain('n3w-secret');

      const show = [...editor.element.querySelectorAll<HTMLButtonElement>('button')].find((b) => words(b) === 'Show')!;
      show.click();
      await editor.settle();
      expect(value.type).toBe('text');
      expect(show.getAttribute('aria-pressed')).toBe('true');
    });

    it('offers to store a value for a secret that has none', async () => {
      const editor = await renderEditor('secret', [{ ...SFTP, hasStoredValue: false }], { list: true });
      const store = editor.element.querySelector<HTMLInputElement>('.cardfield__body .check input')!;

      expect(words(store.closest('label'))).toBe('Store the value in VITALS Encrypted. Every reveal is logged with the viewer’s name.');
      store.click();
      await editor.settle();
      expect(editor.element.querySelector('input[id$="-value"]')).not.toBeNull();
    });

    it('says when a value wasn’t stored, keeps it, and sends it again on “Try again”', async () => {
      context.secrets.type('f', SFTP.id, 'n3w-secret');
      context.secrets.failed('f', SFTP.id, 'The server had a problem (error 500).');
      const editor = await renderEditor('secret', [SFTP], { list: true });

      expect(editor.element.querySelector('.cardfield')!.classList).toContain('is-failed');
      expect(words(editor.element.querySelector('.vfail'))).toContain('The new value wasn’t stored The rest of the record was saved, but sending this value failed: The server had a problem (error 500).');
      expect(editor.element.querySelector<HTMLInputElement>('input[id$="-value"]')!.value).toBe('n3w-secret');

      [...editor.element.querySelectorAll<HTMLButtonElement>('button')].find((b) => words(b) === 'Try again')!.click();
      expect(context.retrySecrets).toHaveBeenCalled();
    });

    it('says when a value was just stored', async () => {
      context.secrets.stored('f', SFTP.id);
      const editor = await renderEditor('secret', [SFTP], { list: true });

      expect(words(editor.element.querySelector('.vok'))).toBe('Stored the new value of svc_harbor_sftp just now.');

      // Another new value can follow.
      [...editor.element.querySelectorAll<HTMLButtonElement>('button')].find((b) => words(b) === 'Replace value')!.click();
      await editor.settle();
      expect(editor.element.querySelector('.vok')).toBeNull();
      expect(document.activeElement).toBe(editor.element.querySelector('input[id$="-value"]'));
    });

    it('keeps password managers away from the value', async () => {
      const editor = await renderEditor('secret', [{ ...SFTP, hasStoredValue: false }], { list: true });
      editor.element.querySelector<HTMLInputElement>('.cardfield__body .check input')!.click();
      await editor.settle();
      const value = editor.element.querySelector<HTMLInputElement>('input[id$="-value"]')!;

      expect(value.getAttribute('autocomplete')).toBe('new-password');
      expect(['data-1p-ignore', 'data-lpignore', 'data-bwignore'].every((name) => value.hasAttribute(name))).toBe(true);
    });
  });

  describe('attachments', () => {
    const file = (id: string, fileName: string): Attachment =>
      ({ id, recordId: 'rec-1', fileName, contentType: 'image/png', sizeBytes: 48_000, inline: fileName.endsWith('.png'), uploadedAt: '2026-09-01T00:00:00Z', uploadedBy: 'Marcus Lee' }) as Attachment;

    it('lists the files the field holds, and keeps an id the record has no file for until it is taken out', async () => {
      context.attachments.set([file('a-1', 'harbor-architecture.png'), file('a-2', 'runbook.pdf')]);
      const editor = await renderEditor('attachment', { attachmentIds: ['a-1', 'gone-1'] }, { label: 'Diagrams' });

      expect([...editor.element.querySelectorAll('.files li')].map((li) => words(li))).toEqual([
        'PNG harbor-architecture.png PNG image · 47 KB Added Sep 1 by Marcus Lee Remove',
        '? A file this record no longer has (gone-1) Remove',
      ]);
      expect(words(editor.element.querySelector('[id$="-keep"]'))).toBe('Removing a file here keeps it in Harbor HR’s attachments.');

      editor.element.querySelector<HTMLButtonElement>('[aria-label="Remove A file this record no longer has (gone-1) from Diagrams"]')!.click();
      expect(editor.value()).toEqual({ attachmentIds: ['a-1'] });
    });

    it('uploads a file to the record at once, and holds it once it is in', async () => {
      const http = TestBed.inject(HttpTestingController);
      const editor = await renderEditor('attachment', { attachmentIds: [] }, { label: 'Runbooks' });
      expect(words(editor.element.querySelector('.bay'))).toBe('Drop files here They upload now; the field keeps them when you save. Add files to Runbooks');
      const input = editor.element.querySelector<HTMLInputElement>('.bay input[type=file]')!;
      Object.defineProperty(input, 'files', { value: [new File(['%PDF-1.7'], 'failover-checklist.pdf')] });
      input.dispatchEvent(new Event('change'));
      await editor.settle();

      expect(words(editor.element.querySelector('.intake'))).toContain('failover-checklist.pdf PDF · 1 KB Uploading');
      http.expectOne({ method: 'POST', url: '/api/v1/records/rec-1/attachments' }).flush(file('f-1', 'failover-checklist.pdf'));
      await editor.settle();

      expect(editor.value()).toEqual({ attachmentIds: ['f-1'] });
      expect(editor.element.querySelector('.intake')).toBeNull();
    });

    it('chooses among the record’s other files', async () => {
      context.attachments.set([file('a-1', 'harbor-architecture.png'), file('a-2', 'runbook.pdf')]);
      const editor = await renderEditor('attachment', { attachmentIds: ['a-1'] }, { label: 'Diagrams' });
      const choose = editor.element.querySelector<HTMLButtonElement>('.attfield__act button')!;
      expect(words(choose)).toBe('Choose from Harbor HR’s attachments');

      choose.click();
      await editor.settle();
      expect([...editor.element.querySelectorAll('.choices label')].map((l) => words(l))).toEqual(['runbook.pdf 47 KB']);
      editor.element.querySelector<HTMLInputElement>('.choices input')!.click();
      await editor.settle();

      expect(editor.value()).toEqual({ attachmentIds: ['a-1', 'a-2'] });
      expect(editor.element.querySelector('.choices')).toBeNull();
    });
  });

  describe('links to a system', () => {
    it('shows the record the field points at, with its link type, and changes it with the record picker', async () => {
      find.mockResolvedValue({ id: 'comp-1', name: 'Payroll export feed', kind: 'component', templateId: '5eed0000-0000-7000-8000-000000000003', templateName: 'Interface', systemName: 'Harbor HR' });
      const http = TestBed.inject(HttpTestingController);
      const editor = await renderEditor('recordLink', { id: 'l-1', recordId: 'comp-1', linkType: 'depends-on' }, { label: 'Upstream system', help: 'A field links one way.' });
      await vi.waitFor(() => expect(editor.element.querySelector('.target')).not.toBeNull());
      await editor.settle();

      expect(words(editor.element.querySelector('.target'))).toBe('IFC Payroll export feed Interface in Harbor HR Change the record Upstream system links to');
      const type = editor.element.querySelector('select')!;
      expect([...type.options].map((o) => o.textContent?.trim())).toEqual(['No link type', 'Depends on', 'Replaced by']);
      expect(type.value).toBe('depends-on');

      editor.element.querySelector<HTMLButtonElement>('.target .btn')!.click();
      await editor.settle();
      const box = editor.element.querySelector<HTMLInputElement>('input[role="combobox"]')!;
      expect(box.value).toBe('Payroll export feed');
      expect(box.getAttribute('aria-labelledby')).toMatch(/-l$/);
      (await vi.waitFor(() => http.expectOne((r) => r.url === '/api/v1/records/lookup'))).flush([
        lookupItem({ recordId: 'sys-2', name: 'Keystone Access' }),
      ]);
      await editor.settle();
      editor.element.querySelector<HTMLElement>('.opt')!.click();
      await editor.settle();

      expect(editor.value()).toMatchObject({ id: 'l-1', recordId: 'sys-2', linkType: 'depends-on' });
      expect(words(editor.element.querySelector('.target'))).toBe('A Keystone Access System, class A Change the record Upstream system links to');
      http.verify();
    });

    it('offers only the link types the field allows, and the value’s own', async () => {
      find.mockResolvedValue(null);
      const allowing = await renderEditor('recordLink', null, { label: 'Sign-in provider', settings: { linkTypes: ['Depends-On'] } });
      const keeping = await renderEditor('recordLink', { id: 'l-1', recordId: 'gone-1', linkType: 'replaced-by' }, { settings: { linkTypes: ['depends-on'] } });

      expect([...allowing.element.querySelector('select')!.options].map((o) => o.textContent?.trim())).toEqual(['No link type', 'Depends on']);
      expect([...keeping.element.querySelector('select')!.options].map((o) => o.textContent?.trim())).toEqual(['No link type', 'Depends on', 'Replaced by']);
    });

    it('says when the record it points at no longer exists', async () => {
      find.mockResolvedValue(null);
      const editor = await renderEditor('recordLink', { id: 'l-1', recordId: 'gone-1', linkType: '' });
      await vi.waitFor(() => expect(editor.element.querySelector('.target')).not.toBeNull());

      expect(words(editor.element.querySelector('.target'))).toBe('? A record that no longer exists gone-1 Change');
    });

    it('puts the picker in an empty field, leaving out the record being edited', async () => {
      const editor = await renderEditor('recordLink', null, { label: 'Upstream system' });
      const http = TestBed.inject(HttpTestingController);
      const box = editor.element.querySelector<HTMLInputElement>('input[role="combobox"]')!;
      expect(box.placeholder).toBe('Find a system, component, database or host name');

      box.value = 'rec';
      box.dispatchEvent(new Event('input'));
      (await vi.waitFor(() => http.expectOne((r) => r.url === '/api/v1/records/lookup'))).flush([lookupItem({ recordId: 'rec-1', name: 'This record' }), lookupItem({ recordId: 'erp', name: 'Riverton ERP' })]);
      await editor.settle();

      expect([...editor.element.querySelectorAll('.opt__name')].map((name) => words(name))).toEqual(['Riverton ERP']);
    });
  });
});
