import { apiBase } from '../api/types';
import { safeLink } from './links';

const attachmentUrl = /^attachment:([0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12})$/i;

/**
 * Prepares rich text for the page. The server has already sanitized it to the subset of spec 1, 4.4; this maps
 * `attachment:{id}` images and links to the attachment's address, makes web links and attachment links open in a new
 * tab without a referrer (so a file never replaces the app), and drops anything else that points somewhere (an image from elsewhere, a link with another scheme). The
 * markup is parsed in an inert template, so nothing in it runs or loads here, and Angular's sanitizer still checks the
 * result when it is bound with [innerHTML]: the second layer (sub-project 2 spec 6). Nothing bypasses it.
 */
export function prepareRichText(html: string, document: Document): string {
  const template = document.createElement('template');
  template.innerHTML = html;
  const content = template.content;

  for (const image of [...content.querySelectorAll('img')]) {
    const id = attachmentUrl.exec(image.getAttribute('src') ?? '')?.[1];
    if (id) {
      image.setAttribute('src', `${apiBase}/attachments/${id.toLowerCase()}`);
      image.setAttribute('alt', image.getAttribute('alt') ?? '');
    } else {
      image.remove();
    }
  }

  for (const anchor of [...content.querySelectorAll('a')]) {
    const href = anchor.getAttribute('href') ?? '';
    const id = attachmentUrl.exec(href)?.[1];
    const link = safeLink(href);
    anchor.removeAttribute('target');
    anchor.removeAttribute('rel');
    if (id) {
      anchor.setAttribute('href', `${apiBase}/attachments/${id.toLowerCase()}`);
      anchor.setAttribute('target', '_blank');
      anchor.setAttribute('rel', 'noopener noreferrer');
    } else if (link?.external) {
      anchor.setAttribute('href', link.href);
      anchor.setAttribute('target', '_blank');
      anchor.setAttribute('rel', 'noopener noreferrer');
    } else if (link) {
      anchor.setAttribute('href', link.href);
    } else {
      anchor.removeAttribute('href');
    }
  }

  return template.innerHTML;
}
