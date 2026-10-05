import { apiBase } from '../api/types';
import { safeLink } from './links';

/** The tags the server keeps (`RichTextSanitizer.AllowedTags`); any other tag is replaced by its content. */
const allowedTags = new Set(['p', 'h3', 'h4', 'strong', 'em', 'code', 'pre', 'ul', 'ol', 'li', 'a', 'blockquote', 'table', 'thead', 'tbody', 'tr', 'th', 'td', 'br', 'img']);

/** Tags removed with everything in them (the server's list of dangerous containers). */
const droppedTags = new Set(['script', 'style', 'template', 'noscript', 'noembed', 'noframes', 'isindex', 'title', 'textarea', 'xmp', 'iframe', 'object', 'embed', 'svg', 'math', 'head']);

/** The only attributes the server keeps: `href` on a link, `src` and `alt` on an image. */
const allowedAttributes: Record<string, readonly string[]> = { a: ['href'], img: ['src', 'alt'] };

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
  restrictToServerSubset(content);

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

/**
 * Keeps the server's subset even if the server's output were ever wrong: elements it doesn't allow are replaced by their
 * content (the dangerous containers are removed whole) and attributes it doesn't allow are removed, so nothing can load a
 * resource (srcset, poster, a media source) or take a class that the page's styles give a meaning.
 */
function restrictToServerSubset(content: DocumentFragment): void {
  for (const element of [...content.querySelectorAll('*')]) {
    const tag = element.localName;
    if (droppedTags.has(tag)) {
      element.remove();
    } else if (!allowedTags.has(tag)) {
      element.replaceWith(...element.childNodes);
    } else {
      const keep = allowedAttributes[tag] ?? [];
      for (const name of element.getAttributeNames()) {
        if (!keep.includes(name)) {
          element.removeAttribute(name);
        }
      }
    }
  }
}
