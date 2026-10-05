import type { Routes } from '@angular/router';
import { authGuard, signedOutGuard } from './auth/auth.guard';
import { Placeholder } from './shell/placeholder';
import { Shell } from './shell/shell';
import { SignIn } from './sign-in/sign-in';

/**
 * Each screen's title is its name. The browser's title adds "· VITALS" (VitalsTitleStrategy), and after a session ends
 * the sign-in page names the screen the user goes back to.
 */
export const routes: Routes = [
  { path: 'sign-in', component: SignIn, canActivate: [signedOutGuard], title: 'Sign in' },
  {
    path: '',
    component: Shell,
    canActivate: [authGuard],
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'dashboard' },
      { path: 'dashboard', component: Placeholder, data: { heading: 'Dashboard' }, title: 'Dashboard' },
      { path: 'systems', component: Placeholder, data: { heading: 'Systems' }, title: 'Systems' },
      { path: 'knowledge', component: Placeholder, data: { heading: 'Knowledge' }, title: 'Knowledge' },
      { path: 'search', component: Placeholder, data: { heading: 'Search' }, title: 'Search' },
    ],
  },
  { path: '**', redirectTo: '' },
];
