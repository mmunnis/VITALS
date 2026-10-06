import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { CopyButton } from '../../shared/copy-button';
import { LookupsService } from '../../shared/lookups.service';
import type { FieldShape } from '../field-type';
import { type SafeLink, safeLink } from '../links';
import { asArray, asRecord, member, settingsOf, text } from '../values';

/** The parts of a server a template can show (spec 2 section 3a, the server type's `columns` setting), in order. */
export type ServerColumn = 'host' | 'aliases' | 'platform' | 'ips' | 'role' | 'environment' | 'url' | 'notes';

const ALL_COLUMNS: readonly ServerColumn[] = ['host', 'aliases', 'platform', 'ips', 'role', 'environment', 'url', 'notes'];

/** What a server field shows when its template doesn't choose: every part but DNS aliases and platform. */
export const DEFAULT_COLUMNS: readonly ServerColumn[] = ['host', 'ips', 'role', 'environment', 'url', 'notes'];

/** The columns a server field (or a list's server items) shows: its settings' `columns`, or the default set. */
export function serverColumns(field: FieldShape): readonly ServerColumn[] {
  const chosen = settingsOf(field)['columns'];
  return Array.isArray(chosen) && chosen.length > 0 && chosen.every((c) => ALL_COLUMNS.includes(c as ServerColumn)) ? (chosen as ServerColumn[]) : DEFAULT_COLUMNS;
}

/** "Physical", "Virtual"; another stored value as it is. */
export function platformLabel(platform: string | null): string | null {
  return platform === 'physical' ? 'Physical' : platform === 'virtual' ? 'Virtual' : platform;
}

const tags: Readonly<Record<string, string>> = { production: 'PRD', integration: 'INT', development: 'DEV', test: 'TST', testing: 'TST', staging: 'STG', training: 'TRN' };

/** The short tag of an environment on a host's asset tag: PRD, INT, DEV, or the code's first three letters. */
export function environmentTag(code: string | null): string {
  return code ? (tags[code.toLowerCase()] ?? code.slice(0, 3).toUpperCase()) : 'HOST';
}

interface ServerRow {
  readonly host: string;
  readonly tag: string;
  readonly aliases: readonly string[];
  readonly platform: string | null;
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
 * host on an asset tag with a copy button, then the columns the template chooses (spec 2 section 3a): DNS aliases,
 * platform, IP addresses, role and URL. A server's notes sit under its role, or under its DNS aliases or host when the
 * template shows no role.
 */
@Component({
  selector: 'app-server-display',
  imports: [CopyButton],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="tbl-wrap">
      <table class="tbl tbl--stack">
        <thead>
          <tr>
            <th scope="col">Host</th>
            @if (shows('aliases')) {
              <th scope="col">DNS aliases</th>
            }
            @if (shows('platform')) {
              <th scope="col">Platform</th>
            }
            @if (shows('ips')) {
              <th scope="col">IP</th>
            }
            @if (shows('role')) {
              <th scope="col">Role</th>
            }
            @if (shows('url')) {
              <th scope="col">URL</th>
            }
          </tr>
        </thead>
        @for (group of groups(); track group.name) {
          <tbody>
            <tr class="grp"><th [attr.colspan]="width()" scope="rowgroup">{{ group.name }}<span>{{ group.rows.length === 1 ? '1 server' : group.rows.length + ' servers' }}</span></th></tr>
            @for (server of group.rows; track $index) {
              <tr>
                <td data-label="Host">
                  <span class="hostcell">
                    <span class="atag"><span class="atag__k" aria-hidden="true">{{ server.tag }}</span><span class="atag__v">{{ server.host }}</span></span>
                    <app-copy-button [value]="server.host" [label]="'host name ' + server.host" />
                  </span>
                  @if (server.notes && notesUnder() === 'host') {
                    <span class="cell-sub">{{ server.notes }}</span>
                  }
                </td>
                @if (shows('aliases')) {
                  <td data-label="DNS aliases">
                    @for (alias of server.aliases; track alias) {
                      <span class="mono cell-line">{{ alias }}</span>
                    } @empty {
                      <span class="muted">None</span>
                    }
                    @if (server.notes && notesUnder() === 'aliases') {
                      <span class="cell-sub">{{ server.notes }}</span>
                    }
                  </td>
                }
                @if (shows('platform')) {
                  <td data-label="Platform">
                    @if (server.platform) {
                      <span class="platform">{{ server.platform }}</span>
                    } @else {
                      <span class="muted">—</span>
                    }
                  </td>
                }
                @if (shows('ips')) {
                  <td data-label="IP"><span class="mono">{{ server.ips }}</span></td>
                }
                @if (shows('role')) {
                  <td data-label="Role">
                    {{ server.role }}
                    @if (server.notes && notesUnder() === 'role') {
                      <span class="cell-sub">{{ server.notes }}</span>
                    }
                  </td>
                }
                @if (shows('url')) {
                  <td data-label="URL">
                    @if (server.link; as link) {
                      <a class="mono" [href]="link.href" target="_blank" rel="noopener noreferrer">{{ server.url }}<span class="sr-only"> (opens in a new tab)</span></a>
                    } @else if (server.url) {
                      <span class="mono">{{ server.url }}</span>
                    } @else {
                      <span class="muted">—</span>
                    }
                  </td>
                }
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

  protected readonly columns = computed(() => serverColumns(this.field()));

  /** How many columns the table has (host, and each chosen part but environment and notes, which aren't columns). */
  protected readonly width = computed(() => 1 + this.columns().filter((c) => c !== 'host' && c !== 'environment' && c !== 'notes').length);

  /** Where a server's notes go: under its role, else under its DNS aliases, else under its host. */
  protected readonly notesUnder = computed(() => (this.shows('role') ? 'role' : this.shows('aliases') ? 'aliases' : 'host'));

  protected shows(column: ServerColumn): boolean {
    return this.columns().includes(column);
  }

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
        aliases: asArray(asRecord(item)?.['aliases']).map(text).filter((alias): alias is string => alias !== null),
        platform: platformLabel(member(item, 'platform')),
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
