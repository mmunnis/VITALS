import { readFileSync } from 'node:fs';
import { inflateRawSync } from 'node:zlib';
import { type Locator, type Page, expect, test } from '@playwright/test';
import { SAMPLE_SECRET, chooseTheme, expectAccessible, signIn } from './support';

/** A .zip's entries by name, read from its central directory (stored or deflated, as .NET writes them). */
function unzip(zip: Buffer): Map<string, Buffer> {
  const end = zip.lastIndexOf(Buffer.from([0x50, 0x4b, 0x05, 0x06]));
  const count = zip.readUInt16LE(end + 10);
  let at = zip.readUInt32LE(end + 16);
  const entries = new Map<string, Buffer>();
  for (let i = 0; i < count; i++) {
    const method = zip.readUInt16LE(at + 10);
    const size = zip.readUInt32LE(at + 20);
    const nameLength = zip.readUInt16LE(at + 28);
    const skip = nameLength + zip.readUInt16LE(at + 30) + zip.readUInt16LE(at + 32);
    const name = zip.toString('utf8', at + 46, at + 46 + nameLength);
    const local = zip.readUInt32LE(at + 42);
    const start = local + 30 + zip.readUInt16LE(local + 26) + zip.readUInt16LE(local + 28);
    const data = zip.subarray(start, start + size);
    entries.set(name, method === 8 ? inflateRawSync(data) : data);
    at += 46 + skip;
  }

  return entries;
}

/** A new Reader account, made by the signed-in Administrator through the API, as the admin area will. */
async function newReader(page: Page): Promise<{ userName: string; password: string }> {
  const reader = { userName: `reader-${Date.now()}`, password: 'Reader-Password-1' };
  const status = await page.evaluate(async ({ userName, password }) => {
    const xsrf = decodeURIComponent(document.cookie.split('; ').find((c) => c.startsWith('XSRF-TOKEN='))?.split('=')[1] ?? '');
    const response = await fetch('/api/v1/users', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json', 'X-XSRF-TOKEN': xsrf },
      body: JSON.stringify({ userName, displayName: 'Rita Reader', password, roles: ['Reader'] }),
    });
    return response.status;
  }, reader);
  expect(status).toBe(201);
  return reader;
}

/** Signs in with another account than the development administrator. */
async function signInAs(page: Page, account: { userName: string; password: string }): Promise<void> {
  await page.context().clearCookies();
  await page.goto('/sign-in?returnUrl=%2Fsystems');
  await page.getByLabel('User name').fill(account.userName);
  await page.getByLabel('Password', { exact: true }).fill(account.password);
  await page.getByRole('button', { name: 'Sign in' }).click();
  await expect(page).toHaveURL(/\/systems/);
}

/** Ticks systems on the Systems list by name. */
async function tick(page: Page, ...names: string[]): Promise<void> {
  for (const name of names) {
    await page.getByRole('checkbox', { name: `Select ${name}` }).check();
  }
}

/** Starts the bulk export in the open dialog and waits until its file is ready. */
async function startAndWait(dialog: Locator): Promise<void> {
  await dialog.getByRole('button', { name: /^Start/ }).click();
  await expect(dialog.getByRole('heading', { name: /^vitals-export-\d{4}-\d{2}-\d{2}\.zip is ready/ })).toBeVisible({ timeout: 60_000 });
}

