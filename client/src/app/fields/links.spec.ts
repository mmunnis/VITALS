import { safeLink } from './links';

describe('safeLink', () => {
  it('links http and https addresses, which leave VITALS', () => {
    expect(safeLink('https://support.northwind.example')).toEqual({ href: 'https://support.northwind.example/', external: true });
    expect(safeLink(' http://harbor.riverton.example/saml/acs ')).toEqual({ href: 'http://harbor.riverton.example/saml/acs', external: true });
  });

  it('links mailto addresses in place', () => {
    expect(safeLink('mailto:hris@riverton.example')).toEqual({ href: 'mailto:hris@riverton.example', external: false });
  });

  it.each([
    'javascript:alert(1)',
    'JAVASCRIPT:alert(1)',
    ' javascript:alert(1)',
    'data:text/html,<script>alert(1)</script>',
    'file:///etc/passwd',
    'vbscript:msgbox(1)',
    'ftp://files.riverton.example',
    '/systems/123',
    '//evil.example',
    'support.northwind.example',
    'https://bank.example@evil.example',
    'https://user:secret@harbor.riverton.example',
    '',
    '   ',
  ])('shows %s as text', (url) => {
    expect(safeLink(url)).toBeNull();
  });

  it('shows anything that isn’t a string as text', () => {
    expect(safeLink(null)).toBeNull();
    expect(safeLink({ url: 'https://example.org' })).toBeNull();
  });
});
