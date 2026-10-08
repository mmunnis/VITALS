/**
 * Reading a query and the API's snippets on the client (sub-project 4 spec 4b). A snippet is HTML the API built: its
 * text escaped, then each match wrapped in <mark>. It is never put into the page as HTML: `snippetRuns` reads it as
 * runs of text, marked or not, and the templates show each run as text, so nothing the API sends can become markup.
 */

/** The longest query the API takes (SearchQueryParser.MaxLength). */
export const MAX_QUERY = 200;

/** How many words and phrases the API uses; the rest are left out (SearchQueryParser.MaxTerms). */
export const MAX_TERMS = 16;

/** A query taken apart as the API takes it apart: plain words, "quoted phrases" and -excluded words or phrases. */
export interface ParsedQuery {
  readonly words: readonly string[];
  readonly phrases: readonly string[];
  readonly excluded: readonly string[];
}

/** A run of a snippet or title: its text, whether it is marked, and whether the mark is a close spelling. */
export interface Run {
  readonly text: string;
  readonly mark: boolean;
  readonly close: boolean;
}

/** The API's SearchQueryParser, in TypeScript: the same words, phrases and exclusions, the first 16 of them. */
export function parseQuery(query: string): ParsedQuery {
  const words: string[] = [];
  const phrases: string[] = [];
  const excluded: string[] = [];
  const seen = new Set<string>();
  const q = query.slice(0, MAX_QUERY);
  let i = 0;
  while (i < q.length) {
    if (/\s/.test(q[i]!)) {
      i++;
      continue;
    }

    const negated = q[i] === '-' && i + 1 < q.length && !/\s/.test(q[i + 1]!);
    if (negated) {
      i++;
    }

    let term: string;
    let quoted: boolean;
    if (q[i] === '"') {
      const end = q.indexOf('"', i + 1);
      term = end < 0 ? q.slice(i + 1) : q.slice(i + 1, end);
      i = end < 0 ? q.length : end + 1;
      quoted = true;
    } else {
      const start = i;
      while (i < q.length && !/\s/.test(q[i]!) && q[i] !== '"') {
        i++;
      }

      term = q.slice(start, i);
      quoted = false;
    }

    term = term.trim().replace(/\s+/g, ' ');
    const key = (negated ? '-' : quoted ? '"' : '') + term.toLowerCase();
    if (term.length === 0 || (!quoted && term === '-') || seen.has(key)) {
      continue;
    }

    seen.add(key);
    if (words.length + phrases.length + excluded.length >= MAX_TERMS) {
      continue;
    }

    (negated ? excluded : quoted ? phrases : words).push(term);
  }

  return { words, phrases, excluded };
}

/** Lower case with accents taken off, as the index reads words ("Café" is "cafe"). */
export function fold(text: string): string {
  return text.normalize('NFD').replace(/\p{M}/gu, '').toLowerCase();
}

/** The words of a text as the index reads them: runs of letters and digits, folded. */
export function tokens(text: string): string[] {
  return fold(text).match(/[\p{L}\p{N}]+/gu) ?? [];
}

/** The words a query looks for (its words and phrases, not what it leaves out), folded. */
export function queryTokens(query: string): string[] {
  const parsed = parseQuery(query);
  return [...new Set([...parsed.words, ...parsed.phrases].flatMap(tokens))];
}

const ENTITIES: Readonly<Record<string, string>> = { '&amp;': '&', '&lt;': '<', '&gt;': '>', '&quot;': '"', '&#39;': "'" };

