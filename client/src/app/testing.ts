import type { RecordLookupItem } from './api/types';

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

/** jsdom has no modal dialogs: these open and close one by its `open` attribute, as a browser does. */
export function supportDialogs(): void {
  const proto = HTMLDialogElement.prototype as Partial<Pick<HTMLDialogElement, 'showModal' | 'close'>> & HTMLElement;
  if (typeof proto.showModal !== 'function') {
    proto.showModal = function (this: HTMLDialogElement) {
      this.setAttribute('open', '');
    };
  }

  if (typeof proto.close !== 'function') {
    proto.close = function (this: HTMLDialogElement) {
      if (this.hasAttribute('open')) {
        this.removeAttribute('open');
        this.dispatchEvent(new Event('close'));
      }
    };
  }
}

/** A record picker result (`GET records/lookup`), a system matched by name unless the overrides say otherwise. */
export function lookupItem(overrides: Partial<RecordLookupItem> & Pick<RecordLookupItem, 'recordId' | 'name'>): RecordLookupItem {
  return {
    kind: 'system',
    systemId: null,
    systemName: null,
    shortDescription: null,
    classCode: 'A',
    typeCode: 'Vended',
    templateId: '5eed0000-0000-7000-8000-000000000001',
    templateName: 'Vended System',
    match: 'name',
    alias: null,
    host: null,
    ...overrides,
  };
}
