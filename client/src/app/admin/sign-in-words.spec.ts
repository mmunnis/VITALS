import type { SignInTest } from '../api/types';
import { groupProblem, idProblem, modeEffect, momentWords, refusalWords, testWords } from './sign-in-words';
import { NOW, SIGN_IN_ACCOUNTS, at, signInSettings } from './testing';

function said(items: ReturnType<typeof modeEffect>): string[] {
  return items.map((i) => `${i.lead ?? ''}${i.text}${i.link ? ` [${i.link.label} → ${i.link.userName}]` : ''}`);
}

describe('the Sign-in page’s words', () => {
  it('says what SSO only does to everyone, and who can’t sign in at all', () => {
    expect(said(modeEffect('hybrid', 'sso', SIGN_IN_ACCOUNTS))).toEqual([
      'Passwords stop working for everyone except Administrators. Marcus Lee and Sam Whitaker keep theirs, behind a small “Sign in with a VITALS password” link, and every use is audited.',
      '7 of 11 active accounts are linked. The others link at their first Microsoft sign-in, matched by email: Grace Liu, Jordan Castillo and Tomás Reyes.',
      'Rob Tanaka has no email, so their Microsoft account can’t be matched to their VITALS account. They can’t sign in at all until their account has one. [Open Rob’s account → rtanaka]',
      'Nobody is signed out. People already signed in keep their session until it ends.',
    ]);
    expect(modeEffect('hybrid', 'sso', SIGN_IN_ACCOUNTS)[2]!.warn).toBe(true);
  });

  it('says what Hybrid and Local do', () => {
    expect(said(modeEffect('local', 'hybrid', SIGN_IN_ACCOUNTS))).toEqual([
      'A “Sign in with Microsoft” button appears above the password form. Passwords keep working.',
      'Each person’s first Microsoft sign-in links their account, matched by email. Accounts without an email (Rob Tanaka) can’t link until they have one.',
      'Nobody is signed out.',
    ]);
    expect(said(modeEffect('sso', 'hybrid', SIGN_IN_ACCOUNTS))).toContain('Everyone can use a VITALS password again, if they have one.');
    expect(said(modeEffect('hybrid', 'local', SIGN_IN_ACCOUNTS))).toEqual([
      'The Microsoft button goes away. Everyone signs in with a VITALS password, so people who only ever use Microsoft will need a password reset from you.',
      'Links to Microsoft are kept, so turning Microsoft sign-in back on needs no relinking.',
      'Nobody is signed out.',
    ]);
  });

  it('checks IDs and groups as the API does', () => {
    expect(idProblem('Riverton County', 'tenantId')).toBe('Use the ID as Entra shows it: 36 letters, numbers and dashes, like 4d1c7a2e-9b3f-…');
    expect(idProblem('5b7e2c91', 'clientId')).toBe('Use the ID as Entra shows it: 36 letters, numbers and dashes, like 5b7e2c91-0d4a-…');
    expect(idProblem(' 4D1C7A2E-9B3F-4E8A-A6D2-71F0C5B38E94 ', 'tenantId')).toBeNull();
    expect(idProblem('', 'tenantId')).toBeNull();
    expect(groupProblem('', [])).toBe('Enter the group’s Object ID, or remove the row.');
    expect(groupProblem('IT Operations on-call', [])).toBe('That looks like a name. Use the group’s Object ID from Entra: 36 letters, numbers and dashes.');
    expect(groupProblem('3f2a9c1e-7b44-4d0e-9a51', [])).toBe('An Object ID has 36 characters, like 3f2a9c1e-7b44-4d0e-9a51-8c6e2f17b3d0.');
    expect(groupProblem('3F2A9C1E-7B44-4D0E-9A51-8C6E2F17B3D0', ['3f2a9c1e-7b44-4d0e-9a51-8c6e2f17b3d0'])).toBe('This group is already in the list.');
    expect(groupProblem('3f2a9c1e-7b44-4d0e-9a51-8c6e2f17b3d0', [])).toBeNull();
  });

  it('counts refusals by reason, and says sign-in moments by day', () => {
    expect(refusalWords(signInSettings().status)).toEqual({ main: '2', small: 'No VITALS account: 1 · Not in an allowed group: 1. Each is logged with the Microsoft account it named.' });
    expect(refusalWords({ ...signInSettings().status, refusedLast7Days: 0, refusals: [] })).toEqual({ main: 'None', small: '' });
    expect(momentWords(at(10, 3, 8, 12), NOW)).toBe('Today, 08:12');
    expect(momentWords(at(10, 2, 16, 20), NOW)).toBe('Yesterday, 16:20');
    expect(momentWords(at(9, 29, 10, 4), NOW)).toBe('Sep 29, 10:04');
  });

  it('says how the connection test went', () => {
    const test: SignInTest = { outcome: 'connected', server: 'vitals-app-01', at: at(10, 3, 14, 32), authority: 'login.microsoftonline.com', tenantId: '4d1c7a2e-9b3f-4e8a-a6d2-71f0c5b38e94', tenantName: 'Riverton County', address: 'https://login.microsoftonline.com/x', said: null };

    const ok = testWords(test, NOW);
    const notFound = testWords({ ...test, outcome: 'clientNotFound', said: 'AADSTS700016: Application with identifier …' }, NOW);
    const down = testWords({ ...test, outcome: 'unreachable', tenantName: null, said: 'GET https://login.microsoftonline.com/x · timed out' }, NOW);
    const noTenant = testWords({ ...test, outcome: 'tenantNotFound', said: 'AADSTS90002: Tenant not found.' }, NOW);

    expect([ok.ok, ok.title, ok.lead]).toEqual([true, 'Microsoft Entra ID answered for Riverton County', 'Checked at 14:32 from vitals-app-01. Each server signs people in on its own, so each needs to reach Microsoft.']);
    expect(ok.checks.map((c) => `${c.state}: ${c.label} · ${c.text}`)).toEqual([
      'ok: Tenant · Riverton County’s sign-in details loaded from login.microsoftonline.com.',
      'ok: Client ID · Microsoft knows this application.',
      'skip: Client secret · Checked the first time someone signs in with Microsoft. To check it now, sign in with Microsoft in a private window.',
    ]);
    expect([notFound.ok, notFound.title, notFound.said]).toEqual([false, 'Microsoft doesn’t know this client ID in Riverton County', 'AADSTS700016: Application with identifier …']);
    expect(notFound.checks.map((c) => `${c.state}: ${c.label} · ${c.text}`)).toEqual(['ok: Tenant · Riverton County', 'fail: Client ID · not found']);
    expect([down.title, down.lead]).toEqual([
      'Couldn’t reach Microsoft from vitals-app-01',
      'Nothing answered from login.microsoftonline.com within 30 seconds. Check that this server can reach it on port 443, through the firewall or the proxy. Every server running VITALS needs to.',
    ]);
    expect(noTenant.title).toBe('Microsoft doesn’t know this tenant ID');
  });
});
