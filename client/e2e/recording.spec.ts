import { type Page, expect, test } from '@playwright/test';
import { readFileSync } from 'node:fs';
import { resolve } from 'node:path';
import { chooseTheme, expectAccessible, openHarbor, openSystem, signIn, words } from './support';

/** A real PNG: the sample data's diagram (src/Vitals.Data/Seeding/harbor-architecture.png). */
const PNG = { name: 'harbor-architecture.png', mimeType: 'image/png', buffer: readFileSync(resolve(__dirname, '..', '..', 'src', 'Vitals.Data', 'Seeding', 'harbor-architecture.png')) };

/** The 2c flows of recording what people know (sub-project 2 spec 3, "2c", and 7): knowledge entries and files. */
test('knowledge: add an entry for a component from Harbor HR’s page, find it there, and edit it', async ({ page }) => {
  await signIn(page);
  await openHarbor(page);

  // 1. Add knowledge entry: the drawer, with only title and solution required.
  await page.locator('.toolbar').getByRole('button', { name: 'Add knowledge entry' }).click();
  const drawer = page.getByRole('dialog', { name: 'Add knowledge entry' });
  await expect(drawer.getByLabel(/^Title/)).toBeFocused();
  await drawer.getByRole('button', { name: 'Add knowledge entry' }).click();
  await expect(drawer.locator('.ferror')).toHaveText(['Enter a title.', 'Enter a solution.']);

  await drawer.getByLabel(/^Title/).fill('Bank rejects the payroll file');
  await drawer.getByLabel('Component').selectOption({ label: 'Payroll export feed' });
  await drawer.getByRole('textbox', { name: 'Symptoms' }).fill('The bank answers “file format error” at 03:10.');
  await drawer.getByRole('textbox', { name: /^Solution/ }).fill('Re-run the export with the bank’s new header, then call the bank.');
  await drawer.getByLabel('Tags').fill('bank, export');
  await drawer.getByRole('button', { name: 'Add knowledge entry' }).click();
  await expect(drawer).toBeHidden();

  // 2. It is the newest entry, on the component, open, and the address names it (its number is the next one free).
  const added = page.getByText(/^Added KB-\d{4} to Payroll export feed\.$/);
  await expect(added).toBeVisible();
  const number = /KB-\d{4}/.exec((await added.textContent()) ?? '')![0];
  const anchor = number.toLowerCase();
  await expect(page).toHaveURL(new RegExp(`#${anchor}$`));
  const entry = page.locator(`#${anchor}`);
  await expect(entry.locator('.kb__title')).toHaveText(words(`${number} Bank rejects the payroll file`));
  await expect(entry.locator('.kb__meta')).toContainText('Payroll export feed');
  await expect(entry.locator('.kb__body')).toContainText('Re-run the export with the bank’s new header');
  await expect(page.locator('#sec-panel-knowledge article.kb').first()).toHaveId(anchor);

  // 3. Edit it: the drawer opens on the entry, and saves it on its own.
  await entry.getByRole('button', { name: `Edit ${number}` }).click();
  const edit = page.getByRole('dialog', { name: `Edit ${number}` });
  await expect(edit.getByLabel(/^Title/)).toHaveValue('Bank rejects the payroll file');
  await edit.getByLabel(/^Title/).fill('Bank rejects the payroll file’s header');
  await edit.getByRole('button', { name: 'Save entry' }).click();
  await expect(edit).toBeHidden();
  await expect(entry.locator('.kb__title')).toContainText('Bank rejects the payroll file’s header');

  // 4. The Knowledge list has it first.
  await page.goto('/knowledge');
  await expect(page.locator('tr.krow').first()).toContainText('Bank rejects the payroll file’s header');
});

test('uploads: an image shown in place, files refused for their type and their content, and a deleted file', async ({ page }) => {
  await signIn(page);
  await openSystem(page, 'Permit Portal');
  const panel = page.locator('#sec-panel-attachments');
  await expect(panel.locator('.bay')).toContainText('Drop files here to attach them');

  // 1. Three files at once: an image, an SVG (refused before it is sent) and a PDF that isn't one (refused by the API).
  await panel.locator('.bay input[type=file]').setInputFiles([
    PNG,
    { name: 'permit-network.svg', mimeType: 'image/svg+xml', buffer: Buffer.from('<svg xmlns="http://www.w3.org/2000/svg"/>') },
    { name: 'inspection-invoice.pdf', mimeType: 'application/pdf', buffer: Buffer.from('not a pdf') },
  ]);
  const intake = panel.locator('.intake');
  await expect(intake.locator('.intake__strip')).toHaveText(words('Adding files to Permit Portal 1 added · 2 refused Clear list'));
  await expect(intake.locator('.up').filter({ hasText: 'permit-network.svg' })).toContainText('SVG files aren’t allowed. They can run scripts in a browser.');
  await expect(intake.locator('.up').filter({ hasText: 'inspection-invoice.pdf' })).toContainText('Its content isn’t a PDF, though its name ends in .pdf.');

  // 2. The image shows in place, loaded from VITALS.
  const figure = panel.locator('.figure').filter({ hasText: 'harbor-architecture.png' });
  await expect(figure.locator('img')).toHaveJSProperty('complete', true);
  expect(await figure.locator('img').evaluate((img: HTMLImageElement) => img.naturalWidth)).toBeGreaterThan(0);
  await expect(page.getByText('Added harbor-architecture.png to Permit Portal.')).toBeVisible();

  // 3. Clear the list, and delete the image (nothing uses it).
  await intake.getByRole('button', { name: 'Clear list' }).click();
  await expect(panel.locator('.intake')).toHaveCount(0);
  await figure.getByRole('button', { name: 'Delete harbor-architecture.png' }).click();
  const confirm = page.getByRole('dialog', { name: 'Delete this file?' });
  await expect(confirm.getByRole('button', { name: 'Cancel' })).toBeFocused();
  await confirm.getByRole('button', { name: 'Delete file' }).click();
  await expect(confirm).toBeHidden();
  await expect(panel.locator('.figure')).toHaveCount(0);
  await expect(page.locator('#h-panel-attachments')).toBeFocused();
});

