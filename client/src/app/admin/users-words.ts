import type { AuthMode, MicrosoftLinkEvent, SuggestedEmail, UserChange, UserDetail, UserRecord, UserSummary } from '../api/types';
import { type Role, daysBefore, dayWords, highestRole, listed, longDate, timeOf, who } from './admin-words';

/** The first name, as the samples address people ("Rob", "Dana"). */
export function firstName(name: string): string {
  return name.trim().split(/\s+/)[0] ?? name;
}

/** "Administrator, also Editor and Reader", "Editor, also Reader", "Reader": a role as a screen reader hears it. */
export function roleText(role: Role | null): string {
  return role === 'Administrator' ? 'Administrator, also Editor and Reader' : role === 'Editor' ? 'Editor, also Reader' : (role ?? 'No role');
}

/** The roles an account is saved with for one role: the role and those below it, as each includes them. */
export function rolesFor(role: Role): string[] {
  return ['Reader', 'Editor', 'Administrator'].slice(0, ['Reader', 'Editor', 'Administrator'].indexOf(role) + 1);
}

/** An account's highest role. */
export function roleOf(user: Pick<UserSummary, 'roles'>): Role | null {
  return highestRole(user.roles);
}

/**
 * Last sign-in, as the register says it: "Today, 08:12" over "Oct 3, 2026"; "Sep 24, 2026" over "9 days ago"; "Never"
 * over when it was created. Once VITALS knows how the person signed in, that is the second line ("With Microsoft").
 */
export function seenWords(user: Pick<UserSummary, 'lastSignInAt' | 'created' | 'lastSignInWith'>, now: Date): { readonly main: string; readonly sub: string } {
  if (!user.lastSignInAt) {
    return { main: 'Never', sub: user.created ? `Created ${longDate(new Date(user.created.at))}` : '' };
  }

  const at = new Date(user.lastSignInAt);
  const days = daysBefore(at, now);
  const how = user.lastSignInWith === 'microsoft' ? 'With Microsoft' : user.lastSignInWith === 'password' ? 'With a password' : null;
  if (days <= 1) {
    return { main: `${days === 0 ? 'Today' : 'Yesterday'}, ${timeOf(at)}`, sub: how ?? longDate(at) };
  }

  return { main: longDate(at), sub: how ?? `${days} days ago` };
}

/** The modes, as the account pages name them. */
const MODES: Readonly<Record<AuthMode, string>> = { local: 'Local', hybrid: 'Hybrid', sso: 'SSO only' };

/**
 * The Users list's Microsoft column (the SSO samples): linked since a day; can't link (no email to match); or not linked,
 * because the account is deactivated, was unlinked (when and by whom), or links at its first Microsoft sign-in.
 */
export function microsoftWords(user: Pick<UserSummary, 'microsoft' | 'email' | 'isActive' | 'unlinked'>, meId: string | undefined, now: Date): { readonly kind: 'on' | 'off' | 'no'; readonly label: string; readonly sub: string } {
  if (user.microsoft) {
    return { kind: 'on', label: 'Linked', sub: user.microsoft.linkedAt ? `Since ${dayWords(new Date(user.microsoft.linkedAt), now)}` : '' };
  }

  if (!user.email) {
    return { kind: 'no', label: 'Can’t link', sub: 'No email to match' };
  }

  if (!user.isActive) {
    return { kind: 'off', label: 'Not linked', sub: 'Deactivated' };
  }

  if (user.unlinked) {
    return { kind: 'off', label: 'Not linked', sub: `Unlinked ${dayWords(new Date(user.unlinked.at), now)} by ${who(user.unlinked, meId)}` };
  }

  return { kind: 'off', label: 'Not linked', sub: 'Links at first sign-in' };
}

