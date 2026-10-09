import type { SuggestedEmail, UserSummary } from '../api/types';
import { type Role, daysBefore, dayWords, highestRole, longDate, timeOf, who } from './admin-words';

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

/** Last sign-in, as the register says it: "Today, 08:12" over "Oct 3, 2026"; "Sep 24, 2026" over "9 days ago"; "Never" over when it was created. */
export function seenWords(user: Pick<UserSummary, 'lastSignInAt' | 'created'>, now: Date): { readonly main: string; readonly sub: string } {
  if (!user.lastSignInAt) {
    return { main: 'Never', sub: user.created ? `Created ${longDate(new Date(user.created.at))}` : '' };
  }

  const at = new Date(user.lastSignInAt);
  const days = daysBefore(at, now);
  if (days <= 1) {
    return { main: `${days === 0 ? 'Today' : 'Yesterday'}, ${timeOf(at)}`, sub: longDate(at) };
  }

  return { main: longDate(at), sub: `${days} days ago` };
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
