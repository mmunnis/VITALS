import { type Browser, type Page, expect, test } from '@playwright/test';
import { ADMIN, api, chooseTheme, expectAccessible, setEmail, signIn } from './support';

/** The tenant and app the fake Microsoft (e2e/fake-entra.mjs) knows, and the secret it expects. */
const TENANT = '4d1c7a2e-9b3f-4e8a-a6d2-71f0c5b38e94';
const CLIENT = '5b7e2c91-0d4a-4f6b-8e13-c2a9f7d6041b';
const SECRET = 'fake-entra-client-secret';

/** An account made for this test, with the email the fake Microsoft gives Dana. */
const DANA = { userName: 'dwhitfield', displayName: 'Dana Whitfield', email: 'dana.whitfield@riverton.example' };

/** Another person's browser. */
async function another(browser: Browser): Promise<Page> {
  return (await browser.newContext()).newPage();
}

/** Signs in at the fake Microsoft as one of its people, from the sign-in page's Microsoft button. */
async function microsoft(page: Page, who: string, button = 'Sign in with Microsoft'): Promise<void> {
  await page.getByRole('button', { name: button }).click();
  await expect(page.getByRole('heading', { name: 'Fake Microsoft sign-in' })).toBeVisible();
  await page.getByRole('link', { name: `Sign in as ${who}` }).click();
}

/** Shows a signed-out page in a colour scheme, once its colours have finished changing (axe reads them). */
async function scheme(page: Page, colorScheme: 'light' | 'dark'): Promise<void> {
  await page.emulateMedia({ colorScheme });
  // A transition that another one replaces is cancelled, and its promise rejects: that one has finished too.
  await page.evaluate(() => Promise.all(document.getAnimations().map((animation) => animation.finished.catch(() => undefined))));
}

/** Chooses a mode's plate on the Sign-in page. */
async function chooseMode(page: Page, mode: 'Local' | 'Hybrid' | 'SSO only'): Promise<void> {
  await page.locator('label.mplate').filter({ has: page.locator('b', { hasText: new RegExp(`^${mode}`) }) }).click();
}

