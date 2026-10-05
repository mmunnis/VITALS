import { type Signal, effect, signal, untracked } from '@angular/core';

/** A list's text filter waits this long after the last key before it asks the API. */
export const FILTER_DELAY_MS = 250;

/** The source's value once it has been still for `ms` milliseconds: typing in a filter asks the API once, not per key. */
export function debounced<T>(source: Signal<T>, ms: number): Signal<T> {
  const settled = signal(untracked(source));
  effect((onCleanup) => {
    const value = source();
    const timer = setTimeout(() => settled.set(value), ms);
    onCleanup(() => clearTimeout(timer));
  });
  return settled.asReadonly();
}
