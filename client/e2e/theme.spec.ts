import { readFileSync } from 'node:fs';
import { crc32, deflateSync } from 'node:zlib';
import { type Page, expect, test } from '@playwright/test';
import { chooseTheme, expectAccessible, openHarbor, signIn } from './support';

/** A small PNG logo (a navy block and two bars), made here with Node's zlib. */
function logo(): Buffer {
  const [width, height] = [48, 16];
  const rows = Buffer.alloc((width * 3 + 1) * height);
  for (let y = 0; y < height; y++) {
    for (let x = 0; x < width; x++) {
      const navy = x < 16 || ((y === 5 || y === 6 || y === 9 || y === 10) && x >= 20);
      rows.set(navy ? [0x17, 0x40, 0x6e] : [255, 255, 255], y * (width * 3 + 1) + 1 + x * 3);
    }
  }

  const chunk = (type: string, data: Buffer) => {
    const length = Buffer.alloc(4);
    length.writeUInt32BE(data.length);
    const crc = Buffer.alloc(4);
    crc.writeUInt32BE(crc32(Buffer.concat([Buffer.from(type, 'latin1'), data])));
    return Buffer.concat([length, Buffer.from(type, 'latin1'), data, crc]);
  };
  const header = Buffer.alloc(13);
  header.writeUInt32BE(width, 0);
  header.writeUInt32BE(height, 4);
  header.set([8, 2, 0, 0, 0], 8);
  return Buffer.concat([Buffer.from([0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a]), chunk('IHDR', header), chunk('IDAT', deflateSync(rows)), chunk('IEND', Buffer.alloc(0))]);
}

/** Opens the Export theme page from the account menu on the Administrator's name. */
async function openThemePage(page: Page) {
  await page.getByRole('button', { name: 'Administrator, Administrator, account menu' }).click();
  await page.getByRole('menuitem', { name: 'Export theme' }).click();
  await expect(page.getByRole('heading', { level: 1, name: 'Export theme' })).toBeVisible();
  await expect(page.getByLabel('Organization name')).toBeVisible();
}

/**
 * The default theme back, through the API, after each test, even one that failed half way: the specs share one
 * database, and a theme left behind would change the exports of the specs that follow.
 */
test.afterEach(async ({ page }) => {
  if (!page.url().startsWith('http')) {
    return;
  }

  const status = await page.evaluate(async () => {
    const read = await fetch('/api/v1/settings/export-theme');
    if (!read.ok) {
      return read.status;
    }

    const { version } = (await read.json()) as { version: number };
    const xsrf = decodeURIComponent(document.cookie.split('; ').find((c) => c.startsWith('XSRF-TOKEN='))?.split('=')[1] ?? '');
    const response = await fetch('/api/v1/settings/export-theme', {
      method: 'PUT',
      headers: { 'Content-Type': 'application/json', 'X-XSRF-TOKEN': xsrf },
      body: JSON.stringify({ organizationName: null, logoId: null, accent: '#111B27', headingFont: 'Barlow Condensed', bodyFont: 'Public Sans', footerLine: null, paper: 'letter', expectedVersion: version }),
    });
    return response.status;
  });
  // 401: the test never signed in, so it changed nothing.
  expect([200, 401]).toContain(status);
});

