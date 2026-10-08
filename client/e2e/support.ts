import AxeBuilder from '@axe-core/playwright';
import { type Page, expect } from '@playwright/test';

/** The development administrator the sample data comes with (start-vitals.mjs sets this password). */
export const ADMIN = { userName: 'admin', password: 'Vitals-Admin-1' };

/** The sample secret value (src/Vitals.Data/Seeding/SampleData.cs). */
export const SAMPLE_SECRET = 'not-a-real-password (VITALS sample data)';

export async function signIn(page: Page, returnTo = '/'): Promise<void> {
  await page.goto(`/sign-in?returnUrl=${encodeURIComponent(returnTo)}`);
  await page.getByLabel('User name').fill(ADMIN.userName);
  await page.getByLabel('Password', { exact: true }).fill(ADMIN.password);
  await page.getByRole('button', { name: 'Sign in' }).click();
  await expect(page).not.toHaveURL(/\/sign-in/);
}

/** Chooses a theme with the top bar's switch, and waits until the page has it and the preference is saved. */
export async function chooseTheme(page: Page, theme: 'System' | 'Light' | 'Dark'): Promise<void> {
  const group = page.getByRole('group', { name: 'Theme' });
  const pressed = (await group.getByRole('button', { name: theme }).getAttribute('aria-pressed')) === 'true';
  const saved = pressed ? Promise.resolve() : page.waitForResponse((r) => r.url().endsWith('/api/v1/me/preferences') && r.request().method() === 'PUT');
  await group.getByRole('button', { name: theme }).click();
  await saved;
  await expect(group.getByRole('button', { name: theme })).toHaveAttribute('aria-pressed', 'true');
  if (theme === 'System') {
    await expect(page.locator('html')).not.toHaveAttribute('data-theme');
  } else {
    await expect(page.locator('html')).toHaveAttribute('data-theme', theme.toLowerCase());
  }
}

/** Opens Harbor HR from the Systems list, as a person would. */
export async function openHarbor(page: Page): Promise<void> {
  await page.goto('/systems');
  await page.getByRole('link', { name: 'Harbor HR', exact: true }).click();
  await expect(page.getByRole('heading', { level: 1, name: 'Harbor HR' })).toBeVisible();
}

/**
 * Text as a pattern that allows any white space, or none, between its words: what a row shows across its elements
 * ("Depends on" in one, "A" and "SQLCLUS01" in others) reads as one line however the markup breaks it up.
 */
