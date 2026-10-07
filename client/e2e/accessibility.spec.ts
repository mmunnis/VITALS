import { type Page, expect, test } from '@playwright/test';
import { chooseTheme, expectAccessible, openHarbor, openPayrollFeed, signIn } from './support';

/** Each 2a screen, and the states that add something to look at. */
const screens: { name: string; open: (page: Page) => Promise<void> }[] = [
  {
    name: 'the Systems list',
    open: async (page) => {
      await page.goto('/systems');
      await expect(page.locator('tr.rrow').first()).toBeVisible();
    },
  },
  {
    name: 'the Systems list with no matches',
    open: async (page) => {
      await page.goto('/systems?q=payroll');
      await expect(page.getByRole('heading', { name: 'No systems match “payroll”' })).toBeVisible();
    },
  },
  { name: 'a system’s page', open: openHarbor },
  {
    name: 'a component’s page with a value revealed',
    open: async (page) => {
      await openPayrollFeed(page);
      await page.getByRole('button', { name: 'Reveal value of svc_harbor_sftp' }).click();
      await expect(page.locator('.timer')).toBeVisible();
    },
  },
  {
    name: 'the Mark reviewed dialog',
    open: async (page) => {
      await openHarbor(page);
      await page.getByRole('button', { name: 'Mark reviewed' }).click();
      await expect(page.getByRole('dialog', { name: 'Mark reviewed' })).toBeVisible();
    },
  },
  {
    name: 'the Knowledge list, filtered by a number',
    open: async (page) => {
      await page.goto('/knowledge?q=31');
      await expect(page.locator('tr.krow').first()).toBeVisible();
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

test('the keyboard moves through the Systems list’s filters in order, then the page’s tick, then into the rows', async ({ page }) => {
  await signIn(page);
  await page.getByLabel('Name or alias').focus();

  const order: string[] = [];
  for (let i = 0; i < 10; i++) {
    await page.keyboard.press('Tab');
    order.push(await page.evaluate(() => {
      const el = document.activeElement as HTMLElement;
      return el.getAttribute('aria-label') || el.id || (el.textContent ?? '').replace(/\s+/g, ' ').trim();
    }));
  }

  expect(order).toEqual([
    'f-type',
    'Class A, 4 systems',
    'Class B, no systems',
    'Class C, 2 systems',
    'Class D, no systems',
    'f-owner',
    'Show archived',
    'Select the 6 systems on this page',
    'Select Active Directory',
    'Active Directory',
  ]);
});

test('the keyboard reaches a record page’s outline, then its sections’ controls', async ({ page }) => {
  await signIn(page);
  await openHarbor(page);
  await page.locator('#rec-title').focus();
  const names: string[] = [];
  for (let i = 0; i < 4; i++) {
    await page.keyboard.press('Tab');
    names.push((await page.evaluate(() => document.activeElement?.textContent ?? '')).replace(/\s+/g, ' ').trim());
  }

  expect(names[0]).toBe('Overview');
  expect(names[1]).toBe('Environments 5');
});

test('focus stays visible in forced-colors mode', async ({ page }) => {
  await page.emulateMedia({ forcedColors: 'active' });
  await signIn(page);
  await page.getByLabel('Name or alias').focus();
  await page.keyboard.press('Tab');

  const outline = await page.evaluate(() => getComputedStyle(document.activeElement as Element).outlineStyle);
  expect(outline).not.toBe('none');
});
