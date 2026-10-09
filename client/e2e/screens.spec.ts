import { mkdirSync } from 'node:fs';
import { type Page, expect, test } from '@playwright/test';
import { addDevelopedVersion2, chooseTheme, openCluster, openEdit, openHarbor, openPayrollFeed, quickSearch, signIn } from './support';

/**
 * Pictures of every 2a, 2b, 2c, 3a, 4, 5a, 5b and 6a screen, wide and on a phone, light and dark, in e2e-screenshots/, to
 * put beside the approved samples in docs/design-samples/sub-project-2a/, sub-project-2b/, sub-project-2c/,
 * sub-project-3/, sub-project-4/, sub-project-5/ and admin-6a/. Nothing is compared automatically.
 */
const folder = 'e2e-screenshots';

const screens: { name: string; open: (page: Page) => Promise<void> }[] = [
  {
    name: 'dashboard',
    open: async (page) => {
      await page.goto('/dashboard');
      await expect(page.locator('section.panel tbody tr').first()).toBeVisible();
    },
  },
  {
    name: 'systems-list',
    open: async (page) => {
      await page.goto('/systems');
      await expect(page.locator('tr.rrow').first()).toBeVisible();
    },
  },
  { name: 'system-page', open: openHarbor },
  {
    name: 'reminder-settings',
    open: async (page) => {
      await page.goto('/settings/reminders');
      await expect(page.locator('app-reminder-status h2')).toBeVisible();
    },
  },
  {
    name: 'reminder-email',
    open: async (page) => {
      await page.goto('/admin/reminders/preview');
      await expect(page.locator('.mailwin__hdr dd')).toBeVisible();
    },
  },
  {
    name: 'reminders-log',
    open: async (page) => {
      await page.goto('/admin/reminders/log');
      await expect(page.locator('.reg__status [role="status"]')).toContainText('last 7 days');
    },
  },
  {
    name: 'admin-overview',
    open: async (page) => {
      await page.goto('/admin');
      await expect(page.locator('app-overview-row').first()).toBeVisible();
    },
  },
  {
    name: 'users',
    open: async (page) => {
      await page.goto('/admin/users');
      await expect(page.locator('tbody tr').first()).toBeVisible();
    },
  },
  {
    name: 'account-page',
    open: async (page) => {
      await page.goto('/admin/users/admin');
      await expect(page.locator('app-account-activity .acts, app-account-activity .pempty')).toBeVisible();
    },
  },
  {
    name: 'lookups',
    open: async (page) => {
      await page.goto('/admin/lookups/system-classes');
      await expect(page.locator('tbody tr').first()).toBeVisible();
    },
  },
  {
    name: 'settings',
    open: async (page) => {
      await page.goto('/admin/settings');
      await expect(page.locator('app-org-scenes .scene').first()).toBeVisible();
    },
  },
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
  { name: 'database-server', open: openCluster },
  {
    name: 'database',
    open: async (page) => {
      await openCluster(page);
      await page.locator('.dbs').getByRole('link', { name: 'Payroll database' }).click();
      await expect(page.getByRole('heading', { level: 1, name: 'Payroll database' })).toBeVisible();
    },
  },
  {
    name: 'database-server-edit',
    open: async (page) => {
      await openCluster(page);
      await page.getByRole('link', { name: 'Edit', exact: true }).click();
      await expect(page.locator('.hosts').first()).toBeVisible();
    },
  },
  {
    name: 'knowledge-drawer',
    open: async (page) => {
      await openHarbor(page);
      await page.locator('.toolbar').getByRole('button', { name: 'Add knowledge entry' }).click();
      await expect(page.locator('dialog.drawer .ProseMirror')).toHaveCount(3);
    },
  },
  {
    name: 'attachments-refused',
    open: async (page) => {
      await openHarbor(page);
      await page.locator('#sec-panel-attachments .bay input[type=file]').setInputFiles([
        { name: 'harbor-network.svg', mimeType: 'image/svg+xml', buffer: Buffer.from('<svg/>') },
        { name: 'payroll-run-recording.mov', mimeType: 'video/quicktime', buffer: Buffer.from('x') },
      ]);
      await expect(page.locator('.intake .up')).toHaveCount(2);
      await page.locator('#sec-panel-attachments').scrollIntoViewIfNeeded();
    },
  },
  {
    name: 'insert-image',
    open: async (page) => {
      await openHarbor(page);
      await page.getByRole('link', { name: 'Edit', exact: true }).click();
      await page.getByRole('button', { name: 'Insert image' }).first().click();
      await expect(page.getByRole('dialog', { name: 'Insert image' }).locator('.thumb').first()).toBeVisible();
    },
  },
  {
    name: 'add-link',
    open: async (page) => {
      await openHarbor(page);
      await page.locator('#sec-panel-links').getByRole('button', { name: 'Add link' }).click();
      await page.getByRole('dialog', { name: 'Add link' }).getByRole('combobox').fill('hrsql');
      await expect(page.getByRole('option').first()).toBeVisible();
    },
  },
  {
    name: 'export-dialog',
    open: async (page) => {
      await openHarbor(page);
      await page.locator('.toolbar').getByRole('button', { name: 'Export' }).click();
      await page.getByRole('dialog', { name: 'Export Harbor HR' }).getByRole('switch', { name: 'Sensitive fields' }).click();
      await expect(page.locator('.notice--sens')).toBeVisible();
    },
  },
  {
    name: 'quick-results',
    open: async (page) => {
      await page.goto('/systems');
      await quickSearch(page, 'harb');
      await expect(page.getByRole('listbox', { name: 'Quick results for harb' })).toBeVisible();
    },
  },
  {
    name: 'quick-results-host',
    open: async (page) => {
      await page.goto('/systems');
      await quickSearch(page, 'hrsql');
      await expect(page.getByRole('listbox', { name: 'Quick results for hrsql' })).toBeVisible();
    },
  },
  {
    name: 'templates-list',
    open: async (page) => {
      await page.goto('/admin/templates');
      await expect(page.locator('tbody tr.rrow').first()).toBeVisible();
    },
  },
  {
    name: 'template-editor',
    open: async (page) => {
      await page.goto('/admin/templates/5eed0000-0000-7000-8000-000000000001');
      await page.locator('[data-id="f:licenseCount"] .frow__btn').click();
      await expect(page.locator('#fp-title')).toHaveText('License count');
    },
  },
  {
    name: 'template-preview',
    open: async (page) => {
      await page.goto('/admin/templates/5eed0000-0000-7000-8000-000000000001?view=preview');
      await expect(page.locator('app-template-preview app-edit-section').first()).toBeVisible();
    },
  },
  {
    name: 'template-records',
    open: async (page) => {
      await page.goto('/admin/templates/5eed0000-0000-7000-8000-000000000001?view=records');
      await expect(page.locator('app-template-records [role="status"]')).toBeVisible();
    },
  },
  {
    name: 'search-empty',
    open: async (page) => {
      await page.goto('/search');
      await expect(page.locator('.legend')).toBeVisible();
    },
  },
  {
    name: 'search-page',
    open: async (page) => {
      await page.goto('/search?q=payroll');
      await expect(page.locator('.hits > li').first()).toBeVisible();
    },
  },
  {
    name: 'search-host',
    open: async (page) => {
      await page.goto('/search?q=hrsql-p01');
      await expect(page.locator('.hits > li').first()).toBeVisible();
    },
  },
  {
    name: 'search-no-results',
    open: async (page) => {
      await page.goto('/search?q=peopletrack');
      await expect(page.locator('.nores')).toBeVisible();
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
