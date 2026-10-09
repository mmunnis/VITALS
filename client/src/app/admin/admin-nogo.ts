import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { type Administrator, apiBase } from '../api/types';
import { Icon } from '../shared/icon';
import { OrganizationService } from '../shared/organization.service';
import { initials, withArticle } from './admin-words';

/**
 * What `/admin` says to someone who isn't an Administrator (the admin screens spec 3.7 and the overview sample's Editor
 * and Reader states): why the pages aren't open to them, and the Administrators to ask (`GET administrators`).
 */
@Component({
  selector: 'app-admin-nogo',
  imports: [Icon, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="reg" aria-labelledby="nogo-title">
      <div class="reg__strip" aria-hidden="true"><span>VITALS · Administration</span><span>{{ organization.name() ?? '' }}</span><span>Administrators only</span></div>
      <div class="nogo">
        <span class="slot" aria-hidden="true"><app-icon name="lock" size="md" /></span>
        <div>
          <h2 id="nogo-title">Administration is for Administrators</h2>
          <p>Your account is {{ article() }} <b>{{ role() }}</b>, so these pages aren’t open to you, and your rail has no Admin item. If something needs changing, such as a new account or a value in one of the lists, ask an Administrator:</p>
          @if (administrators.hasValue()) {
            <ul>
              @for (admin of administrators.value(); track admin.id) {
                <li><span class="avatar" aria-hidden="true">{{ initialsOf(admin) }}</span><span><b>{{ admin.displayName }}</b>@if (admin.email) {<span>{{ admin.email }}</span>}</span></li>
              }
            </ul>
          }
          <div class="actions"><a class="btn" routerLink="/dashboard"><app-icon name="dash" />Go to the dashboard</a></div>
        </div>
      </div>
    </section>
  `,
  styles: `
    .nogo { display: grid; grid-template-columns: auto minmax(0, 1fr); gap: var(--s-4) var(--s-5); align-items: start; padding: var(--s-8) var(--s-6); }
    .slot { color: var(--c-steel); }
    h2 { font: 700 var(--fs-xl)/1.1 var(--f-label); }
    p { color: var(--c-steel); font-size: var(--fs-md); max-width: var(--empty-w); margin-top: var(--s-2); }
    ul { display: flex; flex-wrap: wrap; gap: var(--s-2); margin: var(--s-3) 0 var(--s-4); }
    li { display: inline-flex; align-items: center; gap: var(--s-2); padding: var(--s-1) var(--s-3) var(--s-1) var(--s-1); border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); background: var(--c-panel); font-size: var(--fs-sm); }
    li b { display: block; font-weight: 600; }
    li span span { font: 400 var(--fs-mono-sm)/1.4 var(--f-mono); color: var(--c-steel); }
    .avatar { width: var(--avatar); height: var(--avatar); display: grid; place-items: center; background: var(--c-block); color: var(--c-on-block); border-radius: var(--r-1); font: 700 var(--fs-sm)/1 var(--f-label); }
    @media (max-width: 700px) { .nogo { grid-template-columns: minmax(0, 1fr); padding: var(--s-6) var(--s-4); } }
  `,
})
export class AdminNogo {
  protected readonly organization = inject(OrganizationService);

  /** The person's role ("Editor", "Reader"). */
  readonly role = input.required<string>();

  protected readonly article = computed(() => withArticle(this.role()).split(' ')[0]);
  protected readonly administrators = httpResource<Administrator[]>(() => `${apiBase}/administrators`);

  protected initialsOf(admin: Administrator): string {
    return initials(admin.displayName);
  }
}
