import { httpResource } from '@angular/common/http';
import { Injectable, computed } from '@angular/core';
import { apiBase, type Organization } from '../api/types';

/**
 * The organization's name from Settings (the admin screens spec, 3.4): the sign-in page shows it above "Sign in", the
 * dashboard on its date line, a record's plate on its top strip, and the export theme page as the name exports use when
 * the theme has none. `GET organization` needs no sign-in; it is read once, when first asked for, and again when the
 * Settings page saves a new one.
 */
@Injectable({ providedIn: 'root' })
export class OrganizationService {
  private readonly read = httpResource<Organization>(() => `${apiBase}/organization`);

  /** The name, or null when there is none (or it couldn't be read: the screens then show no name). */
  readonly name = computed(() => (this.read.hasValue() ? this.read.value().name : null) ?? null);

  /** The Settings page saved this name: every screen shows it at once. */
  saved(name: string | null): void {
    this.read.set({ name });
  }
}
