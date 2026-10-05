import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { CopyButton } from '../../shared/copy-button';
import { LookupsService } from '../../shared/lookups.service';
import type { FieldShape } from '../field-type';
import { type SafeLink, safeLink } from '../links';
import { asArray, asRecord, member, text } from '../values';

const tags: Readonly<Record<string, string>> = { production: 'PRD', integration: 'INT', development: 'DEV', test: 'TST', testing: 'TST', staging: 'STG', training: 'TRN' };

/** The short tag of an environment on a host's asset tag: PRD, INT, DEV, or the code's first three letters. */
export function environmentTag(code: string | null): string {
  return code ? (tags[code.toLowerCase()] ?? code.slice(0, 3).toUpperCase()) : 'HOST';
}

interface ServerRow {
  readonly host: string;
  readonly tag: string;
  readonly ips: string;
  readonly role: string | null;
  readonly notes: string | null;
  readonly url: string | null;
  readonly link: SafeLink | null;
}

interface ServerGroup {
  readonly name: string;
  readonly rows: readonly ServerRow[];
}

/**
 * Servers, grouped by environment in the order the list first names them (so Production, listed first, comes first):
 * host on an asset tag with a copy button, IP addresses, role (with any notes) and URL.
 */
@Component({
  selector: 'app-server-display',
  imports: [CopyButton],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="tbl-wrap">
      <table class="tbl tbl--stack">
        <thead><tr><th scope="col">Host</th><th scope="col">IP</th><th scope="col">Role</th><th scope="col">URL</th></tr></thead>
        @for (group of groups(); track group.name) {
          <tbody>
            <tr class="grp"><th colspan="4" scope="rowgroup">{{ group.name }}<span>{{ group.rows.length === 1 ? '1 server' : group.rows.length + ' servers' }}</span></th></tr>
            @for (server of group.rows; track $index) {
              <tr>
                <td data-label="Host">
                  <span class="hostcell">
                    <span class="atag"><span class="atag__k" aria-hidden="true">{{ server.tag }}</span><span class="atag__v">{{ server.host }}</span></span>
                    <app-copy-button [value]="server.host" [label]="'host name ' + server.host" />
                  </span>
                </td>
                <td data-label="IP"><span class="mono">{{ server.ips }}</span></td>
                <td data-label="Role">
                  {{ server.role }}
                  @if (server.notes) {
                    <span class="cell-sub">{{ server.notes }}</span>
                  }
                </td>
                <td data-label="URL">
                  @if (server.link; as link) {
                    <a class="mono" [href]="link.href" target="_blank" rel="noopener noreferrer">{{ server.url }}<span class="sr-only"> (opens in a new tab)</span></a>
                  } @else if (server.url) {
                    <span class="mono">{{ server.url }}</span>
                  } @else {
                    <span class="muted">—</span>
                  }
                </td>
              </tr>
            }
          </tbody>
        }
      </table>
    </div>
  `,
})
export class ServerDisplay {
  private readonly lookups = inject(LookupsService);

  /** One server, or a list's servers. */
  readonly value = input<unknown>();
  readonly field = input.required<FieldShape>();

  protected readonly groups = computed<ServerGroup[]>(() => {
    const groups = new Map<string, ServerRow[]>();
    for (const item of Array.isArray(this.value()) ? asArray(this.value()) : [this.value()]) {
      const host = member(item, 'host');
      if (!host) {
        continue;
      }

      const environment = member(item, 'environment');
      const name = environment ? this.lookups.label('Environment', environment) : 'No environment';
      const url = member(item, 'url');
      const row: ServerRow = {
        host,
        tag: environmentTag(environment),
        ips: asArray(asRecord(item)?.['ips']).map(text).filter((ip) => ip !== null).join(', '),
        role: member(item, 'role'),
        notes: member(item, 'notes'),
        url,
        link: safeLink(url)?.external ? safeLink(url) : null,
      };
      groups.set(name, [...(groups.get(name) ?? []), row]);
    }

    return [...groups].map(([name, rows]) => ({ name, rows }));
  });
}
