import { mkdirSync } from 'node:fs';
import { type Page, expect, test } from '@playwright/test';
import { APP_POLICY, addDevelopedVersion2, chooseTheme, expectAccessible, openEdit, openHarbor, signIn } from './support';

/** The 2b flow of sub-project 2 spec 7: create a system, edit it, see a validation error and a conflict, and save. */
test('editing: create a system, edit it, see a validation error and a conflict, and save', async ({ page }) => {
  await signIn(page);

  // 1. Create a system: the dialog, then its edit page with the template's required fields marked.
  await page.getByRole('button', { name: 'New system' }).click();
  const dialog = page.getByRole('dialog', { name: 'New system' });
  await dialog.locator('.tplcard').filter({ hasText: 'Vended System' }).click();
  await dialog.getByRole('textbox', { name: /^Name/ }).fill('Beacon Evidence');
  await dialog.getByLabel('Class B, reviewed every 180 days').check();
  await expect(dialog.getByRole('radio', { name: 'Vended', exact: true })).toBeChecked();
  await dialog.getByRole('button', { name: 'Create system' }).click();
  await expect(page).toHaveURL(/\/systems\/[^/]+\/edit$/);
  await expect(page.getByRole('heading', { name: 'New record — fill in what you know' })).toBeVisible();
  await expect(page.locator('.outline li').filter({ hasText: 'Support contacts' })).toContainText('1 to fill');

  // 2. Edit it: a short description, and a server whose IP address is mistyped.
  await page.getByRole('textbox', { name: 'Short description' }).fill('Evidence management for the county’s cases.');
  await page.getByRole('button', { name: 'Add server' }).click();
  await page.getByLabel('Host name, row 1').fill('beacon-p01.corp.riverton.example');
  await page.getByLabel('IP address, row 1').fill('10.40.1.300');
  await page.getByRole('button', { name: 'Save changes' }).click();

  // 3. The API refuses it: the problem is on its field, listed at the top and counted in the outline.
  await expect(page.locator('#err-summary')).toContainText('Beacon Evidence wasn’t saved. 1 value needs fixing.');
  await expect(page.locator('#err-summary')).toContainText('Environments · row 1 IP address');
  await expect(page.getByLabel('IP address, row 1')).toHaveAttribute('aria-invalid', 'true');
  await expect(page.locator('.outline li').filter({ hasText: 'Environments' })).toContainText('1 error');
  await page.getByLabel('IP address, row 1').fill('10.40.1.30');
  await expect(page.locator('#err-summary')).toHaveCount(0);

  // 4. Someone else (here, another tab) saves first: a conflict, kept edits, and their changes beside ours.
  const other = await page.context().newPage();
  await other.goto(page.url());
  await other.getByRole('textbox', { name: 'Vendor name' }).fill('Axon Enterprise');
  await other.getByRole('button', { name: 'Save changes' }).click();
  await expect(other).toHaveURL(/\/systems\/[^/]+$/);
  await other.close();

  await page.getByRole('textbox', { name: 'Vendor name' }).fill('Axon');
  await page.getByRole('button', { name: 'Save changes' }).click();
  await expect(page.getByRole('heading', { name: /^Administrator saved this record at .+ while you were editing$/ })).toBeVisible();
  await expect(page.getByRole('textbox', { name: 'Vendor name' })).toHaveValue('Axon');
  await page.getByRole('button', { name: 'Review their changes' }).click();
  await expect(page.getByRole('heading', { level: 1, name: 'Review changes' })).toBeVisible();
  await expect(page.locator('.cmpgroup--decide')).toContainText('Vendor name');
  mkdirSync('e2e-screenshots', { recursive: true });
  await page.screenshot({ path: 'e2e-screenshots/review-changes-1440-light.png', fullPage: true });
  await page.locator('#cmp-vendorName').getByRole('radio', { name: /Use theirs/ }).check();

  // 5. Save: the record's page opens with everything saved.
  await page.getByRole('button', { name: 'Save with these choices' }).click();
  await expect(page).toHaveURL(/\/systems\/[^/]+$/);
  await expect(page.getByText('Saved 2 changes to Beacon Evidence.')).toBeVisible();
  await expect(page.getByRole('heading', { level: 1, name: 'Beacon Evidence' })).toBeVisible();
  await expect(page.locator('.plate')).toContainText('Evidence management for the county’s cases.');
  await expect(page.locator('#sec-environments')).toContainText('beacon-p01.corp.riverton.example');
  await expect(page.locator('#sec-vendor')).toContainText('Axon Enterprise');
});