test('insert image: an image uploaded into rich text with its alt text, shown on the record and kept from deletion', async ({ page }) => {
  await signIn(page);
  await openSystem(page, 'Keystone Access');
  await page.getByRole('link', { name: 'Edit', exact: true }).click();
  await expect(page.locator('#edit-title')).toHaveText('Keystone Access');

  // 1. Insert image from the long description's toolbar, uploading a new image there.
  const description = page.locator('.rtx').filter({ has: page.getByRole('textbox', { name: 'Long description' }) });
  await description.getByRole('textbox', { name: 'Long description' }).click();
  await description.getByRole('button', { name: 'Insert image' }).click();
  const dialog = page.getByRole('dialog', { name: 'Insert image' });
  await dialog.locator('.bay input[type=file]').setInputFiles(PNG);
  await expect(dialog.locator('.thumb input')).toBeChecked();
  await dialog.getByRole('button', { name: 'Insert image' }).click();
  await expect(dialog.locator('.ferror')).toHaveText('Describe the image for people who can’t see it.');
  await dialog.getByLabel(/^Alt text/).fill('Badge readers and the console, as wired');
  await dialog.getByRole('button', { name: 'Insert image' }).click();
  await expect(dialog).toBeHidden();
  await expect(description.locator('img[alt="Badge readers and the console, as wired"]')).toBeVisible();

  // 2. Save: the record page shows it in the long description.
  await page.getByRole('button', { name: 'Save changes' }).click();
  await expect(page.getByRole('heading', { level: 1, name: 'Keystone Access' })).toBeVisible();
  const shown = page.locator('#sec-overview img[alt="Badge readers and the console, as wired"]');
  await expect(shown).toBeVisible();
  expect(await shown.evaluate((img: HTMLImageElement) => img.naturalWidth)).toBeGreaterThan(0);

  // 3. The file is in use, so it can't be deleted until the text lets it go.
  const panel = page.locator('#sec-panel-attachments');
  await expect(panel.locator('.figure .uses')).toHaveText(words('Used in Long description'));
  await panel.getByRole('button', { name: 'Delete harbor-architecture.png' }).click();
  const inUse = page.getByRole('dialog', { name: 'This file is in use' });
  await expect(inUse.locator('.plist')).toHaveText(words('Overview Long description Image in the text'));
  await inUse.locator('.modal__foot').getByRole('button', { name: 'Close' }).click();
  await expect(inUse).toBeHidden();
});

/** The 2c screens of recording, and the states that add something to look at. */
const screens: { name: string; open: (page: Page) => Promise<void> }[] = [
  {
    name: 'the knowledge drawer',
    open: async (page) => {
      await openHarbor(page);
      await page.locator('.toolbar').getByRole('button', { name: 'Add knowledge entry' }).click();
      await expect(page.locator('dialog.drawer .ProseMirror')).toHaveCount(3);
    },
  },
  {
    name: 'the Attachments panel with refused files',
    open: async (page) => {
      await openHarbor(page);
      await page.locator('#sec-panel-attachments .bay input[type=file]').setInputFiles([{ name: 'harbor-network.svg', mimeType: 'image/svg+xml', buffer: Buffer.from('<svg/>') }]);
      await expect(page.locator('.intake .up')).toHaveCount(1);
    },
  },
  {
    name: 'the delete confirmation',
    open: async (page) => {
      await openHarbor(page);
      await page.getByRole('button', { name: 'Delete harbor-architecture.png' }).click();
      await expect(page.getByRole('dialog', { name: 'Delete this file?' })).toBeVisible();
    },
  },
  {
    name: 'the Insert image dialog',
    open: async (page) => {
      await openHarbor(page);
      await page.getByRole('link', { name: 'Edit', exact: true }).click();
      await page.getByRole('button', { name: 'Insert image' }).first().click();
      await expect(page.getByRole('dialog', { name: 'Insert image' }).locator('.thumb').first()).toBeVisible();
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
