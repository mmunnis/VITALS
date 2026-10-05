import type { Routes } from '@angular/router';
import { authGuard, signedOutGuard } from './auth/auth.guard';
import { Placeholder } from './shell/placeholder';
import { Shell } from './shell/shell';
import { SignIn } from './sign-in/sign-in';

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
      // The Systems list is the start page until the dashboard exists (sub-project 5).
      { path: '', pathMatch: 'full', redirectTo: 'systems' },
      { path: 'dashboard', component: Placeholder, data: { heading: 'Dashboard' }, title: 'Dashboard' },
      { path: 'systems', loadComponent: () => import('./systems/systems-list').then((m) => m.SystemsList), title: 'Systems' },
      { path: 'knowledge', component: Placeholder, data: { heading: 'Knowledge' }, title: 'Knowledge' },
      { path: 'search', component: Placeholder, data: { heading: 'Search' }, title: 'Search' },
    ],
  },
  { path: '**', redirectTo: '' },
];