/** The account page's Microsoft panel, in words: its lead, and how the person signs in now. */
export function microsoftLead(detail: UserDetail, meId: string | undefined, now: Date): { readonly main: string; readonly email: string | null; readonly tail: string; readonly small: string } {
  const user = detail.user;
  const first = firstName(user.displayName);
  const mode = detail.microsoft.mode;
  if (user.microsoft) {
    return {
      main: 'Linked to Microsoft as ',
      email: user.microsoft.email,
      tail: user.microsoft.linkedAt ? ` on ${longDate(new Date(user.microsoft.linkedAt))}.` : '.',
      small: 'Later sign-ins match on the link, not the email, so a changed email doesn’t break it.',
    };
  }

  if (!user.email) {
    return {
      main: 'Not linked, and can’t be yet.',
      email: null,
      tail: '',
      small: mode === 'sso' ? `Sign-in is SSO only, so ${first} can’t sign in with Microsoft until the account has an email.` : `${first} signs in with a password while sign-in is ${MODES[mode]}. In SSO only, ${first} couldn’t sign in at all.`,
    };
  }

  if (user.unlinked) {
    const at = new Date(user.unlinked.at);
    return {
      main: `Not linked. Unlinked ${dayWords(at, now)} at ${timeOf(at)} by ${who(user.unlinked, meId)}.`,
      email: null,
      tail: '',
      small: `${first} links again at the next Microsoft sign-in, to the Microsoft account whose email is ${user.email}.`,
    };
  }

  return {
    main: `Not linked yet. It links at ${first}’s first Microsoft sign-in.`,
    email: null,
    tail: '',
    small: user.lastSignInAt ? `${first} has only signed in with a password so far.` : `${first} hasn’t signed in yet.`,
  };
}

/** How the person can sign in now: "Microsoft or a password", "A password only", "Microsoft", … */
export function signsInWith(detail: UserDetail): string {
  const user = detail.user;
  const admin = roleOf(user) === 'Administrator';
  switch (detail.microsoft.mode) {
    case 'local':
      return 'A password only';
    case 'hybrid':
      return user.email || user.microsoft ? 'Microsoft or a password' : 'A password only';
    default:
      if (!user.email && !user.microsoft) {
        return admin ? 'A password, from the small link' : 'Nothing, until the account has an email';
      }

      return admin ? 'Microsoft, or a password from the small link' : 'Microsoft';
  }
}

/** One entry of the link history: what happened, in a sentence, and the Microsoft account it was about. */
export function linkEventWords(event: MicrosoftLinkEvent, user: UserSummary, meId: string | undefined): { readonly kind: 'link' | 'unlink' | 'fail'; readonly label: string; readonly what: string; readonly about: string } {
  const first = user.id === meId ? 'you' : firstName(user.displayName);
  const whose = user.id === meId ? 'your' : `${first}’s`;
  const object = event.objectId ? `object ID ${event.objectId.slice(0, 8)}…` : null;
  const about = [event.email, object].filter(Boolean).join(' · ');
  switch (event.kind) {
    case 'linked':
      return { kind: 'link', label: 'Linked', what: `At ${whose} first Microsoft sign-in, matched by email`, about };
    case 'unlinked':
      return { kind: 'unlink', label: 'Unlinked', what: `By ${who(event, meId)}. ${user.id === meId ? 'You link' : `${first} links`} again at the next Microsoft sign-in.`, about };
    default:
      switch (event.reason) {
        case 'linkedElsewhere':
          return { kind: 'fail', label: 'Refused', what: `A different Microsoft account tried to sign in as ${first}. This account is linked to object ID ${event.linkedObjectId?.slice(0, 8) ?? ''}…`, about };
        case 'deactivated':
          return { kind: 'fail', label: 'Refused', what: `Microsoft signed in as ${first}, and VITALS refused: the account is deactivated.`, about };
        case 'tooManyGroups':
          return { kind: 'fail', label: 'Refused', what: `${whose[0]!.toUpperCase()}${whose.slice(1)} Microsoft account is in too many groups for VITALS to check.`, about };
        default:
          return { kind: 'fail', label: 'Refused', what: `${whose[0]!.toUpperCase()}${whose.slice(1)} Microsoft account isn’t in an allowed group.`, about };
      }
  }
}

