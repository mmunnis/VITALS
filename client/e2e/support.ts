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

/** Opens the Payroll export feed from Harbor HR's components. */
export async function openPayrollFeed(page: Page): Promise<void> {
  await openHarbor(page);
  await page.locator('#sec-panel-components').getByRole('link', { name: 'Payroll export feed' }).click();
  await expect(page.getByRole('heading', { level: 1, name: 'Payroll export feed' })).toBeVisible();
}

/**
 * Checks the page with axe against WCAG 2.2 A and AA (sub-project 2 spec 7), colour contrast included, once the screen
 * has settled. Reports every violation with the elements it found.
 */
export async function expectAccessible(page: Page): Promise<void> {
  await page.waitForLoadState('networkidle');
  const results = await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa', 'wcag22aa']).analyze();
  expect(results.passes.length, 'axe checked nothing').toBeGreaterThan(0);
  const found = results.violations.map((v) => `${v.id} (${v.impact}): ${v.help}\n${v.nodes.map((n) => `  ${n.target.join(' ')}: ${n.failureSummary}`).join('\n')}`);
  expect(found, found.join('\n\n')).toEqual([]);
}
