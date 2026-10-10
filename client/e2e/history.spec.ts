import { readFileSync } from 'node:fs';
import { type Browser, type Page, expect, test } from '@playwright/test';
import { api, chooseTheme, expectAccessible, openEdit, signIn } from './support';

/** Signs in on a browser of its own. */
async function signInAs(browser: Browser, userName: string, password: string): Promise<Page> {
  const page = await (await browser.newContext()).newPage();
  await page.goto('/sign-in');
  await page.getByLabel('User name').fill(userName);
  await page.getByLabel('Password', { exact: true }).fill(password);
  await page.getByRole('button', { name: 'Sign in' }).click();
  await expect(page.locator('#gq')).toBeVisible();
  return page;
}

/** A new account with one role, made by the signed-in Administrator: its password, which VITALS made. */
async function account(page: Page, userName: string, displayName: string, role: string): Promise<string> {
  const created = await api(page, 'POST', '/users', { userName, displayName, email: null, roles: [role] });
  expect(created.status).toBe(201);
  return (created.json as { password: string }).password;
}

/** Saves a new short description on a system's edit page. */
async function describe(page: Page, name: string, text: string): Promise<void> {
  await openEdit(page, name);
  await page.getByRole('textbox', { name: 'Short description' }).fill(text);
  await page.getByRole('button', { name: 'Save changes' }).click();
  await expect(page.getByRole('heading', { level: 1, name })).toBeVisible();
}

test('history: an Editor changes a record, and a Reader sees the change with the words marked', async ({ page, browser }) => {
  await signIn(page);
  const editorPassword = await account(page, 'hist-editor', 'Hana Editor', 'Editor');
  const readerPassword = await account(page, 'hist-reader', 'Ravi Reader', 'Reader');

  // 1. The Editor describes Riverton ERP twice: the second save changes a word.
  const editor = await signInAs(browser, 'hist-editor', editorPassword);
  await describe(editor, 'Riverton ERP', 'Finance and purchasing for every county department.');
  await describe(editor, 'Riverton ERP', 'Finance and procurement for every county department.');

  // 2. The Reader opens its History: the newest save is the Editor's, open, with the words marked.
  const reader = await signInAs(browser, 'hist-reader', readerPassword);
  await reader.goto('/systems');
  await reader.getByRole('link', { name: 'Riverton ERP', exact: true }).click();
  await reader.getByRole('navigation', { name: 'Views of Riverton ERP' }).getByRole('link', { name: /History/ }).click();
  await expect(reader).toHaveURL(/\/systems\/[^/]+\/history$/);
  await expect(reader).toHaveTitle('History · Riverton ERP · VITALS');
  const newest = reader.locator('app-save-entry').first();
  await expect(newest.locator('.hent__sum')).toHaveText('Changed Description');
  await expect(newest.locator('.hent__who')).toContainText('Hana Editor');
  await expect(newest.locator('.hent__sum')).toHaveAttribute('aria-expanded', 'true');
  await expect(newest.locator('td[data-label="Before"] del')).toHaveText('purchasing');
  await expect(newest.locator('td[data-label="After"] ins')).toHaveText('procurement');
  await expect(reader.locator('.krow').first()).toContainText('This system');

  // 3. Filtered to the Editor, kept in the address.
  await reader.getByLabel('Who').selectOption('hist-editor');
  await expect(reader).toHaveURL(/person=hist-editor/);
  await expect(reader.locator('.tlog__pos')).toHaveText('2 saves match');
  await expect(reader.locator('.tlog__chips')).toContainText('Who: Hana Editor');

  // 4. Accessible in light and dark.
  for (const theme of ['Light', 'Dark'] as const) {
    await chooseTheme(reader, theme);
    await expectAccessible(reader);
  }

  await chooseTheme(reader, 'System');
});

test('history: an Administrator filters the Audit log to sign-in activity and downloads it as CSV', async ({ page }) => {
  await signIn(page);

  // 1. From the overview's Audit log row to the log, then the Sign-in area: the address keeps it.
  await page.goto('/admin');
  await page.getByRole('link', { name: 'Audit log', exact: true }).click();
  await expect(page.getByRole('heading', { level: 1, name: 'Audit log' })).toBeVisible();
  await page.locator('#al-area').selectOption('signIn');
  await expect(page).toHaveURL(/\/admin\/audit\?area=signIn$/);
  const newest = page.locator('app-save-entry').first();
  await expect(newest.locator('.hent__sum')).toHaveText(/^\s*Signed (in with a password|out)\s*$/);
  await expect(newest.locator('.facts')).toContainText('IP address');

  // 2. Download CSV: the whole file, saved under its day's name, then logged as an Export.
  const downloading = page.waitForEvent('download');
  await page.getByRole('button', { name: 'Download CSV' }).click();
  const download = await downloading;
  expect(download.suggestedFilename()).toMatch(/^vitals-audit-\d{4}-\d{2}-\d{2}\.csv$/);
  const csv = readFileSync((await download.path())!, 'utf8').replace(/^﻿/, '').split('\r\n');
  expect(csv[0]).toBe('When,Who,Area,Action,What,Field,Old,New');
  expect(csv.slice(1).filter(Boolean).every((row) => row.split(',')[2] === 'Sign-in')).toBe(true);
  await expect(page.locator('.dl')).toContainText(`Downloaded ${download.suggestedFilename()}`);
  await page.locator('#al-area').selectOption('exports');
  await expect(page.locator('app-save-entry').first().locator('.hent__sum')).toHaveText('Downloaded the audit log as CSV');

  // 3. Accessible in light and dark, with a sign-in open.
  await page.locator('#al-area').selectOption('signIn');
  for (const theme of ['Light', 'Dark'] as const) {
    await chooseTheme(page, theme);
    await expectAccessible(page);
  }

  await chooseTheme(page, 'System');
});
