import type { LookupValue } from '../api/types';
import { listed } from './admin-words';

/** The longest organization name Settings takes. */
export const ORGANIZATION_NAME_MAX = 80;

/** What is wrong with a public address as typed (the settings sample), or a warning about plain HTTP. */
export function addressCheck(value: string, required: boolean): { readonly error: string | null; readonly warning: string | null } {
  const address = value.trim();
  if (!address) {
    return { error: required ? 'Enter the public address. Reminders are on, and every email link needs it.' : null, warning: null };
  }

  if (!/^https?:\/\//i.test(address)) {
    return { error: 'Start with https:// so the address works as a link, for example https://vitals.example.org.', warning: null };
  }

  const parts = /^https?:\/\/([^/\\?#\s]+)(.*)$/i.exec(address);
  if (!parts || (!parts[1]!.includes('.') && !/^localhost(:\d+)?$/i.test(parts[1]!)) || parts[1]!.includes('@')) {
    return { error: 'That isn’t a full address. Use the name people type, like https://vitals.example.org.', warning: null };
  }

  if (parts[2] && parts[2] !== '/') {
    return { error: `Leave out “${parts[2]}”. Use only the start of the address, up to the server’s name; VITALS adds the rest of each link.`, warning: null };
  }

  return {
    error: null,
    warning: /^http:/i.test(address) ? 'Links will use plain HTTP, so anyone on the network can read where they go. Use https:// if VITALS has a certificate.' : null,
  };
}

/** What is wrong with a default review cycle as typed, if anything. */
export function cycleCheck(value: string): string | null {
  const days = value.trim();
  return /^\d+$/.test(days) && Number(days) >= 1 && Number(days) <= 3650 ? null : 'Use a whole number of days from 1 to 3650.';
}

/** The fewest and most days sign-in activity can be kept (the audit history spec, 3.4). */
export const KEEP_MIN = 30;
export const KEEP_MAX = 3650;

/** What is wrong with "Keep sign-in activity for" as typed, if anything. */
export function keepCheck(value: string): string | null {
  const days = value.trim().replace(/,/g, '');
  if (!days) {
    return 'Enter how many days to keep sign-in activity, from 30 to 3,650.';
  }

  return /^\d+$/.test(days) && Number(days) >= KEEP_MIN && Number(days) <= KEEP_MAX ? null : 'Use a whole number of days from 30 to 3,650.';
}

/** Which records the default cycle applies to: those of the classes without a cycle of their own. */
export function defaultCycleWords(classes: readonly LookupValue[]): string {
  const without = classes.filter((value) => value.reviewCycleDays === null).map((value) => value.code);
  if (without.length === 0) {
    return 'For a record whose class has no review cycle of its own. Every class has one at the moment, so this applies to no records.';
  }

  return `For a record whose class has no review cycle of its own: ${without.length === 1 ? `class ${without[0]} has none` : `classes ${listed(without)} have none`}, so ${without.length === 1 ? 'its' : 'their'} systems use this.`;
}
