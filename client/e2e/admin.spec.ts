import { type Browser, type Locator, type Page, expect, test } from '@playwright/test';
import { api, chooseTheme, expectAccessible, signIn } from './support';

/** Jordan Castillo owns Permit Portal in the sample data, by this address. */
const JORDAN = { name: 'Jordan Castillo', userName: 'jcastillo', email: 'jordan.castillo@riverton.example' };

interface LookupList {
  readonly values: readonly object[];
  readonly version: number;
}

interface SettingsRead {
  readonly defaultReviewCycleDays: number;
  readonly expiryReminderWindows: number[];
  readonly organizationName: string | null;
  readonly publicAddress: string | null;
  readonly version: number;
}

/** Waits for a dialog's opening animation to finish, so axe sees its colours as they are. */
async function opened(dialog: Locator): Promise<void> {
  await dialog.evaluate((el) => Promise.all(el.getAnimations({ subtree: true }).map((animation) => animation.finished)));
}

/** Signs in on a page of its own (another person's browser), and says what the sign-in page said if it refused. */
async function signInAs(browser: Browser, userName: string, password: string): Promise<{ page: Page; refused: string | null }> {
  const page = await (await browser.newContext()).newPage();
  await page.goto('/sign-in');
  await page.getByLabel('User name').fill(userName);
  await page.getByLabel('Password', { exact: true }).fill(password);
  await page.getByRole('button', { name: 'Sign in' }).click();
  const refused = page.locator('.note--err[role="alert"]');
  await expect(refused.or(page.locator('#gq'))).toBeVisible();
  return { page, refused: (await refused.count()) > 0 ? ((await refused.textContent()) ?? '').trim() : null };
}

test('admin: an Administrator creates an account with an email, which signs in with Only mine on offer; a reset password; deactivation stops sign-in', async ({ page, browser }) => {
  await signIn(page, '/dashboard');

  // 1. From the rail's Admin item to the Users list, and New user: the user name is suggested from the name.
  await page.getByRole('link', { name: 'Admin' }).click();
  await expect(page.getByRole('heading', { level: 1, name: 'Administration' })).toBeVisible();
  await page.getByRole('link', { name: 'Users', exact: true }).first().click();
  await expect(page.getByRole('heading', { level: 1, name: 'Users' })).toBeVisible();
  await page.getByRole('button', { name: 'New user' }).first().click();
  const dialog = page.getByRole('dialog', { name: 'New user' });
  await dialog.getByRole('textbox', { name: 'Name', exact: true }).fill(JORDAN.name);
  await expect(dialog.getByLabel('User name')).toHaveValue(JORDAN.userName);
  await dialog.getByLabel('Email').fill(JORDAN.email);
  await dialog.locator('label.rplate').filter({ hasText: 'Editor' }).click();
  await dialog.getByRole('button', { name: 'Create account' }).click();

  // 2. The password VITALS made, shown once.
  const created = page.getByRole('dialog', { name: 'Account created' });
  await expect(created.locator('.done')).toContainText(`${JORDAN.name} can sign in now`);
  const first = ((await created.locator('.once__val').textContent()) ?? '').trim();
  expect(first).toMatch(/^[A-Z][a-z]+-[a-z]+-[a-z]+-\d{2}$/);
  await created.getByRole('link', { name: 'Open Jordan’s account' }).click();
  await expect(page.getByRole('heading', { level: 1, name: JORDAN.name })).toBeVisible();
  await expect(page.locator('.plate__grid .cell').filter({ hasText: 'Records with this email' })).toContainText('Owner of Permit Portal');

  // 3. Jordan signs in with it, and Only mine is on offer: the account has an email.
  const jordan = await signInAs(browser, JORDAN.userName, first);
  expect(jordan.refused).toBeNull();
  await jordan.page.goto('/dashboard');
  await expect(jordan.page.getByRole('switch', { name: 'Only mine' })).not.toHaveAttribute('aria-disabled', 'true');

  // 4. A reset: a new password, shown once; Jordan's session ends, the old password stops working, the new one works.
  await page.getByRole('button', { name: 'Reset password' }).click();
  const reset = page.getByRole('dialog', { name: 'Reset Jordan’s password?' });
  await reset.getByRole('button', { name: 'Reset password' }).click();
  const done = page.getByRole('dialog', { name: 'New password for Jordan' });
  await expect(done.locator('.audited')).toContainText('Recorded in the audit log: today at');
  await opened(done);
  await expectAccessible(page);
  const second = ((await done.locator('.once__val').textContent()) ?? '').trim();
  expect(second).not.toBe(first);
  await done.getByRole('button', { name: 'Done' }).click();
  await jordan.page.reload();
  await expect(jordan.page).toHaveURL(/\/sign-in/);
  expect((await signInAs(browser, JORDAN.userName, first)).refused).toContain('The user name or password is incorrect.');
  expect((await signInAs(browser, JORDAN.userName, second)).refused).toBeNull();

  // 5. Deactivated, Jordan can't sign in, even with the right password.
  await page.getByRole('button', { name: 'Deactivate' }).click();
  const deactivate = page.getByRole('dialog', { name: 'Deactivate Jordan Castillo?' });
  await expect(deactivate.locator('.is-warn')).toContainText('Jordan owns Permit Portal. Its reminders still go to jordan.castillo@riverton.example until it gets a new owner.');
  await opened(deactivate);
  await expectAccessible(page);
  await deactivate.getByRole('button', { name: 'Deactivate Jordan' }).click();
  await expect(page.locator('.arch')).toContainText('Jordan can’t sign in.');
  expect((await signInAs(browser, JORDAN.userName, second)).refused).toContain('This account is deactivated.');

  // 6. Your own account can't be deactivated: the button says why.
  await page.goto('/admin/users/admin');
  await expect(page.locator('.selfnote')).toHaveText('You can’t deactivate your own account.');
  await expect(page.locator('.btn--locked')).toHaveAttribute('aria-disabled', 'true');
});

