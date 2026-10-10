/**
 * Words added and removed between two texts (the audit history spec, 3.1 and choice 3), worked out in the browser from
 * the old and new values the audit log holds. A small Myers diff over words: a word keeps its inner hyphens, dots,
 * colons and slashes ("three-year", "10.20.4.12", "01:30"), so a changed time or address reads as one change. Spaces
 * between two changes join them, so "annual subscription" → "three-year plan" is one removal and one addition.
 */

/** A run of the text: the same in both, added in the new one, or removed from the old one. */
export interface Piece {
  readonly kind: 'same' | 'add' | 'del';
  readonly text: string;
}

const WORDS = /[\p{L}\p{N}](?:[\p{L}\p{N}_'’.:/@-]*[\p{L}\p{N}])?|\s+|[^\s\p{L}\p{N}]/gu;

/** A text as its words, spaces and marks. */
export function tokens(text: string): string[] {
  return text.match(WORDS) ?? [];
}

/** The shortest edit from `a` to `b` (Myers), as runs of equal, added and removed tokens. */
export function diff<T>(a: readonly T[], b: readonly T[], same: (x: T, y: T) => boolean = (x, y) => x === y): { kind: Piece['kind']; items: T[] }[] {
  // The common start and end need no search.
  let start = 0;
  while (start < a.length && start < b.length && same(a[start]!, b[start]!)) {
    start++;
  }

  let endA = a.length;
  let endB = b.length;
  while (endA > start && endB > start && same(a[endA - 1]!, b[endB - 1]!)) {
    endA--;
    endB--;
  }

  const n = endA - start;
  const m = endB - start;
  const max = n + m;
  const offset = max + 1;
  const v = new Array<number>(2 * max + 3).fill(0);
  const trace: number[][] = [];
  let found = n === 0 && m === 0;
  for (let d = 0; d <= max && !found; d++) {
    trace.push(v.slice());
    for (let k = -d; k <= d; k += 2) {
      let x = k === -d || (k !== d && v[offset + k - 1]! < v[offset + k + 1]!) ? v[offset + k + 1]! : v[offset + k - 1]! + 1;
      let y = x - k;
      while (x < n && y < m && same(a[start + x]!, b[start + y]!)) {
        x++;
        y++;
      }

      v[offset + k] = x;
      if (x >= n && y >= m) {
        found = true;
        break;
      }
    }
  }

  // Back from the end: each step of the trace is one insertion or deletion, after a run of equal tokens.
  const steps: { kind: Piece['kind']; item: T }[] = [];
  let x = n;
  let y = m;
  for (let d = trace.length - 1; d >= 0 && (x > 0 || y > 0); d--) {
    const before = trace[d]!;
    const k = x - y;
    const down = k === -d || (k !== d && before[offset + k - 1]! < before[offset + k + 1]!);
    const prevK = down ? k + 1 : k - 1;
    const prevX = before[offset + prevK]!;
    const prevY = prevX - prevK;
    while (x > prevX && y > prevY) {
      steps.push({ kind: 'same', item: a[start + x - 1]! });
      x--;
      y--;
    }

    if (d > 0) {
      if (down) {
        steps.push({ kind: 'add', item: b[start + y - 1]! });
        y--;
      } else {
        steps.push({ kind: 'del', item: a[start + x - 1]! });
        x--;
      }
    }
  }

  while (x > 0 && y > 0) {
    steps.push({ kind: 'same', item: a[start + x - 1]! });
    x--;
    y--;
  }

  steps.reverse();
  const all = [...a.slice(0, start).map((item) => ({ kind: 'same' as const, item })), ...steps, ...a.slice(endA).map((item) => ({ kind: 'same' as const, item }))];
  const runs: { kind: Piece['kind']; items: T[] }[] = [];
  for (const step of all) {
    const last = runs.at(-1);
    if (last && last.kind === step.kind) {
      last.items.push(step.item);
    } else {
      runs.push({ kind: step.kind, items: [step.item] });
    }
  }

  return slide(runs, same);
}

/**
 * Moves each addition or removal that sits between equal runs as far right as it can go and stay the same edit, so it
 * starts after what it follows and ends where its own text ends: a new paragraph is "</p><p>…" after the old one's end,
 * not a stray full stop in the old paragraph and most of the new one.
 */
function slide<T>(runs: { kind: Piece['kind']; items: T[] }[], same: (x: T, y: T) => boolean): { kind: Piece['kind']; items: T[] }[] {
  for (let i = 1; i < runs.length - 1; i++) {
    const before = runs[i - 1]!;
    const run = runs[i]!;
    const after = runs[i + 1]!;
    if (run.kind === 'same' || before.kind !== 'same' || after.kind !== 'same') {
      continue;
    }

    while (after.items.length > 0 && same(run.items[0]!, after.items[0]!)) {
      before.items.push(run.items.shift()!);
      run.items.push(after.items.shift()!);
    }
  }

  return runs.filter((run) => run.items.length > 0).reduce<{ kind: Piece['kind']; items: T[] }[]>((merged, run) => {
    const last = merged.at(-1);
    if (last && last.kind === run.kind) {
      last.items.push(...run.items);
    } else {
      merged.push(run);
    }

    return merged;
  }, []);
}

/** The words of `before` and `after`, each run marked same, added or removed, with removals before additions. */
export function diffWords(before: string, after: string): Piece[] {
  const runs = diff(tokens(before), tokens(after)).map((run) => ({ kind: run.kind, text: run.items.join('') }));

  // Spaces between two changes join them: a removal and an addition each, not a scatter of words.
  const joined: Piece[] = [];
  for (let i = 0; i < runs.length; i++) {
    const run = runs[i]!;
    const prev = joined.at(-1);
    const next = runs[i + 1];
    if (run.kind === 'same' && /^\s+$/.test(run.text) && prev && prev.kind !== 'same' && next && next.kind !== 'same') {
      joined.push({ kind: 'del', text: run.text }, { kind: 'add', text: run.text });
      continue;
    }

    joined.push(run);
  }

  // Neighbouring changes become one removal followed by one addition.
  const pieces: Piece[] = [];
  for (let i = 0; i < joined.length; ) {
    if (joined[i]!.kind === 'same') {
      pieces.push(joined[i]!);
      i++;
      continue;
    }

    let removed = '';
    let added = '';
    while (i < joined.length && joined[i]!.kind !== 'same') {
      if (joined[i]!.kind === 'del') {
        removed += joined[i]!.text;
      } else {
        added += joined[i]!.text;
      }

      i++;
    }

    if (removed) {
      pieces.push({ kind: 'del', text: removed });
    }

    if (added) {
      pieces.push({ kind: 'add', text: added });
    }
  }

  return pieces;
}

/** Whether marking words helps: the two texts share a word. Two unrelated values read better side by side, unmarked. */
export function sharesWords(pieces: readonly Piece[]): boolean {
  return pieces.some((piece) => piece.kind === 'same' && /[\p{L}\p{N}]/u.test(piece.text));
}

const HTML_TOKENS = /<[^>]*>|[^<]+/g;

/**
 * Two pieces of rich text (as the server sanitized them) as one, with words added inside `<ins>` and words removed
 * inside `<del>`. Tags compare as a whole; a tag only the new text has is kept and one only the old text had is
 * dropped, so the result has the new text's structure. Text keeps its entities as the server wrote them.
 */
export function markHtml(before: string, after: string): string {
  const split = (html: string) => (html.match(HTML_TOKENS) ?? []).flatMap((part) => (part.startsWith('<') ? [part] : tokens(part)));
  const runs = diff(split(before), split(after));
  let html = '';
  for (const run of runs) {
    if (run.kind === 'same') {
      html += run.items.join('');
      continue;
    }

    const tag = run.kind === 'add' ? 'ins' : 'del';
    let words = '';
    const flush = () => {
      if (/\S/.test(words)) {
        html += `<${tag}>${words}</${tag}>`;
      } else if (run.kind === 'add') {
        html += words;
      }

      words = '';
    };
    for (const item of run.items) {
      if (item.startsWith('<')) {
        flush();
        if (run.kind === 'add') {
          html += item;
        }
      } else {
        words += item;
      }
    }

    flush();
  }

  return html;
}
