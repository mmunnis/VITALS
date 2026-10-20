import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { CLOCK } from '../../shared/dates';
import { LookupsService } from '../../shared/lookups.service';
import { RecordNames } from '../../shared/record-names.service';
import { provideFieldTypes } from '../field-types';
import { words } from '../../testing';
import { renderValue, shownText } from '../testing';
import { mailtoHref } from '../links';
import { telHref } from './contact';
import { environmentTag } from './server';

function cells(row: Element): string[] {
  return [...row.querySelectorAll('td')].map((cell) => shownText(cell as HTMLElement));
}

describe('composite field displays', () => {
  beforeEach(() =>
    TestBed.configureTestingModule({
      providers: [
        provideFieldTypes(),
        provideRouter([]),
        { provide: CLOCK, useValue: () => new Date('2026-10-03T12:00:00Z') },
        { provide: LookupsService, useValue: { label: (_category: string, code: string) => code } },
        { provide: RecordNames, useValue: { find: vi.fn() } },
      ],
    }),
  );

  describe('contacts', () => {
    it('shows each contact with a phone link, an email link and whether they are internal', async () => {
      const page = await renderValue('list', [
        { id: 'c1', name: 'Dana Whitfield', role: 'System owner', phone: 'x4412', email: 'dana.whitfield@riverton.example', isInternal: true },
        { id: 'c2', name: 'Northwind Support Desk', role: 'Vendor support', phone: '1-800-555-0142', directoryUrl: 'https://support.northwind.example', isInternal: false },
        { id: 'c4', name: 'Unmarked Vendor', role: 'Vendor support' },
        { id: 'c3', role: 'Nameless' },
      ], { itemType: 'contact' });
      const rows = page.querySelectorAll('tbody tr');

      expect(rows).toHaveLength(3);
      expect(cells(rows[0]!)).toEqual(['Dana Whitfield', 'System owner', 'x4412', 'dana.whitfield@riverton.example', 'Internal']);
      expect(rows[0]!.querySelector('a.mono')?.getAttribute('href')).toBe('tel:x4412');
      expect(rows[0]!.querySelector('a[href^="mailto:"]')?.getAttribute('href')).toBe('mailto:dana.whitfield@riverton.example');
      expect(cells(rows[1]!)).toEqual(['Northwind Support Desk', 'Vendor support', '1-800-555-0142', 'support.northwind.example (opens in a new tab)', 'External']);
      expect(rows[1]!.querySelector('a[target="_blank"]')?.getAttribute('rel')).toBe('noopener noreferrer');
      expect(cells(rows[2]!).at(-1)).toBe('External');
    });

    it('links only phone numbers and addresses that are what they seem', () => {
      expect([telHref('x4412'), telHref('1-800-555-0142'), telHref('call me'), telHref(null)]).toEqual(['tel:x4412', 'tel:18005550142', null, null]);
      expect([mailtoHref('hris@riverton.example'), mailtoHref('not an email')]).toEqual(['mailto:hris@riverton.example', null]);
      expect(['a@b?subject=x', 'a@b,c@d', 'a@b;c@d', 'a@b%3Fbcc=x', 'a<b>@c', '"a"@b', 'a@b&cc=x'].map(mailtoHref)).toEqual([null, null, null, null, null, null, null]);
    });
  });

  describe('servers', () => {
    it('groups servers by environment, in the order the list names them, with host tags and copy buttons', async () => {
      const page = await renderValue('list', [
        { id: 's1', host: 'hrapp-p01.corp.riverton.example', ips: ['10.20.4.11'], role: 'App / SAML connector', environment: 'Production', url: 'https://harbor.riverton.example' },
        { id: 's2', host: 'hrapp-i01.corp.riverton.example', ips: ['10.30.4.11', '10.30.4.12'], role: 'All roles', environment: 'Integration', notes: 'Rebuilt monthly.' },
        { id: 's3', host: 'hrapp-p02.corp.riverton.example', ips: [], environment: 'Production', url: 'javascript:alert(1)' },
      ], { itemType: 'server' });

      expect([...page.querySelectorAll('tr.grp th')].map((th) => shownText(th as HTMLElement))).toEqual(['Production2 servers', 'Integration1 server']);
      const rows = page.querySelectorAll('tbody tr:not(.grp)');
      expect(rows[0]!.querySelector('.atag__k')?.textContent).toBe('PRD');
      expect(rows[0]!.querySelector('.atag__v')?.textContent).toBe('hrapp-p01.corp.riverton.example');
      expect(rows[0]!.querySelector('button')?.getAttribute('aria-label')).toBe('Copy host name hrapp-p01.corp.riverton.example');
      expect(rows[0]!.querySelector('a')?.getAttribute('href')).toBe('https://harbor.riverton.example/');
      expect(rows[1]!.querySelector('a')).toBeNull();
      expect(shownText(rows[1]!.querySelector('td[data-label="URL"]')!)).toBe('javascript:alert(1)');
      expect(cells(rows[2]!).slice(1, 3)).toEqual(['10.30.4.11, 10.30.4.12', 'All roles Rebuilt monthly.']);
    });

    it('puts each environment in its own table body with a row-group header', async () => {
      const page = await renderValue('list', [
        { id: 's1', host: 'a', environment: 'Production' },
        { id: 's2', host: 'b', environment: 'Integration' },
        { id: 's3', host: 'c', environment: 'Production' },
      ], { itemType: 'server' });

      const bodies = [...page.querySelectorAll('tbody')];
      expect(bodies.map((body) => shownText(body.querySelector('th[scope="rowgroup"]') as HTMLElement))).toEqual(['Production2 servers', 'Integration1 server']);
      expect(bodies.map((body) => body.querySelectorAll('tr:not(.grp)').length)).toEqual([2, 1]);
      expect(page.querySelector('th[scope="colgroup"]')).toBeNull();
    });

    it('shows the columns a template chooses, with the notes under the DNS aliases when there is no role', async () => {
      const page = await renderValue('list', [
        { id: 's1', host: 'sqlclus01-n1.corp.riverton.example', aliases: ['hrsql-p02.corp.riverton.example'], platform: 'virtual', environment: 'Production', notes: 'Its name before the 2025 move', ips: ['10.20.6.31'] },
        { id: 's2', host: 'sqlclus01-n2.corp.riverton.example', platform: 'virtual', environment: 'Production' },
      ], { itemType: 'server', itemSettings: { columns: ['host', 'aliases', 'platform', 'environment'] } });

      expect([...page.querySelectorAll('thead th')].map((th) => th.textContent)).toEqual(['Host', 'DNS aliases', 'Platform']);
      expect(page.querySelector('tr.grp th')?.getAttribute('colspan')).toBe('3');
      const rows = page.querySelectorAll('tbody tr:not(.grp)');
      expect([...rows[0]!.querySelectorAll('td')].map((cell) => words(cell))).toEqual(['PRD sqlclus01-n1.corp.riverton.example', 'hrsql-p02.corp.riverton.example Its name before the 2025 move', 'Virtual']);
      expect([...rows[1]!.querySelectorAll('td')].map((cell) => words(cell))).toEqual(['PRD sqlclus01-n2.corp.riverton.example', 'None', 'Virtual']);
    });

    it('tags environments as people abbreviate them', () => {
      expect(['Production', 'Integration', 'Development', 'Staging', 'Disaster recovery', null].map(environmentTag)).toEqual(['PRD', 'INT', 'DEV', 'STG', 'DIS', 'HOST']);
    });
  });

  describe('certificates and secrets', () => {
    it('shows a certificate’s details and how soon it expires', async () => {
      const page = await renderValue('list', [
        { id: 'k1', subject: 'harbor.riverton.example', issuer: 'Sectigo RSA OV', thumbprint: '9F:3A', expiresOn: '2026-10-15', installedOn: 'vip-harbor-443', renewalNotes: 'Request through the PKI form.' },
      ], { itemType: 'certificate' });

      expect(page.querySelector('.cs__name')?.textContent).toBe('harbor.riverton.example');
      expect([...page.querySelectorAll('.cs__meta dd')].map((dd) => dd.textContent)).toEqual(['Sectigo RSA OV', '9F:3A', 'vip-harbor-443', 'Oct 15, 2026 (12 days)', 'Request through the PKI form.']);
      expect(page.querySelector('.dtag')?.textContent?.replace(/\s/g, '')).toBe('Warning12d');
    });

    it('names each certificate and secret plate by its name, and says "today" for an expiry dated today', async () => {
      const certificates = await renderValue('list', [
        { id: 'k1', subject: 'harbor.riverton.example', expiresOn: '2026-10-03' },
        { id: 'k2', subject: 'pay.riverton.example', expiresOn: '2026-10-04' },
      ], { itemType: 'certificate' });
      const secrets = await renderValue('list', [{ id: 'a1', name: 'svc_harbor_sftp', expiresOn: '2026-10-03', hasStoredValue: true }], { itemType: 'secret' });

      for (const article of [...certificates.querySelectorAll('article'), ...secrets.querySelectorAll('article')]) {
        const name = article.querySelector('.cs__name')!;
        expect(name.id).not.toBe('');
        expect(article.getAttribute('aria-labelledby')).toBe(name.id);
      }

      const ids = [...certificates.querySelectorAll('.cs__name'), ...secrets.querySelectorAll('.cs__name')].map((name) => name.id);
      expect(new Set(ids).size).toBe(3);
      expect([...certificates.querySelectorAll('.cs__meta dd')].map((dd) => dd.textContent)).toEqual(['Oct 3, 2026 (today)', 'Oct 4, 2026 (1 day)']);
      expect([...secrets.querySelectorAll('.cs__meta dd')][0]!.textContent).toBe('Oct 3, 2026 (today)');
    });

    it('shows a secret’s details, never a value, and says whether one is stored', async () => {
      const page = await renderValue('list', [
        { id: 'a1', name: 'svc_harbor_sftp', usedBy: 'Payroll export feed', location: 'kv/apps/harbor/sftp', owner: 'Dana Whitfield', expiresOn: '2026-10-31', hasStoredValue: true },
        { id: 'a2', name: 'Northwind API client secret', expiresOn: '2026-09-30', hasStoredValue: false },
      ], { itemType: 'secret' });
      const cards = page.querySelectorAll('.cs');

      expect(cards[0]!.querySelector('.cs__name')?.textContent).toBe('svc_harbor_sftp');
      expect(cards[0]!.querySelector('.span-3 .stag')?.textContent?.trim()).toBe('Value stored');
      expect(cards[0]!.querySelector('.span-3 .logged')?.textContent).toBe('Editors and administrators can reveal it.');
      expect(shownText(cards[1]!.querySelector('.span-3 dd')!)).toBe('No value stored in VITALS.');
      expect(cards[1]!.querySelector('.dtag')?.textContent?.replace(/\s/g, '')).toBe('Expired3d');
      expect(cards[0]!.querySelector('app-secret-value')).not.toBeNull();
    });
  });

  describe('lists and tables', () => {
    it('lists plain values one per line, each by its type, leaving out empty ones', async () => {
      const page = await renderValue('list', [{ url: 'https://git.riverton.example/apps/permit-portal', label: 'permit-portal' }, { url: '' }], { itemType: 'url' });

      expect([...page.querySelectorAll('.vlist > li')].map((li) => shownText(li as HTMLElement))).toEqual(['permit-portal (opens in a new tab)']);
    });

    it('shows the items of a list whose item type is unknown as stored', async () => {
      const page = await renderValue('list', [{ beam: 'blue' }], { itemType: 'hologram' });

      expect(page.querySelector('.vlist pre.raw')).not.toBeNull();
    });

    it('shows a table’s columns from its settings and each cell by its column’s type', async () => {
      const page = await renderValue('table', [
        { id: 'r1', port: 22, host: 'sftp.northwind.example', open: true },
        { id: 'r2', port: 443, host: '', open: false },
      ], {
        columns: [
          { key: 'host', label: 'Host', type: 'hostName' },
          { key: 'port', label: 'Port', type: 'number' },
          { key: 'open', label: 'Open', type: 'checkbox' },
          { key: 'beam', label: 'Beam', type: 'hologram' },
        ],
      });

      expect([...page.querySelectorAll('th')].map((th) => th.textContent)).toEqual(['Host', 'Port', 'Open', 'Beam']);
      const rows = page.querySelectorAll('tbody tr');
      expect(rows[0]!.querySelector('.atag__v')?.textContent).toBe('sftp.northwind.example');
      expect(cells(rows[1]!)).toEqual(['—', '443', 'No', '—']);
    });
  });
});
