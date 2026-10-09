import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { movedRoutes } from './admin.routes';

@Component({ selector: 'app-target', template: '' })
class Target {}

describe('the admin pages’ old addresses', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([
          { path: 'settings', children: movedRoutes },
          { path: 'admin/export-theme', component: Target },
          { path: 'admin/reminders', component: Target },
          { path: 'admin/reminders/log', component: Target },
          { path: 'admin/reminders/preview', component: Target },
        ]),
      ],
    });
  });

  it.each([
    ['/settings/export-theme', '/admin/export-theme'],
    ['/settings/reminders', '/admin/reminders'],
    ['/settings/reminders#s5', '/admin/reminders#s5'],
    ['/settings/reminders/log?state=notDelivered', '/admin/reminders/log?state=notDelivered'],
    ['/settings/reminders/preview', '/admin/reminders/preview'],
  ])('go from %s to %s', async (from, to) => {
    const router = TestBed.inject(Router);

    await router.navigateByUrl(from);

    expect(router.url).toBe(to);
  });
});
