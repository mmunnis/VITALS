import type { AuthMode, MicrosoftRefusal, SignInAccount, SignInSettings, SignInTest } from '../api/types';
import type { IconName } from '../shared/icon';
import { count, dayWords, listed, timeOf } from './admin-words';
import { firstName } from './users-words';

/** The modes as the Sign-in page and the overview name them. */
export const MODE_NAMES: Readonly<Record<AuthMode, string>> = { local: 'Local', hybrid: 'Hybrid', sso: 'SSO only' };

/** An Entra ID as Entra shows it: 36 letters, numbers and dashes. */
const GUID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

export function isEntraId(value: string): boolean {
  return GUID.test(value.trim());
}

/** What the page says about a tenant or client ID that isn't one (the API says the same). */
export function idProblem(value: string, field: 'tenantId' | 'clientId'): string | null {
  const text = value.trim();
  return text && !isEntraId(text) ? `Use the ID as Entra shows it: 36 letters, numbers and dashes, like ${field === 'clientId' ? '5b7e2c91-0d4a-…' : '4d1c7a2e-9b3f-…'}` : null;
}

/** What is wrong with an allowed group's object ID, as the API says it: missing, a name, not an ID, or listed twice. */
export function groupProblem(id: string, others: readonly string[]): string | null {
  const text = id.trim();
  if (!text) {
    return 'Enter the group’s Object ID, or remove the row.';
  }

  if (!isEntraId(text)) {
    return text.includes(' ') || !text.includes('-') ? 'That looks like a name. Use the group’s Object ID from Entra: 36 letters, numbers and dashes.' : 'An Object ID has 36 characters, like 3f2a9c1e-7b44-4d0e-9a51-8c6e2f17b3d0.';
  }

  return others.some((other) => other.trim().toLowerCase() === text.toLowerCase()) ? 'This group is already in the list.' : null;
}

/** Why Microsoft sign-ins were refused, in a few words. */
export const REFUSAL_NAMES: Readonly<Record<MicrosoftRefusal, string>> = {
  noAccount: 'No VITALS account',
  deactivated: 'Deactivated',
  linkedElsewhere: 'Linked to another Microsoft account',
  notInGroup: 'Not in an allowed group',
  tooManyGroups: 'Too many groups',
  otherTenant: 'Another organization',
};

/** One line of "When you save": its icon, an optional bold lead, the rest, and a link to an account. */
export interface EffectItem {
  readonly icon: IconName | 'microsoft';
  readonly lead?: string;
  readonly text: string;
  readonly warn?: boolean;
  readonly link?: { readonly label: string; readonly userName: string };
}

/** The active Administrators, from the status. */
export function administrators(accounts: readonly SignInAccount[]): SignInAccount[] {
  return accounts.filter((a) => a.role === 'Administrator');
}

/**
 * What saving a new mode does (the admin sample's "When you save"), from the accounts as they stand: who keeps a password,
 * who is linked and who links at their first Microsoft sign-in, who can't (no email), and that nobody is signed out.
 */
export function modeEffect(saved: AuthMode, chosen: AuthMode, accounts: readonly SignInAccount[]): readonly EffectItem[] {
  const linked = accounts.filter((a) => a.linked);
  const notYet = accounts.filter((a) => !a.linked && a.hasEmail).map((a) => a.displayName);
  const noEmail = accounts.filter((a) => !a.linked && !a.hasEmail);
  const admins = administrators(accounts).map((a) => a.displayName);
  if (chosen === 'sso') {
    const items: EffectItem[] = [
      {
        icon: 'key',
        lead: 'Passwords stop working for everyone except Administrators.',
        text: admins.length === 0 ? '' : ` ${listed(admins)} ${admins.length === 1 ? 'keeps theirs' : 'keep theirs'}, behind a small “Sign in with a VITALS password” link, and every use is audited.`,
      },
      {
        icon: 'link',
        text: `${linked.length} of ${count(accounts.length, 'active account')} ${linked.length === 1 ? 'is' : 'are'} linked.${notYet.length > 0 ? ` The others link at their first Microsoft sign-in, matched by email: ${listed(notYet)}.` : ''}`,
      },
    ];
    if (noEmail.length === 1) {
      const person = noEmail[0]!;
      items.push({
        icon: 'alert',
        warn: true,
        lead: `${person.displayName} has no email`,
        text: `, so their Microsoft account can’t be matched to their VITALS account. They can’t sign in at all until their account has one.`,
        link: { label: `Open ${firstName(person.displayName)}’s account`, userName: person.userName },
      });
    } else if (noEmail.length > 1) {
      items.push({ icon: 'alert', warn: true, lead: `${count(noEmail.length, 'account')} have no email`, text: `, so they can’t be matched to Microsoft accounts. They can’t sign in at all until each has one: ${listed(noEmail.map((a) => a.displayName))}.` });
    }

    items.push({ icon: 'clock', text: 'Nobody is signed out. People already signed in keep their session until it ends.' });
    return items;
  }

  if (chosen === 'hybrid') {
    return [
      { icon: 'microsoft', text: 'A “Sign in with Microsoft” button appears above the password form. Passwords keep working.' },
      {
        icon: 'link',
        text: `Each person’s first Microsoft sign-in links their account, matched by email.${noEmail.length > 0 ? ` Accounts without an email (${listed(noEmail.map((a) => a.displayName))}) can’t link until they have one.` : ''}`,
      },
      ...(saved === 'sso' ? [{ icon: 'key' as const, text: 'Everyone can use a VITALS password again, if they have one.' }] : []),
      { icon: 'clock', text: 'Nobody is signed out.' },
    ];
  }

  return [
    { icon: 'key', lead: 'The Microsoft button goes away.', text: ' Everyone signs in with a VITALS password, so people who only ever use Microsoft will need a password reset from you.' },
    { icon: 'link', text: 'Links to Microsoft are kept, so turning Microsoft sign-in back on needs no relinking.' },
    { icon: 'clock', text: 'Nobody is signed out.' },
  ];
}