export function words(text: string): RegExp {
  return new RegExp(text.split(/\s+/).map((word) => word.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')).join('\\s*'));
}

/** The plate's cell with this label. */
export function plateCell(page: Page, label: string) {
  return page.locator('.plate .cell').filter({ has: page.locator('dt', { hasText: new RegExp(`^${label}$`) }) });
}

/** Opens a system from the Systems list, as a person would. */
export async function openSystem(page: Page, name: string): Promise<void> {
  await page.goto('/systems');
  await page.getByRole('link', { name, exact: true }).click();
  await expect(page.getByRole('heading', { level: 1, name })).toBeVisible();
}

/** Opens SQLCLUS01, the sample database cluster, once its databases have arrived. */
export async function openCluster(page: Page): Promise<void> {
  await openSystem(page, 'SQLCLUS01');
  await expect(page.locator('.dbs .db__facts').first()).toBeVisible();
}

/** Opens the Payroll export feed from Harbor HR's components. */
export async function openPayrollFeed(page: Page): Promise<void> {
  await openHarbor(page);
  await page.locator('#sec-panel-components').getByRole('link', { name: 'Payroll export feed' }).click();
  await expect(page.getByRole('heading', { level: 1, name: 'Payroll export feed' })).toBeVisible();
}

/**
 * Checks the page with axe against WCAG 2.2 A and AA (sub-project 2 spec 7), colour contrast included, once the screen
 * has settled. Reports every violation with the elements it found. `exclude` leaves elements out: a frame sandboxed
 * without scripts has to be (axe runs inside each frame, and waits for good on one that can run nothing), and is
 * checked on a page of its own instead.
 */
export async function expectAccessible(page: Page, exclude: readonly string[] = []): Promise<void> {
  await page.waitForLoadState('networkidle');
  const axe = new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa', 'wcag22aa']);
  exclude.forEach((selector) => axe.exclude(selector));
  const results = await axe.analyze();
  expect(results.passes.length, 'axe checked nothing').toBeGreaterThan(0);
  const found = results.violations.map((v) => `${v.id} (${v.impact}): ${v.help}\n${v.nodes.map((n) => `  ${n.target.join(' ')}: ${n.failureSummary}`).join('\n')}`);
  expect(found, found.join('\n\n')).toEqual([]);
}

/** The app's Content-Security-Policy, as the API sends it (src/Vitals.Api/Http/SecurityHeaders.cs, AppPolicy). */
export const APP_POLICY =
  "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; font-src 'self'; " +
  "connect-src 'self'; object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'";

/** The seeded Developed System template (spec 1, 11: seeded templates have fixed ids). */
export const DEVELOPED_SYSTEM = '5eed0000-0000-7000-8000-000000000002';

/**
 * Gives the Developed System template a version 2, through the API, as a template editor will (once per run): it adds
 * a field, takes "Build and deploy" away and renames "Repositories". Permit Portal, a Developed System of the sample
 * data, then has an update to review.
 */
export async function addDevelopedVersion2(page: Page): Promise<void> {
  const status = await page.evaluate(async (id) => {
    const current = (await (await fetch(`/api/v1/templates/${id}`)).json()) as { currentVersion: number; sections: unknown[]; fields: { key: string; label: string }[] };
    if (current.currentVersion > 1) {
      return 200;
    }

    const xsrf = decodeURIComponent(document.cookie.split('; ').find((c) => c.startsWith('XSRF-TOKEN='))?.split('=')[1] ?? '');
    const fields = current.fields
      .filter((field) => field.key !== 'buildAndDeploy')
      .map((field) => (field.key === 'repositories' ? { ...field, label: 'Source repositories' } : field));
    fields.push({ key: 'runbook', section: 'development', label: 'Runbook', type: 'url', help: 'Where the on-call steps are written down.', order: 30 } as never);
    const response = await fetch(`/api/v1/templates/${id}`, {
      method: 'PUT',
      headers: { 'Content-Type': 'application/json', 'X-XSRF-TOKEN': xsrf },
      body: JSON.stringify({ expectedVersion: current.currentVersion, sections: current.sections, fields }),
    });
    return response.status;
  }, DEVELOPED_SYSTEM);
  expect(status).toBe(200);
}

/**
 * Types a query into the top bar's search box, as a person would: on a phone (700 px or less) the box opens the search
 * sheet, a modal dialog with a box of its own, which is typed in once it has the focus.
 */
export async function quickSearch(page: Page, q: string): Promise<void> {
  await page.locator('#gq').click();
  if (page.viewportSize()!.width <= 700) {
    await expect(page.locator('dialog.gsheet #gq-sheet')).toBeFocused();
    await page.locator('#gq-sheet').fill(q);
  } else {
    await page.locator('#gq').fill(q);
  }
}

/** Opens a system's edit page from its record page, as a person would. */
export async function openEdit(page: Page, name: string): Promise<void> {
  await page.goto('/systems');
  await page.getByRole('link', { name, exact: true }).click();
  await expect(page.getByRole('heading', { level: 1, name })).toBeVisible();
  await page.getByRole('link', { name: 'Edit', exact: true }).click();
  await expect(page.locator('#edit-title')).toHaveText(name);
  // The editors load with the page; it is ready once each field has one.
  await expect(page.locator('app-field-editor:empty')).toHaveCount(0);
}

/** Calls the API as the signed-in person (the browser's cookies), with the antiforgery header; works from any page. */
export async function api(page: Page, method: string, path: string, body?: unknown): Promise<{ status: number; json: unknown }> {
  const xsrf = (await page.context().cookies()).find((c) => c.name === 'XSRF-TOKEN')?.value ?? '';
  const response = await page.request.fetch(`/api/v1${path}`, {
    method,
    headers: { 'X-XSRF-TOKEN': decodeURIComponent(xsrf) },
    data: body,
  });
  return { status: response.status(), json: response.headers()['content-type']?.includes('json') ? await response.json() : null };
}

/** Sets the signed-in Administrator's own email address through the users API (null clears it). */
export async function setEmail(page: Page, email: string | null): Promise<void> {
  const me = (await api(page, 'GET', '/me')).json as { id: string };
  const put = await api(page, 'PUT', `/users/${me.id}`, { displayName: 'Administrator', email, roles: ['Administrator'], isActive: true });
  expect(put.status).toBe(200);
}
