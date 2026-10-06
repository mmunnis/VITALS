import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import type { Dependent } from './databases';

/** A database on its server's page: what the rack shows of it. */
export interface RackDatabase {
  readonly id: string;
  readonly name: string;
  readonly shortDescription: string | null;
  /** Read from the database's own record once it arrives. */
  readonly databaseName: string | null;
  readonly instance: string | null;
  readonly dataOwner: string | null;
  readonly required: readonly Dependent[];
}

/**
 * A database server's databases (the approved sample database-server.html: "the database rack"): one row each, on a
 * spine like a drive bay, with the database's name on the server, its instance and data owner, and on the right the
 * systems and components that need it (its "Required by" links). A database nothing links to yet has a dashed spine.
 */
@Component({
  selector: 'app-database-rack',
  imports: [RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <ul class="dbs">
      @for (db of databases(); track db.id) {
        <li class="db" [class.db--none]="db.required.length === 0">
          <span class="db__spine" aria-hidden="true">DB</span>
          <div class="db__main">
            <a class="db__name" [routerLink]="['/components', db.id]">{{ db.name }}</a>
            @if (db.databaseName || db.instance || db.dataOwner) {
              <span class="db__facts">
                @if (db.databaseName) {
                  <span class="mono">{{ db.databaseName }}</span>
                }
                @if (db.instance) {
                  <span>{{ db.instance }}</span>
                }
                @if (db.dataOwner) {
                  <span>Data owner: {{ db.dataOwner }}</span>
                }
              </span>
            }
            @if (db.shortDescription) {
              <span class="rel__note">{{ db.shortDescription }}</span>
            }
          </div>
          <div class="db__req">
            <span class="label">Required by</span>
            @if (db.required.length > 0) {
              <ul>
                @for (who of db.required; track who.id) {
                  <li>
                    <span class="syschip">
                      @if (who.kind === 'system') {
                        <span class="cls" [attr.aria-label]="'Class ' + who.key">{{ who.key }}</span>
                      } @else {
                        <span class="ftype" aria-hidden="true">{{ who.key }}</span>
                      }
                      <a [routerLink]="['/', who.kind === 'system' ? 'systems' : 'components', who.id]">{{ who.name }}</a>
                      @if (who.systemName) {
                        {{ ' ' }}<span class="sub">· {{ who.systemName }}</span>
                      }
                    </span>
                  </li>
                }
              </ul>
            } @else {
              <span>No system links to it yet.</span>
            }
          </div>
        </li>
      }
    </ul>
  `,
})
export class DatabaseRack {
  readonly databases = input.required<readonly RackDatabase[]>();
}
