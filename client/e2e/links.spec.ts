import { type Page, expect, test } from '@playwright/test';
import { chooseTheme, expectAccessible, openCluster, openHarbor, openSystem, plateCell, signIn, words } from './support';

/**
 * The 2c flows of links and database platforms (sub-project 2 spec 3, "2c", and 3a): a link added by a host-name
 * match, shown on both records and removed again, and SQLCLUS01's page with its database and the systems that need it.
 */
test('links: find SQLCLUS01 by a server’s DNS alias, link Permit Portal to it, see it on both records, and remove it', async ({ page }) => {
  await signIn(page);
  await openSystem(page, 'Permit Portal');

  // 1. Add link: the picker finds the cluster by hrsql-p02, a DNS alias of one of its servers.
  await page.locator('#sec-panel-links').getByRole('button', { name: 'Add link' }).click();
  const dialog = page.getByRole('dialog', { name: 'Add link' });
  await expect(dialog.getByRole('combobox')).toBeFocused();
  await dialog.getByRole('combobox').fill('hrsql-p02');
  const option = dialog.getByRole('option', { name: /^hrsql-p02\.corp\.riverton\.example, DNS alias of sqlclus01-n1, a server in SQLCLUS01/ });
  await expect(option).toBeVisible();
  await dialog.getByRole('combobox').press('ArrowDown');
  await dialog.getByRole('combobox').press('Enter');
  await expect(dialog.locator('.target__name')).toHaveText('SQLCLUS01');
  await expect(dialog.locator('.target__via')).toContainText('Found by hrsql-p02.corp.riverton.example, a DNS alias of sqlclus01-n1 in SQLCLUS01.');
  await expect(dialog.locator('.ways li').nth(1)).toHaveText(words('On SQLCLUS01 Required by A Permit Portal'));
  await dialog.getByLabel('Note').fill('Permits and inspections live on the cluster.');
  await dialog.getByRole('button', { name: 'Add link' }).click();
  await expect(dialog).toBeHidden();

  // 2. It shows on Permit Portal…
  const links = page.locator('#sec-panel-links .rel > li');
  await expect(links.filter({ hasText: 'SQLCLUS01' })).toHaveText(words('Depends on A SQLCLUS01 Permits and inspections live on the cluster.'));

  // 3. …and on SQLCLUS01, as "Required by", with its systems on call.
  await page.locator('#sec-panel-links').getByRole('link', { name: 'SQLCLUS01' }).click();
  await expect(page.getByRole('heading', { level: 1, name: 'SQLCLUS01' })).toBeVisible();
  const back = page.locator('#sec-panel-links .rel > li').filter({ hasText: 'Permit Portal' });
  await expect(back).toHaveText(words('Required by A Permit Portal Permits and inspections live on the cluster.'));

  // 4. Remove it from this side; both records stop showing it.
  await back.getByRole('button', { name: 'Remove link: required by Permit Portal' }).click();
  const remove = page.getByRole('dialog', { name: 'Remove this link?' });
  await expect(remove.locator('.ways li').first()).toHaveText(words('On SQLCLUS01 Required by A Permit Portal'));
  await remove.getByRole('button', { name: 'Remove link' }).click();
  await expect(remove).toBeHidden();
  await expect(page.locator('#sec-panel-links .rel > li').filter({ hasText: 'Permit Portal' })).toHaveCount(0);
  await expect(page.locator('#h-panel-links')).toBeFocused();
});

test('databases: SQLCLUS01 shows its database, who needs it and where to connect, and the Payroll database shows how to restore it', async ({ page }) => {
  await signIn(page);
  await page.goto('/systems');
  await page.getByLabel('Type').selectOption('Infrastructure');
  await expect(page.locator('tr.rrow')).toHaveCount(1);
  await page.getByRole('link', { name: 'SQLCLUS01', exact: true }).click();

  await expect(plateCell(page, 'Generic host name')).toContainText('sqlclus01.corp.riverton.example');
  await expect(plateCell(page, 'Databases')).toHaveText(words('Databases 1 database Required by 1 system'));
  const database = page.locator('.dbs > li').filter({ hasText: 'Payroll database' });
  await expect(database).toContainText('HarborPayroll');
  await expect(database.locator('.db__req')).toContainText('Harbor HR');
  await expect(database.locator('.db__req')).toContainText(words('Payroll export feed · Harbor HR'));
  await expect(page.locator('#sec-environments')).toContainText('hrsql-p02.corp.riverton.example');
  await expect(page.locator('.oncall__sec').filter({ hasText: 'Connect to' })).toContainText('sqlclus01.corp.riverton.example');
  await expect(page.locator('.oncall__sec').filter({ hasText: 'Systems that need it' })).toContainText(words('Harbor HR through the Payroll database'));

  await database.getByRole('link', { name: 'Payroll database' }).click();
  await expect(page.getByRole('heading', { level: 1, name: 'Payroll database' })).toBeVisible();
  await expect(plateCell(page, 'Database name')).toHaveText(words('Database name HarborPayroll Instance MSSQLSERVER, port 1433'));
  await expect(page.locator('.oncall__sec').filter({ hasText: 'Required by' })).toContainText(words('Harbor HR and its Payroll export feed'));
  await expect(page.locator('.oncall__sec').filter({ has: page.locator('.label', { hasText: /^Restore$/ }) })).toHaveText(words('Restore Restore procedure · 5 steps.'));
});

/** The 2c screens of links and database platforms, and the states that add something to look at. */
const screens: { name: string; open: (page: Page) => Promise<void> }[] = [
  { name: 'a database server’s page', open: openCluster },
  {
    name: 'a database’s page',
    open: async (page) => {
      await openCluster(page);
      await page.locator('.dbs').getByRole('link', { name: 'Payroll database' }).click();
      await expect(page.getByRole('heading', { level: 1, name: 'Payroll database' })).toBeVisible();
    },
  },
  {
    name: 'a database server’s edit page',
    open: async (page) => {
      await openCluster(page);
      await page.getByRole('link', { name: 'Edit', exact: true }).click();
      await expect(page.locator('.hosts').first()).toBeVisible();
    },
  },
  {
    name: 'the Add link dialog with results',
    open: async (page) => {
      await openHarbor(page);
      await page.locator('#sec-panel-links').getByRole('button', { name: 'Add link' }).click();
      await page.getByRole('dialog', { name: 'Add link' }).getByRole('combobox').fill('payroll');
      await expect(page.getByRole('option').first()).toBeVisible();
    },
  },
  {
    name: 'the Remove link dialog',
    open: async (page) => {
      await openHarbor(page);
      await page.getByRole('button', { name: 'Remove link: depends on Riverton ERP' }).click();
      await expect(page.getByRole('dialog', { name: 'Remove this link?' })).toBeVisible();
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
