/** A run of text, marked when it is what the filter matched. */
export interface Segment {
  readonly text: string;
  readonly mark: boolean;
}

/** Splits text around the first place it contains the query, ignoring case, so the match can be shown in <mark>. */
export function highlight(text: string, query: string): Segment[] {
  const q = query.trim();
  const at = q ? text.toLowerCase().indexOf(q.toLowerCase()) : -1;
  if (at < 0) {
    return [{ text, mark: false }];
  }

  return [
    { text: text.slice(0, at), mark: false },
    { text: text.slice(at, at + q.length), mark: true },
    { text: text.slice(at + q.length), mark: false },
  ].filter((segment) => segment.text.length > 0);
}
