import { type Page, expect, test } from '@playwright/test';
import { chooseTheme, expectAccessible, signIn, words } from './support';

/** Dana Whitfield owns Harbor HR in the sample data, and is one of its internal support contacts. */
const DANA = 'dana.whitfield@riverton.example';

/** The seeded Vended System template (spec 1, 11: seeded templates have fixed ids). */
const VENDED_SYSTEM = '5eed0000-0000-7000-8000-000000000001';

/** Calls the API as the signed-in person (the browser's cookies), with the antiforgery header; works from any page. */
async function api(page: Page, method: string, path: string, body?: unknown): Promise<{ status: number; json: unknown }> {
  const xsrf = (await page.context().cookies()).find((c) => c.name === 'XSRF-TOKEN')?.value ?? '';
  const response = await page.request.fetch(`/api/v1${path}`, {
    method,
    headers: { 'X-XSRF-TOKEN': decodeURIComponent(xsrf) },
    data: body,
  });
  return { status: response.status(), json: response.headers()['content-type']?.includes('json') ? await response.json() : null };
}

/** Sets the signed-in Administrator's own email address through the users API (null clears it). */
async function setEmail(page: Page, email: string | null): Promise<void> {
  const me = (await api(page, 'GET', '/me')).json as { id: string };
  const put = await api(page, 'PUT', `/users/${me.id}`, { displayName: 'Administrator', email, roles: ['Administrator'], isActive: true });
  expect(put.status).toBe(200);
}

/** Waits for the dashboard's next answer. */
function answer(page: Page) {
  return page.waitForResponse((r) => r.url().includes('/api/v1/dashboard') && r.request().method() === 'GET');
}

/**
 * Puts the shared sample data and the account back as they were, whatever happened: the systems made here archived, no
 * email, and none of the dashboard's preferences (the theme back to System). The page is left first, so nothing it still
 * meant to save can land afterwards.
 */
async function putBack(page: Page, made: readonly string[]): Promise<void> {
  await page.goto('about:blank');
  for (const id of made) {
    await api(page, 'DELETE', `/systems/${id}`);
  }

  await setEmail(page, null);
  const preferences = (await api(page, 'GET', '/me/preferences')).json as Record<string, unknown>;
  const sizes = Object.entries((preferences['pageSizes'] ?? {}) as Record<string, number>).filter(([key]) => !key.startsWith('dashboard.'));
  const kept = Object.fromEntries(Object.entries(preferences).filter(([key]) => !key.startsWith('dashboard.')));
  expect((await api(page, 'PUT', '/me/preferences', { ...kept, theme: 'system', pageSizes: Object.fromEntries(sizes) })).status).toBe(200);
}

test('dashboard: the start page, its panels on the sample data, Only mine by the account’s email, the threshold and paging', async ({ page }) => {
  // 1. Signing in opens the dashboard; the rail's Dashboard is the current page.
  await signIn(page);
  const made: string[] = [];
  try {
    await shownOnTheSampleData(page, made);
  } finally {
    await putBack(page, made);
  }
});

