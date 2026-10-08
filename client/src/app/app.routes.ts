import type { Routes } from '@angular/router';
import { adminGuard, authGuard, signedOutGuard } from './auth/auth.guard';
import { unsavedChangesGuard } from './shared/unsaved-changes';
import { Shell } from './shell/shell';
import { SignIn } from './sign-in/sign-in';

/** A system's page and a component's page are one screen, told which kind they show; so are their edit pages. */
const recordPage = () => import('./records/record-page').then((m) => m.RecordPage);
const editPage = () => import('./records/edit/edit-page').then((m) => m.EditPage);
const templateUpdate = () => import('./records/template-update-page').then((m) => m.TemplateUpdatePage);

/**
 * Each screen's title is its name. The browser's title adds "· VITALS" (VitalsTitleStrategy), and after a session ends
 * the sign-in page names the screen the user goes back to. The screens load when first opened, so the sign-in page
 * stays small.
 */
export const routes: Routes = [
  { path: 'sign-in', component: SignIn, canActivate: [signedOutGuard], title: 'Sign in' },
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
      { path: 'systems/:id/edit', loadComponent: editPage, data: { kind: 'system' }, title: 'Edit system', canDeactivate: [unsavedChangesGuard] },
      { path: 'systems/:id/template-update', loadComponent: templateUpdate, data: { kind: 'system' }, title: 'Template update' },
      { path: 'components/:id', loadComponent: recordPage, data: { kind: 'component' }, title: 'Component', canDeactivate: [unsavedChangesGuard] },
      { path: 'components/:id/edit', loadComponent: editPage, data: { kind: 'component' }, title: 'Edit component', canDeactivate: [unsavedChangesGuard] },
      { path: 'components/:id/template-update', loadComponent: templateUpdate, data: { kind: 'component' }, title: 'Template update' },
      { path: 'knowledge', loadComponent: () => import('./knowledge/knowledge-list').then((m) => m.KnowledgeList), title: 'Knowledge' },
      {
        path: 'knowledge/:id',
        loadComponent: () => import('./knowledge/knowledge-entry-link').then((m) => m.KnowledgeEntryLink),
        title: 'Knowledge entry',
      },
      { path: 'search', loadComponent: () => import('./search/search-page').then((m) => m.SearchPage), data: { titleQuery: 'q' }, title: 'Search' },
      {
        path: 'settings/reminders/preview',
        loadComponent: () => import('./settings/reminder-preview-page').then((m) => m.ReminderPreviewPage),
        canActivate: [adminGuard],
        title: 'Reminder email',
      },
      {
        path: 'settings/reminders/log',
        loadComponent: () => import('./settings/reminders-log-page').then((m) => m.RemindersLogPage),
        canActivate: [adminGuard],
        title: 'Reminders log',
      },
      {
        path: 'settings/reminders',
        loadComponent: () => import('./settings/reminder-settings-page').then((m) => m.ReminderSettingsPage),
        canActivate: [adminGuard],
        canDeactivate: [unsavedChangesGuard],
        title: 'Reminder settings',
      },
      {
        path: 'settings/export-theme',
        loadComponent: () => import('./settings/export-theme-page').then((m) => m.ExportThemePage),
        canActivate: [adminGuard],
        canDeactivate: [unsavedChangesGuard],
        title: 'Export theme',
      },
    ],
  },
  { path: '**', redirectTo: '' },
];