test('sign-in: an Administrator sets up Microsoft sign-in; people sign in with Microsoft or are told why not; break-glass in SSO only (axe in light and dark)', async ({ page, browser }) => {
  // The sign-in helper waits to leave any address with "/sign-in" in it, the Admin Sign-in page's too.
  await signIn(page, '/admin');
  await page.getByRole('link', { name: 'Sign-in', exact: true }).click();

  try {
    // 1. The Entra app, tested from the server, then Hybrid.
    await expect(page.getByRole('heading', { level: 1, name: 'Sign-in' })).toBeVisible();
    await expect(page.locator('input[name="mode"][value="hybrid"]')).toBeDisabled();
    await page.getByLabel('Tenant ID').fill(TENANT);
    await page.getByLabel(/^Tenant name/).fill('Riverton County');
    await page.getByLabel('Client ID').fill(CLIENT);
    await page.locator('#secret-new').fill(SECRET);
    await page.getByRole('button', { name: 'Test the connection' }).click();
    await expect(page.locator('.testres')).toContainText('Microsoft Entra ID answered for Riverton County');
    await chooseMode(page, 'Hybrid');
    await expect(page.locator('.whatnext')).toContainText('Local to Hybrid');
    await page.getByRole('button', { name: 'Save sign-in settings' }).click();
    await expect(page.locator('.toast').filter({ hasText: 'Saved. Sign-in is now Hybrid' })).toBeVisible();
    await expect(page.locator('.mplate').filter({ hasText: 'In use' })).toContainText('Hybrid');
    for (const theme of ['Light', 'Dark'] as const) {
      await chooseTheme(page, theme);
      await expectAccessible(page);
    }

    // 2. Dana has an account: her first Microsoft sign-in links it, by email, and takes her where she was going.
    const created = await api(page, 'POST', '/users', { userName: DANA.userName, displayName: DANA.displayName, email: DANA.email, roles: ['Reader', 'Editor'] });
    expect(created.status).toBe(201);
    const danaPassword = (created.json as { password: string }).password;
    const dana = await another(browser);
    await dana.goto('/systems');
    await expect(dana).toHaveURL(/\/sign-in\?returnUrl=%2Fsystems$/);
    await expect(dana.locator('.head .sub')).toHaveText('Use your Riverton County Microsoft account, or a VITALS user name and password.');
    await microsoft(dana, 'Dana Whitfield');
    await expect(dana.getByRole('heading', { level: 1, name: 'Systems' })).toBeVisible();

    // 3. Jamie has no account: the sign-in page says so, with the Microsoft account it saw, and offers another one.
    const jamie = await another(browser);
    await jamie.goto('/sign-in');
    await microsoft(jamie, 'Jamie Ortiz');
    await expect(jamie).toHaveURL(/\/sign-in\?microsoft=no-account$/);
    await expect(jamie.locator('.msg')).toContainText('There’s no VITALS account for this Microsoft account.');
    await expect(jamie.locator('.msid')).toContainText('jamie.ortiz@riverton.example');
    await expect(jamie.getByRole('button', { name: 'Use a different Microsoft account' })).toBeVisible();
    for (const colors of ['light', 'dark'] as const) {
      await scheme(jamie, colors);
      await expectAccessible(jamie);
    }

    // 4. Someone from another organization is refused without their account being shown.
    const contoso = await another(browser);
    await contoso.goto('/sign-in');
    await microsoft(contoso, 'Someone at Contoso');
    await expect(contoso.locator('.msg')).toContainText('That Microsoft account is from another organization.');
    await expect(contoso.locator('.msid')).toHaveCount(0);

    // 5. The Users list and Dana's page show the link.
    await page.goto('/admin/users?microsoft=linked');
    await expect(page.locator('tbody tr')).toHaveCount(1);
    await expect(page.locator('tbody tr .col-ms')).toContainText('Linked');
    await page.getByRole('link', { name: DANA.displayName }).click();
    await expect(page.locator('app-microsoft-panel .mslink__lead')).toContainText(`Linked to Microsoft as ${DANA.email}`);
    await expect(page.locator('app-microsoft-panel .lhist li').first()).toContainText('At Dana’s first Microsoft sign-in, matched by email');
    await expectAccessible(page);

    // 6. SSO only waits for an Administrator who has signed in with Microsoft: the admin signs out and back in with it.
    await setEmail(page, 'marcus.lee@riverton.example');
    await page.goto('/admin/sign-in');
    await chooseMode(page, 'SSO only');
    await expect(page.locator('app-sign-in-effect h2')).toHaveText('SSO only can’t be turned on yet');
    await expectAccessible(page);
    await page.getByRole('button', { name: 'Sign out and sign in with Microsoft' }).click();
    await page.getByRole('link', { name: 'Sign in as Marcus Lee' }).click();
    await expect(page.getByRole('heading', { level: 1, name: 'Sign-in' })).toBeVisible();
    await chooseMode(page, 'SSO only');
    await expect(page.locator('.whatnext')).toContainText('Passwords stop working for everyone except Administrators.');
    await page.getByRole('button', { name: 'Save sign-in settings' }).click();
    await expect(page.locator('.toast').filter({ hasText: 'Saved. Sign-in is now SSO only' })).toBeVisible();

    // 7. SSO only: Dana's password is refused with the one answer; the admin's works behind the link, for when Microsoft isn't.
    const glass = await another(browser);
    await glass.goto('/sign-in');
    await expect(glass.getByRole('button', { name: 'Sign in with Microsoft' })).toBeVisible();
    await glass.getByRole('button', { name: 'Sign in with a VITALS password' }).click();
    await expect(glass.getByLabel('User name')).toBeFocused();
    await glass.getByLabel('User name').fill(DANA.userName);
    await glass.getByLabel('Password', { exact: true }).fill(danaPassword);
    await glass.getByRole('button', { name: 'Sign in with password' }).click();
    await expect(glass.locator('.bg .msg')).toContainText('VITALS couldn’t sign you in with a password.');
    for (const colors of ['light', 'dark'] as const) {
      await scheme(glass, colors);
      await expectAccessible(glass);
    }

    await glass.getByLabel('User name').fill(ADMIN.userName);
    await glass.getByLabel('Password', { exact: true }).fill(ADMIN.password);
    await glass.getByRole('button', { name: 'Sign in with password' }).click();
    await expect(glass).not.toHaveURL(/\/sign-in/);
  } finally {
    // The other tests sign in with a password, on a sign-in page in Local, as the admin without an email.
    const current = (await api(page, 'GET', '/settings/sign-in')).json as { version: number };
    const local = { mode: 'local', tenantId: TENANT, tenantName: 'Riverton County', clientId: CLIENT, clientSecret: null, allowedGroups: [], expectedVersion: current.version };
    expect((await api(page, 'PUT', '/settings/sign-in', local)).status).toBe(200);
    await setEmail(page, null);
  }
});
