import { httpResource } from '@angular/common/http';
import { Injectable, computed } from '@angular/core';
import { apiBase, type SystemListPage } from '../api/types';

/** The most systems the API returns in one page. */
const MOST = 200;

/**
 * The active systems by name, for a "Link to a system" field's choice: read when an editor on the page first needs
 * them, once per edit page (which provides this), so systems created or archived since are known next time. The API's
 * largest page (200) covers a department's catalogue; a field linked to a record not among them (a component, or an
 * archived system) keeps it and names it.
 */
@Injectable()
export class SystemChoices {
  private readonly page = httpResource<SystemListPage>(() => ({ url: `${apiBase}/systems`, params: { pageSize: MOST } }));

  readonly systems = computed(() => (this.page.hasValue() ? (this.page.value()?.items ?? []).map((s) => ({ id: s.id, name: s.name })) : []));
  readonly failed = computed(() => this.page.status() === 'error');

  reload(): void {
    this.page.reload();
  }
}
