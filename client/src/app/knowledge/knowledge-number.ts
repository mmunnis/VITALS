/**
 * The entry number a filter names, as the API reads it: "KB-0031", "kb-31", "KB 31", "0031" and "31" all name 31.
 * Anything else names no number (and only titles are searched).
 */
export function knowledgeNumber(query: string): number | null {
  const match = /^(?:kb\s*-?\s*)?0*([0-9]{1,15})$/i.exec(query.trim());
  return match ? Number(match[1]) : null;
}

/** "0031". */
export function padNumber(number: number): string {
  return String(number).padStart(4, '0');
}
