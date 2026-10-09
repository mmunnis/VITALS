import type { Settings } from './draft-model';
import type { PlacedProblem } from './draft-model';

/** A settings object with one setting changed; an empty value (null, '', undefined) takes the setting out. */
export function withSetting(settings: Settings | null, name: string, value: unknown): Settings | null {
  const next: Record<string, unknown> = { ...(settings ?? {}) };
  if (value === null || value === undefined || value === '' || value === false) {
    delete next[name];
  } else {
    next[name] = value;
  }

  return Object.keys(next).length > 0 ? next : null;
}

/** A number typed in a box: a number, or null for nothing (or something that isn't one, kept as typed by the box). */
export function numberOf(text: string): number | null {
  const trimmed = text.trim();
  if (!trimmed) {
    return null;
  }

  const value = Number(trimmed);
  return Number.isFinite(value) ? value : null;
}

/** The message of a problem at a path under the field ("settings.min"), or null. */
export function problemAt(problems: readonly PlacedProblem[], at: string): string | null {
  return problems.find((p) => p.at === at)?.message ?? null;
}

/** The first problem whose path starts with one of these, or null. */
export function problemUnder(problems: readonly PlacedProblem[], ...prefixes: string[]): string | null {
  return problems.find((p) => prefixes.some((prefix) => p.at === prefix || p.at.startsWith(`${prefix}.`) || p.at.startsWith(`${prefix}[`)))?.message ?? null;
}

/** "0 to 50,000", "0 or more", "Up to 50,000", or nothing: a number field's range. */
export function rangeWords(min: unknown, max: unknown): string {
  const lo = typeof min === 'number' ? min : null;
  const hi = typeof max === 'number' ? max : null;
  const n = (value: number) => value.toLocaleString('en-US');
  if (lo !== null && hi !== null) {
    return `${n(lo)} to ${n(hi)}`;
  }

  if (lo !== null) {
    return `${n(lo)} or more`;
  }

  return hi !== null ? `Up to ${n(hi)}` : '';
}
