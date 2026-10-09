import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, withComponentInputBinding } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import type { LookupValue, MeResponse, RecordResponse } from '../../api/types';
import { AuthService } from '../../auth/auth.service';
import { CLOCK } from '../../shared/dates';
import { LookupsService } from '../../shared/lookups.service';
import { RecordNames } from '../../shared/record-names.service';
import { ToastService } from '../../shared/toast.service';
import { unsavedChangesGuard } from '../../shared/unsaved-changes';
import { EditPage } from './edit-page';
import { FIXED_UPLOAD_LIMITS } from '../testing';

const lookup = (code: string, label: string, reviewCycleDays: number | null = null): LookupValue => ({ code, label, sortOrder: 10, isActive: true, reviewCycleDays, inverseLabel: null });

/** The lookups of the sample data. */
export const LOOKUPS: Readonly<Record<string, LookupValue[]>> = {
  SystemType: [lookup('Vended', 'Vended'), lookup('Developed', 'Developed')],
  SystemClass: [lookup('A', 'A', 90), lookup('B', 'B', 180), lookup('C', 'C', 365), lookup('D', 'D', 365)],
  Environment: [lookup('Production', 'Production'), lookup('Integration', 'Integration'), lookup('Development', 'Development')],
  LinkType: [lookup('depends-on', 'Depends on')],
};

/** The signed-in user (an Editor unless a test says otherwise), and the toasts shown. */
export const editUser = signal<MeResponse | null>(null);
export const shownToasts = vi.fn();

/** The record page, standing in for the real one where the edit page goes after a save. */
@Component({ selector: 'app-record-stub', template: '<h1>Record page</h1>' })
class RecordStub {}

/** What the edit page needs in a test: HTTP to answer, its routes, a fixed today, lookups, a user and toasts. */
export function editPageProviders() {
  editUser.set({ id: 'u-1', userName: 'mlee', displayName: 'Marcus Lee', email: null, roles: ['Reader', 'Editor'] });
  shownToasts.mockReset();
  return [
    provideHttpClient(),
    provideHttpClientTesting(),
    provideRouter(
      [
        { path: 'systems/:id/edit', component: EditPage, data: { kind: 'system' }, canDeactivate: [unsavedChangesGuard] },
        { path: 'components/:id/edit', component: EditPage, data: { kind: 'component' }, canDeactivate: [unsavedChangesGuard] },
        { path: 'systems/:id', component: RecordStub },
        { path: 'components/:id', component: RecordStub },
      ],
      withComponentInputBinding(),
    ),
    { provide: CLOCK, useValue: () => new Date('2026-10-03T12:00:00Z') },
    {
      provide: LookupsService,
      useValue: {
        values: (category: string) => LOOKUPS[category] ?? [],
        find: (category: string, code: string | null) => (LOOKUPS[category] ?? []).find((value) => value.code === code),
        label: (_category: string, code: string) => code,
        failed: () => false,
        reload: () => undefined,
      },
    },
    { provide: RecordNames, useValue: { find: vi.fn().mockResolvedValue(null) } },
    { provide: AuthService, useValue: { user: editUser } },
    { provide: ToastService, useValue: { show: shownToasts } },
    FIXED_UPLOAD_LIMITS,
  ];
}

/** Opens a record's edit page and answers its reads (the record, its files, and a component's system). */
export async function openEditPage(
  harness: RouterTestingHarness,
  record: RecordResponse,
  options: { readonly system?: RecordResponse } = {},
): Promise<HTMLElement> {
  const http = TestBed.inject(HttpTestingController);
  const kind = record.kind === 'system' ? 'systems' : 'components';
  void harness.navigateByUrl(`/${kind}/${record.id}/edit`);
  await vi.waitFor(() => http.expectOne(`/api/v1/${kind}/${record.id}`).flush(record), { interval: 1 });
  http.expectOne(`/api/v1/records/${record.id}/attachments`).flush([]);
  if (options.system) {
    await vi.waitFor(() => http.expectOne(`/api/v1/systems/${options.system!.id}`).flush(options.system!), { interval: 1 });
  }

  await harness.fixture.whenStable();
  // The editors load lazily; the page is ready once each field has one.
  await vi.waitFor(() => {
    const page = harness.routeNativeElement!;
    expect([...page.querySelectorAll('app-field-editor')].every((editor) => editor.children.length > 0)).toBe(true);
  });
  await harness.fixture.whenStable();
  return harness.routeNativeElement!;
}
