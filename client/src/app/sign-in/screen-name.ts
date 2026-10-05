import { PRIMARY_OUTLET, type Route, type Router } from '@angular/router';

/**
 * The name of the screen a path inside the app opens: the title of the deepest route it matches ("/systems?page=2" is
 * "Systems"), or null when no titled route matches. The sign-in page names no screen: it is where the user already is.
 * Nothing is navigated or loaded.
 */
/** The sign-in route's path (app.routes.ts). */
const signInPath = 'sign-in';

export function screenName(router: Router, path: string): string | null {
  let segments: string[];
  try {
    segments = (router.parseUrl(path).root.children[PRIMARY_OUTLET]?.segments ?? []).map((segment) => segment.path);
  } catch {
    return null;
  }

  return match(router.config, segments) ?? null;
}

/** The title for these segments: a string, null for a match without a title, undefined for no match. */
function match(routes: readonly Route[], segments: readonly string[]): string | null | undefined {
  for (const route of routes) {
    if (route.redirectTo !== undefined || route.matcher || route.path === '**' || route.path === signInPath) {
      continue;
    }

    const parts = (route.path ?? '').split('/').filter((part) => part.length > 0);
    if (parts.length > segments.length || parts.some((part, i) => !part.startsWith(':') && part !== segments[i])) {
      continue;
    }

    const rest = segments.slice(parts.length);
    const own = typeof route.title === 'string' ? route.title : null;
    if (route.children) {
      const inner = match(route.children, rest);
      if (inner !== undefined) {
        return inner ?? own;
      }
    } else if (rest.length === 0) {
      return own;
    }
  }

  return undefined;
}