test('rich text works under the app’s Content-Security-Policy', async ({ page }) => {
  const refused: string[] = [];
  page.on('console', (message) => {
    if (/Content Security Policy/i.test(message.text())) {
      refused.push(message.text());
    }
  });
  await page.addInitScript(() => {
    document.addEventListener('securitypolicyviolation', (event) => console.error(`Content Security Policy: ${event.violatedDirective} ${event.blockedURI}`));
  });
  // The page is served with the policy the API puts on it (the dev server sends none).
  await page.route(/\/edit$/, async (route) => {
    const response = await route.fetch();
    await route.fulfill({ response, headers: { ...response.headers(), 'content-security-policy': APP_POLICY } });
  });

  await signIn(page);
  await openHarbor(page);
  await page.goto(`${page.url()}/edit`);
  const text = page.getByRole('textbox', { name: 'Long description' });
  await text.click();
  await page.keyboard.press('Control+End');
  await page.keyboard.press('Meta+ArrowDown');
  await page.keyboard.type(' Checked under the policy.');
  await page.getByRole('toolbar', { name: 'Formatting for Long description' }).getByRole('button', { name: 'Bulleted list' }).click();
  await expect(text.locator('ul li')).toContainText('Checked under the policy.');
  await expect(page.locator('.savebar')).toContainText('1 unsaved change');
  expect(refused).toEqual([]);
});

/** Each 2b screen and dialog, and the states that add something to look at. */
const screens: { name: string; open: (page: Page) => Promise<void> }[] = [
  { name: 'the edit page', open: (page) => openEdit(page, 'Harbor HR') },
  {
    name: 'the edit page with the API’s problems on their fields',
    open: async (page) => {
      await openEdit(page, 'Harbor HR');
      await page.getByLabel('IP address, row 1').fill('10.20.4.311');
      await page.getByRole('button', { name: 'Save changes' }).click();
      await expect(page.locator('#err-summary')).toBeVisible();
    },
  },
  {
    name: 'the create dialog',
    open: async (page) => {
      await page.goto('/systems');
      await page.getByRole('button', { name: 'New system' }).click();
      await expect(page.getByRole('dialog', { name: 'New system' }).locator('.tplcard').first()).toBeVisible();
    },
  },
  {
    name: 'the add-field dialog',
    open: async (page) => {
      await openEdit(page, 'Harbor HR');
      await page.getByRole('button', { name: 'Add field to this record' }).click();
      await page.getByRole('dialog', { name: 'Add field to this record' }).getByRole('button', { name: /^Text / }).click();
      await expect(page.locator('#af-label')).toBeVisible();
    },
  },
  {
    name: 'the leave prompt',
    open: async (page) => {
      await openEdit(page, 'Harbor HR');
      await page.getByRole('textbox', { name: 'Vendor name' }).fill('Northwind');
      await page.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'Knowledge' }).click();
      await expect(page.getByRole('dialog', { name: 'Leave without saving?' })).toBeVisible();
    },
  },
  {
    name: 'someone else’s changes beside yours',
    open: async (page) => {
      await openEdit(page, 'Permit Portal');
      const other = await page.context().newPage();
      await other.goto(page.url());
      await other.getByRole('textbox', { name: 'Short description' }).fill(`Permits, fees and inspections online (${Date.now()}).`);
      await other.getByRole('button', { name: 'Save changes' }).click();
      await expect(other).toHaveURL(/\/systems\/[^/]+$/);
      await other.close();
      await page.getByRole('textbox', { name: 'Short description' }).fill('Online permits for residents and contractors.');
      await page.getByRole('button', { name: 'Save changes' }).click();
      await page.getByRole('button', { name: 'Review their changes' }).click();
      await expect(page.getByRole('heading', { level: 1, name: 'Review changes' })).toBeVisible();
    },
  },
  {
    name: 'the template change notice',
    open: async (page) => {
      await addDevelopedVersion2(page);
      await page.goto('/systems');
      await page.getByRole('link', { name: 'Permit Portal', exact: true }).click();
      await page.getByRole('link', { name: 'Review template update' }).click();
      await expect(page.getByRole('heading', { level: 1, name: 'Review template update' })).toBeVisible();
    },
  },
  {
    name: 'the archive confirmation',
    open: async (page) => {
      await openHarbor(page);
      await page.getByRole('button', { name: 'Archive system' }).click();
      await expect(page.getByRole('dialog', { name: 'Archive Harbor HR?' })).toBeVisible();
    },
  },
];

for (const theme of ['Light', 'Dark'] as const) {
  for (const screen of screens) {
    test(`${screen.name} meets WCAG 2.2 A and AA in ${theme}`, async ({ page }) => {
      await signIn(page);
      await chooseTheme(page, theme);
      await screen.open(page);
      await expectAccessible(page);
    });
  }
}

test('the keyboard moves through the edit page in order: its head, then Identity’s fields', async ({ page }) => {
  await signIn(page);
  await openEdit(page, 'Harbor HR');
  await page.locator('#edit-title').focus();
  const names: string[] = [];
  for (let i = 0; i < 5; i++) {
    await page.keyboard.press('Tab');
    names.push(await page.evaluate(() => {
      const el = document.activeElement as HTMLInputElement;
      return el.type === 'radio' ? `radio ${el.value}` : el.id || (el.textContent ?? '').replace(/\s+/g, ' ').trim();
    }));
  }

  expect(names).toEqual(['View record', 'id-name', 'id-aliases', 'id-short', 'radio Vended']);
});