/** Escaped text read back: the five entities the API writes, and nothing else. */
function unescape(text: string): string {
  return text.replace(/&(?:amp|lt|gt|quot|#39);/g, (entity) => ENTITIES[entity]!);
}

/**
 * The API's snippet as runs of text. Only the exact tags `<mark>` and `</mark>` mean anything; any other `<` (which the
 * API never sends, since its text is escaped) stays text, as does a stray closing tag.
 */
export function snippetRuns(html: string): { text: string; mark: boolean }[] {
  const runs: { text: string; mark: boolean }[] = [];
  let inMark = false;
  let text = '';
  const flush = () => {
    if (text.length > 0) {
      runs.push({ text: unescape(text), mark: inMark });
    }

    text = '';
  };
  let i = 0;
  while (i < html.length) {
    if (html.startsWith('<mark>', i) && !inMark) {
      flush();
      inMark = true;
      i += 6;
    } else if (html.startsWith('</mark>', i) && inMark) {
      flush();
      inMark = false;
      i += 7;
    } else {
      text += html[i];
      i++;
    }
  }

  flush();
  return runs;
}

/** Whether a marked word is one the query asked for as typed (or the start of it) rather than a close spelling. */
function asTyped(word: string, wanted: readonly string[]): boolean {
  return wanted.some((w) => word.startsWith(w));
}

/**
 * The snippet's runs with each mark said to be as typed or a close spelling, as the samples draw them (a solid mark, or
 * a dashed underline). A mark of one word that starts with a word of the query is cut to that start ("Harb" of
 * "Harbor"); marks around a separator ("hrsql", "-", "p01"; a phrase's words) are joined when the query has them together.
 */
export function markRuns(html: string, query: string): Run[] {
  const wanted = queryTokens(query);
  const joined = joinSeparated(
    snippetRuns(html).map((run) => ({ ...run, close: false })),
    fold(query),
  );
  return joined.flatMap((run): Run[] => {
    if (!run.mark) {
      return [{ text: run.text, mark: false, close: false }];
    }

    const words = tokens(run.text);
    const typed = words.some((word) => asTyped(word, wanted));
    if (typed && words.length === 1) {
      const start = wanted.filter((w) => words[0]!.startsWith(w)).sort((a, b) => b.length - a.length)[0]!;
      if (start.length < run.text.length && fold(run.text.slice(0, start.length)) === start) {
        return [
          { text: run.text.slice(0, start.length), mark: true, close: false },
          { text: run.text.slice(start.length), mark: false, close: false },
        ];
      }
    }

    return [{ text: run.text, mark: true, close: !typed }];
  });
}

/** Marks in a plain text (a title) the words a snippet marked, and the starts of words the query typed. */
export function markText(text: string, query: string, marked: readonly Run[] = []): Run[] {
  const wanted = queryTokens(query);
  const closeWords = new Set(marked.filter((run) => run.mark && run.close).flatMap((run) => tokens(run.text)));
  const runs: Run[] = [];
  let at = 0;
  for (const match of text.matchAll(/[\p{L}\p{N}]+/gu)) {
    const word = fold(match[0]);
    const start = wanted.filter((w) => word.startsWith(w)).sort((a, b) => b.length - a.length)[0];
    const close = !start && closeWords.has(word);
    if (!start && !close) {
      continue;
    }

    const from = match.index;
    const length = start && fold(match[0].slice(0, start.length)) === start ? start.length : match[0].length;
    if (from > at) {
      runs.push({ text: text.slice(at, from), mark: false, close: false });
    }

    runs.push({ text: text.slice(from, from + length), mark: true, close });
    at = from + length;
  }

  if (at < text.length) {
    runs.push({ text: text.slice(at), mark: false, close: false });
  }

  return joinSeparated(runs, fold(query));
}

/** Joins marks a separator splits ("hrsql" "-" "p01", or a phrase's "session" " " "expired") when the query has them together. */
function joinSeparated(runs: Run[], foldedQuery: string): Run[] {
  const out: Run[] = [];
  for (let i = 0; i < runs.length; i++) {
    const run = runs[i]!;
    const last = out.at(-1);
    const next = runs[i + 1];
    if (last?.mark && !last.close && !run.mark && next?.mark && !next.close && /^[^\p{L}\p{N}]{1,2}$/u.test(run.text) && foldedQuery.includes(fold(last.text + run.text + next.text))) {
      out[out.length - 1] = { ...last, text: last.text + run.text + next.text };
      i++;
      continue;
    }

    out.push(run);
  }

  return out;
}

/** True when a hit's marks are all close spellings (it has some, and none is as typed). */
export function onlyClose(runs: readonly Run[]): boolean {
  const marks = runs.filter((run) => run.mark);
  return marks.length > 0 && marks.every((run) => run.close);
}

/** The close spellings marked in some runs, folded, each once, in the order met. */
export function closeSpellings(runs: readonly Run[]): string[] {
  return [...new Set(runs.filter((run) => run.mark && run.close).flatMap((run) => tokens(run.text)))];
}