/** An account's status: active, locked out until when, or deactivated (when and by whom). */
export function statusWords(user: Pick<UserSummary, 'isActive' | 'lockedOutUntil' | 'deactivated'>, meId: string | undefined, now: Date): { readonly kind: 'active' | 'locked' | 'off'; readonly sub: string } {
  if (!user.isActive) {
    const change = user.deactivated;
    const day = change ? dayWords(new Date(change.at), now) : '';
    return { kind: 'off', sub: change ? `${day[0]!.toUpperCase()}${day.slice(1)} by ${who(change, meId)}` : '' };
  }

  if (user.lockedOutUntil) {
    return { kind: 'locked', sub: `Until ${timeOf(new Date(user.lockedOutUntil))}, after 5 wrong passwords` };
  }

  return { kind: 'active', sub: '' };
}

/**
 * What a suggested address is, in a sentence: "Fleetwise Maintenance lists rob.tanaka@riverton.example for its owner,
 * Rob Tanaka" (with "and 2 more records" when several give it). Null when there is none.
 */
export function suggestionWords(suggestion: SuggestedEmail | undefined, name: string): { readonly lead: string; readonly email: string; readonly tail: string } | null {
  if (!suggestion?.email || suggestion.records.length === 0) {
    return null;
  }

  const first = suggestion.records[0]!;
  const more = suggestion.records.length - 1;
  const lead = more === 0 ? `${first.name} lists ` : `${first.name} and ${more === 1 ? '1 more record' : `${more} more records`} list `;
  return { lead, email: suggestion.email, tail: ` for ${more === 0 ? 'its' : 'their'} ${first.role === 'owner' ? 'owner' : 'internal contact'}, ${name}` };
}

/**
 * The records with the account's email, in a line: "Owner of Harbor HR · internal contact on 2 of Harbor HR’s
 * components". Null when there are none.
 */
export function recordsWords(records: readonly UserRecord[]): string | null {
  const systems = records.filter((r) => r.kind === 'system');
  const owned = systems.filter((r) => r.roles.includes('owner')).map((r) => r.name);
  const contact = systems.filter((r) => !r.roles.includes('owner')).map((r) => r.name);
  const parts: string[] = [];
  if (owned.length > 0) {
    parts.push(`owner of ${listed(owned)}`);
  }

  if (contact.length > 0) {
    parts.push(`internal contact on ${listed(contact)}`);
  }

  const bySystem = new Map<string, UserRecord[]>();
  for (const component of records.filter((r) => r.kind === 'component')) {
    bySystem.set(component.systemName, [...(bySystem.get(component.systemName) ?? []), component]);
  }

  for (const [system, components] of bySystem) {
    const roles = new Set(components.flatMap((c) => c.roles));
    const role = roles.size === 1 && roles.has('owner') ? 'owner' : roles.has('owner') ? 'owner or internal contact' : 'internal contact';
    parts.push(`${role} on ${components.length === 1 ? components[0]!.name : `${components.length} of ${system}’s components`}`);
  }

  const line = parts.join(' · ');
  return line ? `${line[0]!.toUpperCase()}${line.slice(1)}` : null;
}

/** How the password came to be: "Set when the account was created", "Reset Mar 9, 2026 by you", "Changed by Ana, Jun 3, 2026". */
export function passwordWords(detail: UserDetail, meId: string | undefined): string {
  const { password, user } = detail;
  if (password.event === 'created' || !password.at) {
    return 'Set when the account was created';
  }

  const day = longDate(new Date(password.at));
  if (password.event === 'reset') {
    return `Reset ${day} by ${who({ byId: password.byId, byName: password.byName ?? '' }, meId)}`;
  }

  return `Changed by ${user.id === meId ? 'you' : firstName(user.displayName)}, ${day}`;
}

/** When the account was created and by whom: "Jan 14, 2025 by you", "Jan 14, 2025, when VITALS was installed". */
export function createdWords(created: UserChange | null, meId: string | undefined): string {
  if (!created) {
    return 'Before VITALS kept a history';
  }

  const day = longDate(new Date(created.at));
  return created.byId === null ? `${day}, when VITALS was installed` : `${day} by ${who(created, meId)}`;
}