async function shownOnTheSampleData(page: Page, made: string[]): Promise<void> {
  await expect(page).toHaveURL(/\/dashboard$/);
  await expect(page.getByRole('heading', { level: 1, name: 'Work queue' })).toBeVisible();
  await expect(page.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'Dashboard' })).toHaveAttribute('aria-current', 'page');

  // 2. The panels, on the sample data.
  const expiring = page.getByRole('region', { name: 'Expiring soon' });
  const review = page.getByRole('region', { name: 'Needs review' });
  const incomplete = page.getByRole('region', { name: 'Incomplete' });
  const recent = page.getByRole('region', { name: 'Recently updated by you' });
  await expect(expiring.locator('tbody tr').first()).toContainText(words('Critical 6 d'));
  await expect(expiring.locator('tbody tr').first()).toContainText('keystone-mgmt.corp.riverton.example');
  const sftp = expiring.locator('tbody tr').filter({ hasText: 'svc_harbor_sftp' });
  await expect(sftp).toContainText(words('Harbor HR › Payroll export feed'));
  await expect(sftp).toContainText(words('Dana Whitfield HRIS Team'));
  await expect(review.locator('tbody tr').first()).toContainText(words('Overdue 122 d , 122 days overdue A Permit Portal'));
  await expect(incomplete.locator('.ilist > li').filter({ hasText: 'Riverton ERP' })).toContainText('“Support contacts” is empty.');
  await expect(recent.locator('.pempty')).toContainText('You haven’t changed anything yet.');

  // 3. An account without an email can't use Only mine, and is told why.
  const mine = page.getByRole('switch', { name: 'Only mine' });
  await expect(mine).toHaveAttribute('aria-disabled', 'true');
  await expect(page.locator('#mine-who')).toHaveText('Your account has no email address, so VITALS can’t tell which records are yours. An Administrator can add one.');

  // 4. With Dana's email, Only mine narrows the panels to Harbor HR, and is remembered.
  await setEmail(page, DANA);
  await page.reload();
  await expect(mine).not.toHaveAttribute('aria-disabled', 'true');
  const saved = page.waitForResponse((r) => r.url().endsWith('/api/v1/me/preferences') && r.request().method() === 'PUT');
  await mine.click();
  await saved;
  await expect(mine).toHaveAttribute('aria-checked', 'true');
  await expect(page.locator('#mine-who')).toHaveText(`Records where ${DANA} is the owner or an internal contact`);
  await expect(page.locator('.page-sub')).toHaveText('What needs attention on the 1 system you own or support, most urgent first.');
  await expect(expiring.locator('tbody tr')).toHaveCount(2);
  await expect(expiring.locator('tbody tr').nth(0)).toContainText('harbor.riverton.example');
  await expect(expiring.locator('tbody tr').nth(1)).toContainText('svc_harbor_sftp');
  await expect(review.locator('.pempty')).toContainText('Your records are all inside their review cycle.');
  await page.reload();
  await expect(mine).toHaveAttribute('aria-checked', 'true');

  // 5. The threshold: Harbor HR was reviewed 41 days ago.
  await review.getByLabel('Also show records not reviewed in').selectOption('30');
  await expect(review.locator('tbody tr')).toHaveCount(1);
  await expect(review.locator('tbody tr')).toContainText(words('Age 41 d , not reviewed in 41 days A Harbor HR'));
  await expect(review.locator('#thr-saved')).toHaveText('Saved');

  // 6. The panels meet WCAG 2.2 A and AA with Only mine on, in Light and Dark.
  for (const theme of ['Dark', 'Light'] as const) {
    await chooseTheme(page, theme);
    await expectAccessible(page);
  }

  // 7. The keyboard: Space turns Only mine off again.
  await mine.focus();
  const off = answer(page);
  const remembered = page.waitForResponse((r) => r.url().endsWith('/api/v1/me/preferences') && r.request().method() === 'PUT');
  await page.keyboard.press('Space');
  await off;
  await remembered;
  await expect(mine).toHaveAttribute('aria-checked', 'false');
  await expect(expiring.locator('tbody tr')).toHaveCount(4);

  // 8. Paging: six new systems fill Recently updated (and Incomplete) past one page.
  for (let i = 1; i <= 6; i++) {
    const created = await api(page, 'POST', '/systems', { name: `Zz Paging ${i}`, typeCode: 'Vended', classCode: 'B', templateId: VENDED_SYSTEM });
    expect(created.status).toBe(201);
    made.push((created.json as { id: string }).id);
  }

  await page.reload();
  await expect(recent.locator('.pfoot__pos')).toHaveText('1–5 of 6 changes');
  await expect(recent.locator('.recent > li').first()).toContainText(words('Zz Paging 6 Created today'));
  await expect(incomplete.locator('.pfoot__pos')).toContainText('1–5 of');
  const next = answer(page);
  await recent.getByRole('button', { name: 'Page 2' }).click();
  await next;
  await expect(recent.locator('.pfoot__pos')).toHaveText('6–6 of 6 changes');
  await expect(recent.locator('.recent > li')).toHaveCount(1);
  await expect(recent.getByRole('button', { name: 'Page 2' })).toBeFocused();
  await recent.getByLabel('Changes per page').selectOption('10');
  await expect(recent.locator('.pfoot__pos')).toHaveText('6 changes');
  await expect(recent.locator('.recent > li')).toHaveCount(6);
}