test('bulk export: a Reader ticks two systems and downloads them as one .zip', async ({ page }) => {
  await signIn(page, '/systems');
  const reader = await newReader(page);
  await signInAs(page, reader);
  await expect(page.getByRole('button', { name: /^Bulk export/ })).toHaveCount(0);

  await tick(page, 'Harbor HR', 'SQLCLUS01');
  const bar = page.getByRole('region', { name: 'Selected systems' });
  await expect(bar).toContainText('2 systems selected');
  await bar.getByRole('button', { name: 'Export 2 systems' }).click();
  const dialog = page.getByRole('dialog', { name: 'Export 2 systems' });
  await expect(dialog.locator('.chosen__name')).toHaveText(['Harbor HR', 'SQLCLUS01']);
  await expect(dialog.getByRole('radio', { name: /HTML/ })).toBeFocused();
  await dialog.getByRole('radio', { name: /Markdown/ }).check();
  await expect(dialog.locator('.xline').first()).toContainText('Harbor-HR.md and SQLCLUS01.md');

  await startAndWait(dialog);
  await expect(page.getByRole('button', { name: /^Your bulk export/ })).toContainText('Ready');
  await expect(dialog.locator('.zip li')).toHaveText([/md\s*2 system files\s*Markdown/, /json\s*vitals-export\.json/, /txt\s*README\.txt/]);
  await expect(dialog.getByRole('heading', { name: /is ready/ })).toBeFocused();

  const [download] = await Promise.all([page.waitForEvent('download'), dialog.getByRole('button', { name: 'Download .zip' }).click()]);
  expect(download.suggestedFilename()).toMatch(/^vitals-export-\d{4}-\d{2}-\d{2}\.zip$/);
  const entries = unzip(readFileSync((await download.path())!));
  expect([...entries.keys()]).toEqual(['Harbor-HR.md', 'SQLCLUS01.md', 'vitals-export.json', 'README.txt']);
  const readme = entries.get('README.txt')!.toString('utf8');
  expect(readme).toContain('by Rita Reader.');
  expect(readme).toContain('The systems chosen (2)\n- Harbor HR: Harbor-HR.md\n- SQLCLUS01: SQLCLUS01.md\n');
  const envelopes = JSON.parse(entries.get('vitals-export.json')!.toString('utf8')) as { record: { name: string }; options: { includeSensitive: boolean } }[];
  expect(envelopes.map((e) => e.record.name)).toEqual(['Harbor HR', 'SQLCLUS01']);
  expect(envelopes.every((e) => !e.options.includeSensitive)).toBe(true);
  for (const [name, content] of entries) {
    expect(content.toString('utf8'), name).not.toContain(SAMPLE_SECRET);
  }

  await expect(dialog).toBeHidden();
  await expect(page.locator('.toast').filter({ hasText: `Downloaded ${download.suggestedFilename()}. The file is removed from the server.` })).toBeVisible();
  await expect(page.getByRole('button', { name: /^Your bulk export/ })).toHaveCount(0);
});

test('bulk export: an Administrator exports every system, the archived ones too', async ({ page }) => {
  await signIn(page, '/systems');
  await page.getByRole('button', { name: /^Bulk export/ }).click();
  const dialog = page.getByRole('dialog', { name: 'Export all systems' });
  await expect(dialog.getByRole('radio', { name: /HTML/ })).toBeFocused();
  await expect(dialog.locator('#bk-arch-d')).toContainText('PeopleTrack');
  await dialog.getByRole('radio', { name: /JSON/ }).check();
  await dialog.getByRole('switch', { name: 'Archived systems' }).click();

  await startAndWait(dialog);
  const [download] = await Promise.all([page.waitForEvent('download'), dialog.getByRole('button', { name: 'Download .zip' }).click()]);
  const entries = unzip(readFileSync((await download.path())!));
  expect([...entries.keys()]).toEqual(expect.arrayContaining(['Harbor-HR.json', 'SQLCLUS01.json', 'PeopleTrack.json', 'vitals-export.json', 'README.txt']));
  expect([...entries.keys()].every((name) => !name.includes('/'))).toBe(true);
  expect(entries.get('README.txt')!.toString('utf8')).toContain('one for every system, archived ones too');
  await expect(dialog).toBeHidden();
});

for (const theme of ['Light', 'Dark'] as const) {
  test(`the selection bar and the bulk export dialog meet WCAG 2.2 A and AA in ${theme}`, async ({ page }) => {
    // axe reads colours as they are drawn: with motion reduced, the tally bar and the dialog appear without fading in.
    await page.emulateMedia({ reducedMotion: 'reduce' });
    await signIn(page, '/systems');
    await chooseTheme(page, theme);
    await tick(page, 'Harbor HR', 'Keystone Access');
    await expect(page.getByRole('region', { name: 'Selected systems' })).toBeVisible();
    await expectAccessible(page);

    await page.getByRole('button', { name: 'Export 2 systems' }).click();
    const dialog = page.getByRole('dialog', { name: 'Export 2 systems' });
    await expect(dialog.getByRole('radio', { name: /HTML/ })).toBeFocused();
    await expectAccessible(page);

    await dialog.getByRole('radio', { name: /JSON/ }).check();
    await startAndWait(dialog);
    await expectAccessible(page);

    // Downloaded, so the next tests' Systems list has no finished file waiting.
    const [download] = await Promise.all([page.waitForEvent('download'), dialog.getByRole('button', { name: 'Download .zip' }).click()]);
    expect(download.suggestedFilename()).toMatch(/\.zip$/);
    await expect(dialog).toBeHidden();
  });
}
