import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { CLOCK } from '../shared/dates';
import { LookupsService } from '../shared/lookups.service';
import { RecordNames } from '../shared/record-names.service';
import { FIELD_TYPES, UNKNOWN_FIELD_TYPE, fieldType, isEmptyValue, provideFieldTypes } from './field-types';
import { renderValue, shownText } from './testing';

describe('the field-type registry', () => {
  const find = vi.fn();

  beforeEach(() => {
    find.mockReset();
    TestBed.configureTestingModule({
      providers: [
        provideFieldTypes(),
        provideRouter([]),
        { provide: CLOCK, useValue: () => new Date('2026-10-03T12:00:00Z') },
        { provide: LookupsService, useValue: { label: (_category: string, code: string) => ({ 'depends-on': 'Depends on' })[code] ?? code } },
        { provide: RecordNames, useValue: { find } },
      ],
    });
  });

  it('falls back to the unknown type for a key it doesn’t know, whatever it is called', () => {
    expect(fieldType('text')).toBe(FIELD_TYPES['text']);
    expect(fieldType('hologram')).toBe(UNKNOWN_FIELD_TYPE);
    expect(fieldType('toString')).toBe(UNKNOWN_FIELD_TYPE);
    expect(fieldType('__proto__')).toBe(UNKNOWN_FIELD_TYPE);
  });

  it.each([
    ['text', '  ', 'Nightly at 01:30'],
    ['number', null, 0],
    ['date', '', '2027-06-30'],
    ['checkbox', null, false],
    ['url', { label: 'Portal' }, 'https://support.northwind.example'],
    ['ipAddress', null, '10.20.4.11'],
    ['hostName', ' ', 'sftp.northwind.example'],
    ['externalReference', { source: 'ServiceNow CI' }, { externalId: 'CI0004127' }],
    ['recordLink', { linkType: 'depends-on' }, { recordId: 'r-1' }],
    ['richText', '', '<p>Clock drift.</p>'],
    ['attachment', { attachmentIds: [] }, { attachmentIds: ['0199b1a0-0000-7000-8000-00000000d1a6'] }],
    ['contact', { role: 'Owner' }, { name: 'Dana Whitfield' }],
    ['server', { ips: ['10.0.0.1'] }, { host: 'hrapp-p01' }],
    ['certificate', { issuer: 'Sectigo' }, { subject: 'harbor.riverton.example' }],
    ['secret', { location: 'kv/x' }, { name: 'svc_harbor_sftp' }],
    ['list', [], [{ host: 'hrapp-p01' }]],
    ['table', [], [{ id: 'r1' }]],
    ['hologram', null, { anything: true }],
  ])('counts a %s as empty by the server’s rule', (type, empty, filled) => {
    const field = { key: 'f', label: 'F', type };

    expect(isEmptyValue(field, empty)).toBe(true);
    expect(isEmptyValue(field, undefined)).toBe(true);
    expect(isEmptyValue(field, filled)).toBe(false);
  });

  it('gives servers, contacts, certificates, secrets, their lists and tables a block of their own', () => {
    const list = (itemType: string) => ({ key: 'f', label: 'F', type: 'list', settings: { itemType } });

    expect(['server', 'contact', 'certificate', 'secret'].map((itemType) => fieldType('list').layout(list(itemType)))).toEqual(['block', 'block', 'block', 'block']);
    expect(['url', 'text', 'hologram'].map((itemType) => fieldType('list').layout(list(itemType)))).toEqual(['wide', 'wide', 'wide']);
    expect(fieldType('table').layout({ key: 'f', label: 'F', type: 'table' })).toBe('block');
    expect(fieldType('secret').layout({ key: 'f', label: 'F', type: 'secret' })).toBe('block');
  });

  it('knows all 17 field types of GET field-types', () => {
    expect(Object.keys(FIELD_TYPES).sort()).toEqual([
      'attachment', 'certificate', 'checkbox', 'contact', 'date', 'externalReference', 'hostName', 'ipAddress', 'list',
      'number', 'recordLink', 'richText', 'secret', 'server', 'table', 'text', 'url',
    ]);
  });

  it('puts multi-line text and unknown types across the grid, the rest in it', () => {
    expect(fieldType('text').layout({ key: 'f', label: 'F', type: 'text', settings: { multiline: true } })).toBe('wide');
    expect(fieldType('text').layout({ key: 'f', label: 'F', type: 'text' })).toBe('inline');
    expect(fieldType('hologram').layout({ key: 'f', label: 'F', type: 'hologram' })).toBe('wide');
  });

  describe('displays', () => {
    it('shows text, keeping line breaks when the field is multi-line', async () => {
      expect(shownText(await renderValue('text', '  Nightly at 01:30 '))).toBe('Nightly at 01:30');
      expect((await renderValue('text', 'Tier 2\nthen Chris', { multiline: true })).querySelector('.pre-line')?.textContent).toBe('Tier 2\nthen Chris');
    });

    it('groups numbers as people read them', async () => {
      expect(shownText(await renderValue('number', 2100))).toBe('2,100');
      expect(shownText(await renderValue('number', 0.25))).toBe('0.25');
      expect(shownText(await renderValue('number', -3))).toBe('-3');
    });

    it('writes dates out, says how far a watched one is, and shows a malformed one as it is', async () => {
      expect(shownText(await renderValue('date', '2027-06-30'))).toBe('Jun 30, 2027');
      expect(shownText(await renderValue('date', '2026-10-09', { watch: true }))).toBe('Oct 9, 2026 · in 6 days');
      expect(shownText(await renderValue('date', '31/01/2027'))).toBe('31/01/2027');
    });

    it('shows a checkbox as Yes or No', async () => {
      expect(shownText(await renderValue('checkbox', true))).toBe('Yes');
      expect(shownText(await renderValue('checkbox', false))).toBe('No');
    });

    it('links web addresses in a new tab, without a referrer or a way back to this page', async () => {
      const link = (await renderValue('url', { url: 'https://support.northwind.example', label: 'support.northwind.example' })).querySelector('a')!;

      expect(link.getAttribute('href')).toBe('https://support.northwind.example/');
      expect(link.getAttribute('target')).toBe('_blank');
      expect(link.getAttribute('rel')).toBe('noopener noreferrer');
      expect(shownText(link)).toBe('support.northwind.example (opens in a new tab)');
    });

    it('links a plain-string address and a mailto address, the latter in place', async () => {
      expect((await renderValue('url', 'https://harbor.riverton.example')).querySelector('a')?.textContent).toContain('https://harbor.riverton.example');
      const mail = (await renderValue('url', { url: 'mailto:hris@riverton.example', label: 'HRIS Team' })).querySelector('a')!;
      expect(mail.getAttribute('href')).toBe('mailto:hris@riverton.example');
      expect(mail.hasAttribute('target')).toBe(false);
    });

    it('shows any other address as text, never as a link', async () => {
      const page = await renderValue('url', { url: 'javascript:alert(1)', label: 'Click me' });

      expect(page.querySelector('a')).toBeNull();
      expect(shownText(page)).toBe('Click me javascript:alert(1)');
    });

    it('shows an IP address and a host name with copy buttons', async () => {
      const ip = await renderValue('ipAddress', '10.20.4.11');
      expect(ip.querySelector('.mono')?.textContent).toBe('10.20.4.11');
      expect(ip.querySelector('button')?.getAttribute('aria-label')).toBe('Copy 10.20.4.11');

      const host = await renderValue('hostName', 'sftp.northwind.example');
      expect(host.querySelector('.atag__v')?.textContent).toBe('sftp.northwind.example');
      expect(host.querySelector('button')?.getAttribute('aria-label')).toBe('Copy sftp.northwind.example');
    });

    it('shows an external reference’s ID and name, linked only to a web address', async () => {
      const plain = await renderValue('externalReference', { source: 'ServiceNow CI', externalId: 'CI0004127', name: 'Harbor HR Production' });
      expect(plain.querySelector('.mono')?.textContent).toBe('CI0004127');
      expect(plain.querySelector('.cell-sub')?.textContent).toBe('Harbor HR Production');
      expect(plain.querySelector('a')).toBeNull();

      const linked = await renderValue('externalReference', { externalId: 'CI0004127', url: 'https://riverton.service-now.example/ci/4127' });
      expect(linked.querySelector('a')?.getAttribute('rel')).toBe('noopener noreferrer');
      expect((await renderValue('externalReference', { externalId: 'CI1', url: 'javascript:alert(1)' })).querySelector('a')).toBeNull();
    });

    it('names a linked record and links to its page', async () => {
      find.mockResolvedValue({ id: 'r-1', name: 'Riverton ERP', kind: 'system' });

      const page = await renderValue('recordLink', { recordId: 'r-1', linkType: 'depends-on' });

      expect(find).toHaveBeenCalledWith('r-1');
      expect(page.querySelector('.label')?.textContent).toBe('Depends on');
      expect(page.querySelector('a')?.getAttribute('href')).toBe('/systems/r-1');
      expect(page.querySelector('a')?.textContent).toBe('Riverton ERP');
    });

    it('says when a linked record no longer exists', async () => {
      find.mockResolvedValue(null);

      expect(shownText(await renderValue('recordLink', { recordId: 'r-gone' }))).toBe('A record that no longer exists');
    });

    it('shows a value of an unknown type as stored, read-only, with a note', async () => {
      const page = await renderValue('hologram', { beam: 'blue', angle: 42 });

      expect(JSON.parse(page.querySelector('pre')!.textContent!)).toEqual({ beam: 'blue', angle: 42 });
      expect(page.querySelector('.help')?.textContent).toContain('doesn’t know the field type “hologram”');
      expect(page.querySelector('input, textarea, button')).toBeNull();
    });
  });
});
