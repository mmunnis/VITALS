/** A link the page may follow: where it goes, and whether it leaves VITALS (and so opens in a new tab). */
export interface SafeLink {
  readonly href: string;
  readonly external: boolean;
}

/**
 * Whether a URL from a record may become a link (sub-project 2 spec 6): only http, https and mailto addresses do, and
 * http and https ones open in a new tab with rel="noopener noreferrer". Anything else (javascript:, data:, file:, a
 * relative path, something unparseable) is shown as text. So is an address that carries a user name or password, which
 * can disguise where it really goes (https://bank.example@evil.example).
 */
export function safeLink(url: unknown): SafeLink | null {
  if (typeof url !== 'string' || url.trim().length === 0) {
    return null;
  }

  let parsed: URL;
  try {
    parsed = new URL(url.trim());
  } catch {
    return null;
  }

  if (parsed.protocol === 'mailto:') {
    // Only the address is kept: a query could add recipients, headers or a body.
    const href = mailtoHref(url.trim().slice('mailto:'.length).split('?')[0]);
    return href ? { href, external: false } : null;
  }

  if ((parsed.protocol === 'http:' || parsed.protocol === 'https:') && !parsed.username && !parsed.password) {
    return { href: parsed.href, external: true };
  }

  return null;
}

/**
 * An email address as a mailto: link, or null when it isn't plainly one address: nothing that could add recipients,
 * headers or a body (`,` `;` `?` `&` `%`) or break out of the address (`<` `>` `"` `#` `/` `\`). Used for email fields
 * and for mailto: links in URLs and rich text alike.
 */
export function mailtoHref(email: string | null): string | null {
  return email && /^[^\s@,;<>"%?#&/\\]+@[^\s@,;<>"%?#&/\\]+$/.test(email) ? `mailto:${email}` : null;
}
