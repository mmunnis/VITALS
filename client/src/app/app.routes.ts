import type { Routes } from '@angular/router';
import { authGuard, signedOutGuard } from './auth/auth.guard';
import { Placeholder } from './shell/placeholder';
import { Shell } from './shell/shell';
import { SignIn } from './sign-in/sign-in';

export const routes: Routes = [
  { path: 'sign-in', component: SignIn, canActivate: [signedOutGuard], title: 'Sign in · VITALS' },
  {
    path: '',
    component: Shell,
    canActivate: [authGuard],
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'dashboard' },
      { path: 'dashboard', component: Placeholder, data: { heading: 'Dashboard' }, title: 'Dashboard · VITALS' },
      { path: 'systems', component: Placeholder, data: { heading: 'Systems' }, title: 'Systems · VITALS' },
      { path: 'knowledge', component: Placeholder, data: { heading: 'Knowledge' }, title: 'Knowledge · VITALS' },
      { path: 'search', component: Placeholder, data: { heading: 'Search' }, title: 'Search · VITALS' },
    ],
  },
  { path: '**', redirectTo: '' },
];
