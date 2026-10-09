import { TestBed } from '@angular/core/testing';
import { type ActivatedRouteSnapshot, provideRouter, Router, type RouterStateSnapshot, UrlTree } from '@angular/router';
import { adminGuard, authGuard, safeReturnUrl, signedOutGuard } from './auth.guard';
import { AuthService } from './auth.service';

describe('auth guards', () => {
  let signedIn: boolean;
  let roles: string[];

  beforeEach(() => {
    signedIn = false;
    roles = ['Reader', 'Editor'];
    TestBed.configureTestingModule({
      providers: [provideRouter([]), { provide: AuthService, useValue: { isSignedIn: () => signedIn, user: () => ({ roles }) } }],
    });
  });

  function run(guard: typeof authGuard, url = '/systems'): unknown {
    return TestBed.runInInjectionContext(() => guard({} as ActivatedRouteSnapshot, { url } as RouterStateSnapshot));
  }

  function serialized(result: unknown): string {
    expect(result).toBeInstanceOf(UrlTree);
    return TestBed.inject(Router).serializeUrl(result as UrlTree);
  }

  it('lets a signed-in user in', () => {
    signedIn = true;

    expect(run(authGuard)).toBe(true);
  });

  it('sends a signed-out visitor to sign in, remembering where they were going', () => {
    expect(serialized(run(authGuard, '/systems?page=2'))).toBe('/sign-in?returnUrl=%2Fsystems%3Fpage%3D2');
  });

  it('keeps a signed-in user away from the sign-in page', () => {
    signedIn = true;

    expect(serialized(run(signedOutGuard))).toBe('/');
    signedIn = false;
    expect(run(signedOutGuard)).toBe(true);
  });

  it('lets Administrators into their screens and sends anyone else to the Administration overview, which says why', () => {
    expect(serialized(run(adminGuard, '/admin/users'))).toBe('/admin');
    roles = ['Reader', 'Editor', 'Administrator'];
    expect(run(adminGuard, '/admin/users')).toBe(true);
  });

  it('only returns to paths inside the app', () => {
    expect(safeReturnUrl('/systems/42')).toBe('/systems/42');
    expect(safeReturnUrl('https://example.org')).toBe('/');
    expect(safeReturnUrl('//example.org')).toBe('/');
    expect(safeReturnUrl('/\\example.org')).toBe('/');
    expect(safeReturnUrl(undefined)).toBe('/');
  });

  it.each([
    'javascript:alert(1)',
    '/\t/evil.com',
    '/\n/evil.com',
    '/%5Cevil.com',
    '/%5cevil.com',
    '/%2F/evil.com',
    ' //evil.com',
    'systems',
    '',
    null,
  ])('turns %j into the start page', (returnUrl) => {
    expect(safeReturnUrl(returnUrl)).toBe('/');
  });

  it('keeps paths with a query and a fragment', () => {
    expect(safeReturnUrl('/systems?page=2#top')).toBe('/systems?page=2#top');
  });

  it.each([[['/a', '/b']], [['/systems']], [42], [null], [undefined], [{ startsWith: () => true }], [true]])('goes to the start page for %j, which is not a string', (value) => {
    expect(safeReturnUrl(value as never)).toBe('/');
  });
});
