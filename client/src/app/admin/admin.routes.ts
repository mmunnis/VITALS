import { inject } from '@angular/core';
import { type RedirectFunction, Router, type Routes } from '@angular/router';
import { adminGuard } from '../auth/auth.guard';
import { unsavedChangesGuard } from '../shared/unsaved-changes';

/**
 * The Administration area (`/admin`, the admin screens spec 3.1): the overview, open to everyone signed in (it explains
 * itself to anyone who isn't an Administrator), and the admin pages, for Administrators only. They load when first
 * opened, as their routes do, so the first screen's bundle carries none of them.
 */
export const adminRoutes: Routes = [
  { path: '', loadComponent: () => import('./admin-overview-page').then((m) => m.AdminOverviewPage), title: 'Administration' },
  { path: 'users', loadComponent: () => import('./users-page').then((m) => m.UsersPage), canActivate: [adminGuard], title: 'Users' },
  { path: 'users/:userName', loadComponent: () => import('./user-page').then((m) => m.UserPage), canActivate: [adminGuard], title: 'Account' },
  {
    path: 'sign-in',
    loadComponent: () => import('./sign-in-page').then((m) => m.SignInPage),
    canActivate: [adminGuard],
    canDeactivate: [unsavedChangesGuard],
    title: 'Sign-in',
  },
  { path: 'lookups', pathMatch: 'full', redirectTo: 'lookups/system-classes' },
  {
    path: 'lookups/:list',
    loadComponent: () => import('./lookups-page').then((m) => m.LookupsPage),
    canActivate: [adminGuard],
    canDeactivate: [unsavedChangesGuard],
    title: 'Lookups',
  },
  { path: 'templates', loadComponent: () => import('./templates/templates-page').then((m) => m.TemplatesPage), canActivate: [adminGuard], title: 'Templates' },
  {
    path: 'templates/:id/publish',
    loadComponent: () => import('./templates/publish-page').then((m) => m.PublishPage),
    canActivate: [adminGuard],
    title: 'Review and publish',
  },
  {
    path: 'templates/:id',
    loadComponent: () => import('./templates/template-page').then((m) => m.TemplatePage),
    canActivate: [adminGuard],
    canDeactivate: [unsavedChangesGuard],
    title: 'Template',
  },
  { path: 'audit', loadComponent: () => import('./audit-log-page').then((m) => m.AuditLogPage), canActivate: [adminGuard], title: 'Audit log' },
  {
    path: 'settings',
    loadComponent: () => import('./settings-page').then((m) => m.SettingsPage),
    canActivate: [adminGuard],
    canDeactivate: [unsavedChangesGuard],
    title: 'Settings',
  },
  {
    path: 'export-theme',
    loadComponent: () => import('../settings/export-theme-page').then((m) => m.ExportThemePage),
    canActivate: [adminGuard],
    canDeactivate: [unsavedChangesGuard],
    title: 'Export theme',
  },
  {
    path: 'reminders',
    loadComponent: () => import('../settings/reminder-settings-page').then((m) => m.ReminderSettingsPage),
    canActivate: [adminGuard],
    canDeactivate: [unsavedChangesGuard],
    title: 'Reminder settings',
  },
  {
    path: 'reminders/log',
    loadComponent: () => import('../settings/reminders-log-page').then((m) => m.RemindersLogPage),
    canActivate: [adminGuard],
    title: 'Reminders log',
  },
  {
    path: 'reminders/preview',
    loadComponent: () => import('../settings/reminder-preview-page').then((m) => m.ReminderPreviewPage),
    canActivate: [adminGuard],
    title: 'Reminder email',
  },
];

/**
 * The admin pages' addresses before the Administration area (sub-projects 3 and 5b), under `/settings`: bookmarks and
 * the links in reminder emails' footers still work. Each goes to the same page under `/admin`, with its query and
 * fragment (the log's `?state=notDelivered`). The targets are fixed paths inside the app.
 */
export const movedRoutes: Routes = [
  { path: 'export-theme', redirectTo: moved('/admin/export-theme') },
  { path: 'reminders', pathMatch: 'full', redirectTo: moved('/admin/reminders') },
  { path: 'reminders/log', redirectTo: moved('/admin/reminders/log') },
  { path: 'reminders/preview', redirectTo: moved('/admin/reminders/preview') },
];

/** A redirect to a fixed path in the Administration area that keeps the old address's query and fragment. */
function moved(path: string): RedirectFunction {
  return ({ queryParams, fragment }) => inject(Router).createUrlTree([path], { queryParams, fragment: fragment ?? undefined });
}
