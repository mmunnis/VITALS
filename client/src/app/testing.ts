/**
 * The words of an element as a reader sees them: its text nodes, trimmed and joined with single spaces. Adjacent
 * elements with no space between them in the markup still read as separate words ("Overdue 122 d").
 */
export function words(element: Element | null | undefined): string {
  if (!element) {
    return '';
  }

  const walker = element.ownerDocument.createTreeWalker(element, NodeFilter.SHOW_TEXT);
  const parts: string[] = [];
  for (let node = walker.nextNode(); node; node = walker.nextNode()) {
    const text = node.textContent?.replace(/\s+/g, ' ').trim();
    if (text) {
      parts.push(text);
    }
  }

  return parts.join(' ');
}
