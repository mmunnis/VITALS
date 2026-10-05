import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { Icon } from '../../shared/icon';
import type { FieldShape } from '../field-type';
import { safeLink } from '../links';
import { asArray, asRecord, member } from '../values';

/** A phone number as a tel: link, or null when it holds nothing a phone could dial. */
export function telHref(phone: string | null): string | null {
  const dialable = phone?.replace(/[^0-9+*#,;x]/gi, '') ?? '';
  return /\d/.test(dialable) ? `tel:${dialable}` : null;
}

/**
 * An email address as a mailto: link, or null when it isn't plainly one address: nothing that could add recipients,
 * headers or a body (`,` `;` `?` `&` `%`) or break out of the address (`<` `>` `"` `#` `/` `\`).
 */
export function mailtoHref(email: string | null): string | null {
  return email && /^[^\s@,;<>"%?#&/\\]+@[^\s@,;<>"%?#&/\\]+$/.test(email) ? `mailto:${email}` : null;
}

interface ContactRow {
  readonly name: string;
  readonly role: string | null;
  readonly phone: string | null;
  readonly tel: string | null;
  readonly email: string | null;
  readonly mailto: string | null;
  readonly directory: { href: string; host: string } | null;
  readonly isInternal: boolean | null;
}

/** Contacts, one row each: name, role, phone, email (or directory page), internal or external. */
@Component({
  selector: 'app-contact-display',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="tbl-wrap">
      <table class="tbl tbl--stack">
        <thead><tr><th scope="col">Name</th><th scope="col">Role</th><th scope="col">Phone</th><th scope="col">Email</th><th scope="col">Internal or external</th></tr></thead>
        <tbody>
          @for (contact of rows(); track $index) {
            <tr>
              <td data-label="Name"><strong>{{ contact.name }}</strong></td>
              <td data-label="Role">{{ contact.role }}</td>
              <td data-label="Phone">
                @if (contact.tel) {
                  <a class="mono" [href]="contact.tel">{{ contact.phone }}</a>
                } @else {
                  {{ contact.phone }}
                }
              </td>
              <td data-label="Email">
                @if (contact.mailto) {
                  <a [href]="contact.mailto">{{ contact.email }}</a>
                } @else if (contact.directory; as directory) {
                  <a class="ext" [href]="directory.href" target="_blank" rel="noopener noreferrer">{{ directory.host }}<app-icon name="ext" size="xs" /><span class="sr-only"> (opens in a new tab)</span></a>
                } @else {
                  {{ contact.email }}
                }
              </td>
              <td data-label="Type">
                @if (contact.isInternal === true) {
                  <span class="stag stag--quiet"><span>Internal</span></span>
                } @else if (contact.isInternal === false) {
                  <span class="stag"><span>External</span></span>
                }
              </td>
            </tr>
          }
        </tbody>
      </table>
    </div>
  `,
})
export class ContactDisplay {
  /** One contact, or a list's contacts. */
  readonly value = input<unknown>();
  readonly field = input.required<FieldShape>();

  protected readonly rows = computed<ContactRow[]>(() =>
    (Array.isArray(this.value()) ? asArray(this.value()) : [this.value()])
      .filter((item) => member(item, 'name') !== null)
      .map((item) => {
        const phone = member(item, 'phone');
        const email = member(item, 'email');
        const directory = safeLink(member(item, 'directoryUrl'));
        const isInternal = asRecord(item)?.['isInternal'];
        return {
          name: member(item, 'name')!,
          role: member(item, 'role'),
          phone,
          tel: telHref(phone),
          email,
          mailto: mailtoHref(email),
          directory: directory?.external ? { href: directory.href, host: new URL(directory.href).host } : null,
          isInternal: typeof isInternal === 'boolean' ? isInternal : null,
        };
      }),
  );
}