test('admin: a lookup value renamed and moved with the keyboard, and the organization name on the sign-in page', async ({ page, browser }) => {
  await signIn(page, '/admin');
  const types = (await api(page, 'GET', '/lookups/SystemType')).json as LookupList;
  const settings = (await api(page, 'GET', '/settings')).json as SettingsRead;

  try {
    // 1. Rename Vended and move it down with the keyboard; the save bar lists both changes.
    await page.getByRole('link', { name: 'Lookups' }).first().click();
    await expect(page.getByRole('heading', { level: 1, name: 'Lookups' })).toBeVisible();
    await page.getByRole('link', { name: /System types/ }).click();
    await expect(page).toHaveURL(/\/admin\/lookups\/system-types$/);
    await page.getByLabel('Label for Vended').fill('Vendor product');
    await page.getByRole('button', { name: 'Move Vendor product down' }).focus();
    await page.keyboard.press('Enter');
    await expect(page.locator('[aria-live="polite"]').filter({ hasText: 'Moved' })).toHaveText('Moved Vendor product to position 2 of 3.');
    await expect(page.getByRole('button', { name: 'Move Vendor product down' })).toBeFocused();
    await page.getByRole('button', { name: '2 unsaved changes' }).click();
    await expect(page.locator('#lk-changes li')).toHaveText(['Vended Label “Vended” → “Vendor product”', 'Vendor product Moved from 1 to 2']);

    // 2. Leaving for another list asks first; staying keeps the changes.
    await page.getByRole('link', { name: /Environments/ }).click();
    const leave = page.getByRole('dialog', { name: 'Leave without saving?' });
    await leave.getByRole('button', { name: 'Stay' }).click();
    await expect(page).toHaveURL(/\/admin\/lookups\/system-types$/);

    // 3. Saved, the list reads back in its new order, and the Systems list offers the new label.
    await page.getByRole('button', { name: 'Save system types' }).click();
    await expect(page.locator('.savebar__status')).toHaveText('No unsaved changes');
    await page.reload();
    await expect(page.locator('tbody tr').nth(1).locator('input').first()).toHaveValue('Vendor product');
    await page.goto('/systems');
    await expect(page.locator('#f-type option')).toContainText(['Vendor product']);

    // 4. The organization name: saved in Settings, shown above Sign in to anyone.
    await page.goto('/admin/settings');
    await page.getByLabel('Organization name').fill('Riverton County IT Services');
    await expect(page.locator('.where__live')).toHaveText('Not saved yet');
    await page.getByRole('button', { name: 'Save settings' }).click();
    await expect(page.locator('.savebar__status')).toContainText('Saved today at');
    const visitor = await (await browser.newContext()).newPage();
    await visitor.goto('/sign-in');
    await expect(visitor.locator('.eyebrow').first()).toHaveText('Riverton County IT Services');

    // 5. The admin pages meet WCAG 2.2 A and AA, in Light and Dark.
    for (const theme of ['Light', 'Dark'] as const) {
      await chooseTheme(page, theme);
      await expectAccessible(page);
      await page.goto('/admin/lookups/system-classes');
      await page.getByLabel('Review cycle for class B, in days').fill('120');
      await expect(page.locator('.lk-impact')).toBeVisible();
      await expectAccessible(page);
      await page.getByRole('button', { name: 'Discard changes' }).click();
      await page.goto('/admin/settings');
    }
  } finally {
    // The other tests read the sample data's types and the organization's name as they were.
    const now = (await api(page, 'GET', '/lookups/SystemType')).json as LookupList;
    expect((await api(page, 'PUT', '/lookups/SystemType', { values: types.values, expectedVersion: now.version })).status).toBe(200);
    const current = (await api(page, 'GET', '/settings')).json as SettingsRead;
    const put = { defaultReviewCycleDays: settings.defaultReviewCycleDays, expiryReminderWindows: settings.expiryReminderWindows, organizationName: settings.organizationName, publicAddress: settings.publicAddress, expectedVersion: current.version };
    expect((await api(page, 'PUT', '/settings', put)).status).toBe(200);
  }
});
