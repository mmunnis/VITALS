import { mkdirSync } from 'node:fs';
import { type Page, expect, test } from '@playwright/test';
import { addDevelopedVersion2, chooseTheme, openEdit, openHarbor, openPayrollFeed, signIn } from './support';

/**
 * Pictures of every 2a and 2b screen, wide and on a phone, light and dark, in e2e-screenshots/, to put beside the
 * approved samples in docs/design-samples/sub-project-2a/ and sub-project-2b/. Nothing is compared automatically.
 */
const folder = 'e2e-screenshots';

const screens: { name: string; open: (page: Page) => Promise<void> }[] = [
  {
    name: 'systems-list',
    open: async (page) => {
      await page.goto('/systems');
      await expect(page.locator('tr.rrow').first()).toBeVisible();
    },
  },
  { name: 'system-page', open: openHarbor },
  { name: 'component-page', open: openPayrollFeed },
  {
    name: 'knowledge-list',
    open: async (page) => {
      await page.goto('/knowledge');
      await expect(page.locator('tr.krow').first()).toBeVisible();
    },
  },
  { name: 'edit-page', open: (page) => openEdit(page, 'Harbor HR') },
  {
    name: 'create-dialog',
    open: async (page) => {
      await page.goto('/systems');
      await page.getByRole('button', { name: 'New system' }).click();
      await expect(page.getByRole('dialog', { name: 'New system' }).locator('.tplcard').first()).toBeVisible();
    },
  },
  {
    name: 'template-update',
    open: async (page) => {
      await addDevelopedVersion2(page);
      await page.goto('/systems');
      await page.getByRole('link', { name: 'Permit Portal', exact: true }).click();
      await page.getByRole('link', { name: 'Review template update' }).click();
      await expect(page.getByRole('heading', { level: 1, name: 'Review template update' })).toBeVisible();
    },
  },
  {
    name: 'archive-confirmation',
    open: async (page) => {
      await openHarbor(page);
      await page.getByRole('button', { name: 'Archive system' }).click();
      await expect(page.getByRole('dialog', { name: 'Archive Harbor HR?' })).toBeVisible();
    },
  },
];

const sizes = [
  { width: 1440, height: 900 },
  { width: 390, height: 844 },
];

test.beforeAll(() => mkdirSync(folder, { recursive: true }));

for (const size of sizes) {
  for (const theme of ['Light', 'Dark'] as const) {
    test(`screenshots at ${size.width}×${size.height}, ${theme}`, async ({ page }) => {
      await page.setViewportSize(size);
      await signIn(page);
      await chooseTheme(page, theme);
      for (const screen of screens) {
        await screen.open(page);
        await page.waitForLoadState('networkidle');
        await page.screenshot({ path: `${folder}/${screen.name}-${size.width}-${theme.toLowerCase()}.png`, fullPage: true });
      }
    });
  }
}
