import { mkdirSync } from 'node:fs';
import { type Page, expect, test } from '@playwright/test';
import { chooseTheme, openHarbor, openPayrollFeed, signIn } from './support';

/**
 * Pictures of every 2a screen, wide and on a phone, light and dark, in e2e-screenshots/, to put beside the approved
 * samples in docs/design-samples/sub-project-2a/ (sub-project 2 spec 7: the product owner sees them before the pull
 * request). Nothing is compared automatically.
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
