import { type Page, expect, test } from '@playwright/test';
import { chooseTheme, expectAccessible, openHarbor, openPayrollFeed, quickSearch, signIn } from './support';

/** Each 2a screen, and the states that add something to look at. */
const screens: { name: string; open: (page: Page) => Promise<void> }[] = [
  {
    name: 'the dashboard, for an account without an email',
    open: async (page) => {
      await page.goto('/dashboard');
      await expect(page.locator('.pempty, section.panel tbody tr').first()).toBeVisible();
    },
  },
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
    name: 'the Reminder settings page',
    open: async (page) => {
      await page.goto('/settings/reminders');
      await expect(page.locator('app-reminder-status h2')).toBeVisible();
    },
  },
  {
    name: 'the Reminders log',
    open: async (page) => {
      await page.goto('/admin/reminders/log');
      await expect(page.locator('.reg__status [role="status"]')).toContainText('last 7 days');
    },
  },
  {
    name: 'the Administration overview',
    open: async (page) => {
      await page.goto('/admin');
      await expect(page.locator('app-overview-row').first()).toBeVisible();
    },
  },
  {
    name: 'the Users list',
    open: async (page) => {
      await page.goto('/admin/users');
      await expect(page.locator('tbody tr').first()).toBeVisible();
    },
  },
  {
    name: 'your own account’s page',
    open: async (page) => {
      await page.goto('/admin/users/admin');
      await expect(page.locator('app-account-activity .acts, app-account-activity .pempty')).toBeVisible();
    },
  },
  {
    name: 'the New user dialog',
    open: async (page) => {
      await page.goto('/admin/users');
      await page.getByRole('button', { name: 'New user' }).first().click();
      await expect(page.getByRole('dialog', { name: 'New user' })).toBeVisible();
    },
  },
  {
    name: 'the Templates list',
    open: async (page) => {
      await page.goto('/admin/templates');
      await expect(page.locator('tbody tr.rrow').first()).toBeVisible();
    },
  },
  {
    name: 'a template’s fields, one field’s settings open',
    open: async (page) => {
      await page.goto('/admin/templates/5eed0000-0000-7000-8000-000000000001');
      await page.locator('[data-id="f:licenseCount"] .frow__btn').click();
      await expect(page.locator('#fp-title')).toHaveText('License count');
    },
  },
  {
    name: 'a template’s preview',
    open: async (page) => {
      await page.goto('/admin/templates/5eed0000-0000-7000-8000-000000000001?view=preview');
      await expect(page.locator('app-template-preview app-edit-section').first()).toBeVisible();
    },
  },
  {
    name: 'a template’s records',
    open: async (page) => {
      await page.goto('/admin/templates/5eed0000-0000-7000-8000-000000000001?view=records');
      await expect(page.locator('app-template-records [role="status"]')).toBeVisible();
    },
  },
  {
    name: 'the Lookups page, link types',
    open: async (page) => {
      await page.goto('/admin/lookups/link-types');
      await expect(page.locator('app-link-reads').first()).toBeVisible();
    },
  },
  {
    name: 'the Settings page',
    open: async (page) => {
      await page.goto('/admin/settings');
      await expect(page.locator('app-org-scenes .scene').first()).toBeVisible();
    },
  },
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
  {
    name: 'the Search page before a search',
    open: async (page) => {
      await page.goto('/search');
      await expect(page.locator('.legend')).toBeVisible();
    },
  },
  {
    name: 'the Search page with results, a filter applied',
    open: async (page) => {
      await page.goto('/search?q=payroll&kind=knowledgeEntry');
      await expect(page.locator('.hits > li').first()).toBeVisible();
    },
  },
  {
    name: 'the Search page with close spellings',
    open: async (page) => {
      await page.goto('/search?q=harbr');
      await expect(page.locator('.hits > li').first()).toBeVisible();
    },
  },
  {
    name: 'the Search page filtered to nothing',
    open: async (page) => {
      await page.goto('/search?q=payroll&kind=knowledgeEntry&class=B');
      await expect(page.locator('.tries .fchip, .tries .btn').first()).toBeVisible();
    },
  },
  {
    name: 'the Search page with no results',
    open: async (page) => {
      await page.goto('/search?q=kronos');
      await expect(page.locator('.nores')).toBeVisible();
    },
  },
  {
    name: 'the Search page sorted newest first',
    open: async (page) => {
      await page.goto('/search?q=sftp%20timeout&sort=newest');
      await expect(page.locator('.hits > li').first()).toBeVisible();
    },
  },
  {
    name: 'the top bar’s quick results',
    open: async (page) => {
      await page.goto('/systems');
      await quickSearch(page, 'harb');
      await expect(page.getByRole('listbox', { name: 'Quick results for harb' })).toBeVisible();
      await page.keyboard.press('ArrowDown');
    },
  },
  {
    name: 'the top bar’s quick results on a phone, in the modal sheet',
    open: async (page) => {
      await page.setViewportSize({ width: 390, height: 844 });
      await page.goto('/systems');
      await quickSearch(page, 'hrsql');
      await expect(page.locator('dialog.gsheet').getByRole('listbox', { name: 'Quick results for hrsql' })).toBeVisible();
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
  await signIn(page, '/systems');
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
  for (let i = 0; i < 6; i++) {
    await page.keyboard.press('Tab');
    names.push((await page.evaluate(() => document.activeElement?.getAttribute('aria-label') ?? document.activeElement?.textContent ?? '')).replace(/\s+/g, ' ').trim());
  }

  // Harbor HR's certificate has a reminder open, and the plate's tag leads to it first; then the record's two views.
  expect(names[0]).toMatch(/^Reminder open, cert · \d+ d$/);
  expect(names[1]).toBe('Record');
  expect(names[2]).toMatch(/^History( [\d,]+)?$/);
  expect(names[3]).toBe('Overview');
  expect(names[4]).toBe('Environments 5');
});

test('focus stays visible in forced-colors mode', async ({ page }) => {
  await page.emulateMedia({ forcedColors: 'active' });
  await signIn(page, '/systems');
  await page.getByLabel('Name or alias').focus();
  await page.keyboard.press('Tab');

  const outline = await page.evaluate(() => getComputedStyle(document.activeElement as Element).outlineStyle);
  expect(outline).not.toBe('none');
});
