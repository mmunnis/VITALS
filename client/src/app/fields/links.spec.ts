import { mailtoHref, safeLink } from './links';

describe('safeLink', () => {
  it('links http and https addresses, which leave VITALS', () => {
    expect(safeLink('https://support.northwind.example')).toEqual({ href: 'https://support.northwind.example/', external: true });
    expect(safeLink(' http://harbor.riverton.example/saml/acs ')).toEqual({ href: 'http://harbor.riverton.example/saml/acs', external: true });
  });

  it('links mailto addresses in place', () => {
    expect(safeLink('mailto:hris@riverton.example')).toEqual({ href: 'mailto:hris@riverton.example', external: false });
  });

  it('keeps only the address of a mailto link: a query that could add recipients, a subject or a body is dropped', () => {
    expect(safeLink('mailto:hris@riverton.example?bcc=boss@evil.example&body=hi')).toEqual({ href: 'mailto:hris@riverton.example', external: false });
    expect(safeLink('MAILTO:hris@riverton.example?subject=x')).toEqual({ href: 'mailto:hris@riverton.example', external: false });
  });

  it.each([
    'mailto:hris@riverton.example%0D%0Abcc:boss@evil.example',
    'mailto:hris@riverton.example&body=hi',
    'mailto:a@b.example,c@d.example',
    'mailto:a@b.example;c@d.example',
    'mailto:?to=a@b.example',
    'mailto:',
    'mailto:not an address',
  ])('shows %s as text, since its address isn’t plainly one address', (url) => {
    expect(safeLink(url)).toBeNull();
  });

  it('writes an email address as a mailto link only when it is plainly one address', () => {
    expect(mailtoHref('hris@riverton.example')).toBe('mailto:hris@riverton.example');
    expect(['a@b?subject=x', 'a@b,c@d', 'a b@c', null].map(mailtoHref)).toEqual([null, null, null, null]);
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
