import type { Routes } from '@angular/router';
import { authGuard, signedOutGuard } from './auth/auth.guard';
import { unsavedChangesGuard } from './shared/unsaved-changes';
import { Shell } from './shell/shell';

/**
 * A system's page and a component's page are one screen, told which kind they show, and which of its two views (the
 * record, or its history); so are their edit pages.
 */
const recordPage = () => import('./records/record-page').then((m) => m.RecordPage);
const editPage = () => import('./records/edit/edit-page').then((m) => m.EditPage);
const templateUpdate = () => import('./records/template-update-page').then((m) => m.TemplateUpdatePage);

/**
 * Each screen's title is its name. The browser's title adds "· VITALS" (VitalsTitleStrategy), and after a session ends
 * the sign-in page names the screen the user goes back to. Every screen loads when first opened, the sign-in page
 * too, so the first bundle holds only the app's frame.
 */
export const routes: Routes = [
  { path: 'sign-in', loadComponent: () => import('./sign-in/sign-in').then((m) => m.SignIn), canActivate: [signedOutGuard], title: 'Sign in' },
  {
    path: '',
    component: Shell,
    canActivate: [authGuard],
    children: [
      // The dashboard is the start page (sub-project 5 spec 3 "5a").
      { path: '', pathMatch: 'full', redirectTo: 'dashboard' },
      { path: 'dashboard', loadComponent: () => import('./dashboard/dashboard-page').then((m) => m.DashboardPage), title: 'Dashboard' },
      { path: 'systems', loadComponent: () => import('./systems/systems-list').then((m) => m.SystemsList), title: 'Systems' },
      { path: 'systems/:id', loadComponent: recordPage, data: { kind: 'system' }, title: 'System', canDeactivate: [unsavedChangesGuard] },
      { path: 'systems/:id/history', loadComponent: recordPage, data: { kind: 'system', view: 'history' }, title: 'History' },
      { path: 'systems/:id/edit', loadComponent: editPage, data: { kind: 'system' }, title: 'Edit system', canDeactivate: [unsavedChangesGuard] },
      { path: 'systems/:id/template-update', loadComponent: templateUpdate, data: { kind: 'system' }, title: 'Template update' },
      { path: 'components/:id', loadComponent: recordPage, data: { kind: 'component' }, title: 'Component', canDeactivate: [unsavedChangesGuard] },
      { path: 'components/:id/history', loadComponent: recordPage, data: { kind: 'component', view: 'history' }, title: 'History' },
      { path: 'components/:id/edit', loadComponent: editPage, data: { kind: 'component' }, title: 'Edit component', canDeactivate: [unsavedChangesGuard] },
      { path: 'components/:id/template-update', loadComponent: templateUpdate, data: { kind: 'component' }, title: 'Template update' },
      { path: 'knowledge', loadComponent: () => import('./knowledge/knowledge-list').then((m) => m.KnowledgeList), title: 'Knowledge' },
      {
        path: 'knowledge/:id',
        loadComponent: () => import('./knowledge/knowledge-entry-link').then((m) => m.KnowledgeEntryLink),
        title: 'Knowledge entry',
      },
      { path: 'search', loadComponent: () => import('./search/search-page').then((m) => m.SearchPage), data: { titleQuery: 'q' }, title: 'Search' },
      // The Administration area (the admin screens spec 3.1), and the admin pages' old addresses, loaded when first opened.
      { path: 'admin', loadChildren: () => import('./admin/admin.routes').then((m) => m.adminRoutes) },
      { path: 'settings', loadChildren: () => import('./admin/admin.routes').then((m) => m.movedRoutes) },
    ],
  },
  { path: '**', redirectTo: '' },
];