test('export theme: an Administrator changes it, and the next export is made in it', async ({ page }) => {
  await signIn(page);
  await openThemePage(page);

  await page.getByLabel('Organization name').fill('Riverton County IT');
  await page.locator('input[type="file"]').setInputFiles({ name: 'riverton-logo.png', mimeType: 'image/png', buffer: logo() });
  await expect(page.locator('.logo__name')).toHaveText('riverton-logo.png · PNG · 1 KB');
  await page.getByRole('button', { name: 'Link blue' }).click();
  await expect(page.locator('.cstrip__ratio')).toHaveText(/8\.3:1\s*Passes/);
  await page.getByLabel('Footer line').fill('Riverton County IT · Internal use');
  await page.getByRole('radio', { name: /A4/ }).check();
  await expect(page.locator('.proof__live')).toHaveText('Your changes, not saved');
  await expect(page.locator('.proof .d-org__name')).toHaveText('Riverton County IT');
  await page.getByRole('button', { name: 'Save theme' }).click();
  await expect(page.getByRole('heading', { name: 'Export theme saved.' })).toBeFocused();
  await expect(page.locator('.proof__live')).toHaveText('Saved theme');

  // The export dialog says A4, and the files carry the organization, the logo, the accent and the paper.
  await openHarbor(page);
  await page.locator('.toolbar').getByRole('button', { name: 'Export' }).click();
  const dialog = page.getByRole('dialog', { name: 'Export Harbor HR' });
  await dialog.getByRole('radio', { name: /PDF/ }).check();
  await expect(dialog.locator('.xlabel__what')).toHaveText('A4 pages, with page numbers');
  const [pdf] = await Promise.all([page.waitForEvent('download'), dialog.getByRole('button', { name: 'Download PDF' }).click()]);
  const pdfText = readFileSync((await pdf.path())!).toString('latin1');
  expect(pdfText).toMatch(/\/MediaBox\s*\[0 0 595\.\d+ 841\.\d+\]/);
  await dialog.getByRole('radio', { name: /HTML/ }).check();
  const [html] = await Promise.all([page.waitForEvent('download'), dialog.getByRole('button', { name: 'Download HTML' }).click()]);
  const file = readFileSync((await html.path())!, 'utf8');
  expect(file).toContain('<span class="d-org__name">Riverton County IT</span>');
  expect(file).toContain('--d-accent: #1D4E89;');
  expect(file).toContain('size: A4;');
  expect(file).toContain(`<img src="data:image/png;base64,${logo().toString('base64')}" alt="">`);
  await page.keyboard.press('Escape');
  await expect(dialog).toBeHidden();

  // Back to the default theme from the page (the clean-up after each test makes sure of it too).
  await openThemePage(page);
  await page.getByRole('button', { name: 'Reset to default' }).click();
  await page.getByRole('button', { name: 'Save theme' }).click();
  await expect(page.getByRole('heading', { name: 'Export theme saved.' })).toBeFocused();
  await expect(page.getByText('No logo', { exact: true })).toBeVisible();
});

test('export theme: an accent white text can’t be read on is refused', async ({ page }) => {
  await signIn(page, '/settings/export-theme');
  await expect(page.getByRole('heading', { level: 1, name: 'Export theme' })).toBeVisible();

  await page.getByLabel('Accent', { exact: true }).fill('#F2A900');
  await expect(page.locator('.cstrip__txt')).toContainText('Too light for white text');
  await page.getByRole('button', { name: 'Save theme' }).click();

  await expect(page.locator('#hex-err')).toContainText('The theme wasn’t saved: white text on this accent is 2.0:1.');
  await expect(page.getByLabel('Accent', { exact: true })).toBeFocused();

  // Leaving with the change unsaved asks first, as an edit page does.
  await page.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'Knowledge' }).click();
  const leave = page.getByRole('dialog', { name: 'Leave without saving?' });
  await expect(leave).toContainText('You have 1 unsaved change to the export theme.');
  await leave.getByRole('button', { name: 'Stay' }).click();
  await expect(page.getByRole('heading', { level: 1, name: 'Export theme' })).toBeVisible();
  await page.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'Knowledge' }).click();
  await leave.getByRole('button', { name: 'Leave and discard' }).click();
  await expect(page.getByRole('heading', { level: 1, name: 'Knowledge' })).toBeVisible();
});

for (const theme of ['Light', 'Dark'] as const) {
  test(`the Export theme page and the account menu meet WCAG 2.2 A and AA in ${theme}`, async ({ page }) => {
    await signIn(page);
    await chooseTheme(page, theme);
    await openThemePage(page);
    await expectAccessible(page);

    await page.getByRole('button', { name: 'Administrator, Administrator, account menu' }).click();
    // Checked once the menu has finished opening (it fades in).
    await page.getByRole('menu').evaluate((menu) => Promise.all(menu.getAnimations().map((animation) => animation.finished)));
    await expectAccessible(page);
  });
}