/** The status plate's "Refused, 7 days": "2" over "No VITALS account: 1 · Not in an allowed group: 1. Each is …". */
export function refusalWords(status: SignInSettings['status']): { readonly main: string; readonly small: string } {
  if (status.refusedLast7Days === 0) {
    return { main: 'None', small: '' };
  }

  const reasons = status.refusals.map((r) => `${REFUSAL_NAMES[r.reason]}: ${r.count}`).join(' · ');
  return { main: String(status.refusedLast7Days), small: `${reasons}. Each is logged with the Microsoft account it named.` };
}

/** A sign-in moment on the plate: "Today, 08:12", "Yesterday, 16:20", "Sep 29, 10:04". */
export function momentWords(at: string, now: Date): string {
  const moment = new Date(at);
  const day = dayWords(moment, now);
  return `${day[0]!.toUpperCase()}${day.slice(1)}, ${timeOf(moment)}`;
}

/** The connection test's result, in the sample's words: a headline, a sentence, and the checks it made. */
export interface TestWords {
  readonly ok: boolean;
  readonly title: string;
  readonly lead: string;
  readonly checks: readonly { readonly label: string; readonly text: string; readonly state: 'ok' | 'fail' | 'skip' }[];
  readonly said: string | null;
}

export function testWords(test: SignInTest, now: Date): TestWords {
  const tenant = test.tenantName ?? test.tenantId;
  switch (test.outcome) {
    case 'connected':
      return {
        ok: true,
        title: `Microsoft Entra ID answered for ${tenant}`,
        lead: `Checked at ${timeOf(now)} from ${test.server}. Each server signs people in on its own, so each needs to reach Microsoft.`,
        checks: [
          { label: 'Tenant', text: `${test.tenantName ? `${test.tenantName}’s` : 'The tenant’s'} sign-in details loaded from ${test.authority}.`, state: 'ok' },
          { label: 'Client ID', text: 'Microsoft knows this application.', state: 'ok' },
          { label: 'Client secret', text: 'Checked the first time someone signs in with Microsoft. To check it now, sign in with Microsoft in a private window.', state: 'skip' },
        ],
        said: null,
      };
    case 'clientNotFound':
      return {
        ok: false,
        title: `Microsoft doesn’t know this client ID in ${tenant}`,
        lead: 'The tenant is right: its sign-in details loaded. Check the client ID against “Application (client) ID” on the app registration’s Overview page, and that the app is in this tenant.',
        checks: [
          { label: 'Tenant', text: tenant, state: 'ok' },
          { label: 'Client ID', text: 'not found', state: 'fail' },
        ],
        said: test.said,
      };
    case 'tenantNotFound':
      return {
        ok: false,
        title: 'Microsoft doesn’t know this tenant ID',
        lead: 'Check the tenant ID against “Directory (tenant) ID” on the app registration’s Overview page.',
        checks: [],
        said: test.said,
      };
    default:
      return {
        ok: false,
        title: `Couldn’t reach Microsoft from ${test.server}`,
        lead: `Nothing answered from ${test.authority} within 30 seconds. Check that this server can reach it on port 443, through the firewall or the proxy. Every server running VITALS needs to.`,
        checks: [],
        said: test.said,
      };
  }
}
