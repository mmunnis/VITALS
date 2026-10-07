import { readFileSync } from 'node:fs';
import { inflateRawSync } from 'node:zlib';
import { type Page, expect, test } from '@playwright/test';
import { SAMPLE_SECRET, chooseTheme, expectAccessible, openHarbor, signIn } from './support';

/** Opens Harbor HR's export dialog from its toolbar. */
async function openExport(page: Page) {
  await openHarbor(page);
  await page.locator('.toolbar').getByRole('button', { name: 'Export' }).click();
  const dialog = page.getByRole('dialog', { name: 'Export Harbor HR' });
  await expect(dialog).toBeVisible();
  return dialog;
}

test('export: Harbor HR as one HTML file, made from the record, with no secret value in it', async ({ page }, testInfo) => {
  await signIn(page);
  const dialog = await openExport(page);
  await expect(dialog.locator('.xlabel__name')).toHaveText(/^Harbor-HR-\d{4}-\d{2}-\d{2}\.html$/);
  await dialog.getByRole('switch', { name: 'Sensitive fields' }).click();
  await expect(dialog.getByRole('heading', { name: 'Contains sensitive fields: secrets and certificates, metadata only.' })).toBeVisible();

  const [download] = await Promise.all([page.waitForEvent('download'), dialog.getByRole('button', { name: 'Download HTML' }).click()]);

  expect(download.suggestedFilename()).toMatch(/^Harbor-HR-\d{4}-\d{2}-\d{2}\.html$/);
  const html = readFileSync((await download.path())!, 'utf8');
  expect(html).toContain('<h1 id="doc-title">Harbor HR</h1>');
  expect(html).toContain(`<meta http-equiv="Content-Security-Policy" content="default-src 'none'; style-src 'unsafe-inline'; img-src data:; font-src data:; form-action 'none'; base-uri 'none'">`);
  expect(html).toContain('Contains sensitive fields: secrets and certificates (metadata only)');
  expect(html).toContain('Value stored in VITALS');
  expect(html).toContain('src="data:image/png;base64,');
  expect(html).not.toContain('<script');
  expect(html).not.toContain(SAMPLE_SECRET);
  await expect(dialog.getByRole('heading', { name: new RegExp(`^Downloaded ${download.suggestedFilename().replace(/\./g, '\\.')} · \\d+ KB$`) })).toBeFocused();
  await expect(dialog.getByRole('button', { name: 'Download again' })).toBeVisible();

  // The file reads on its own, offline: opened from disk, the export's own policy lets nothing load from elsewhere.
  const saved = testInfo.outputPath(download.suggestedFilename());
  await download.saveAs(saved);
  const file = await page.context().newPage();
  const requests: string[] = [];
  file.on('request', (request) => {
    if (!request.url().startsWith('file:') && !request.url().startsWith('data:')) {
      requests.push(request.url());
    }
  });
  await file.goto(`file://${saved}`);
  await expect(file.getByRole('heading', { level: 1, name: 'Harbor HR' })).toBeVisible();
  await expect(file.locator('.d-sec .d-h2').first()).toHaveText('01Overview');
  expect(await file.evaluate(() => document.fonts.check('700 46px "Barlow Condensed"'))).toBe(true);
  expect(requests).toEqual([]);
  await file.close();
});

test('export: Markdown with attachments comes as a .zip, and JSON as the v1 envelope', async ({ page }) => {
  await signIn(page);
  const dialog = await openExport(page);

  await dialog.getByRole('radio', { name: /Markdown/ }).check();
  const [zip] = await Promise.all([page.waitForEvent('download'), dialog.getByRole('button', { name: 'Download Markdown' }).click()]);
  expect(zip.suggestedFilename()).toMatch(/^Harbor-HR-\d{4}-\d{2}-\d{2}\.zip$/);
  expect(readFileSync((await zip.path())!).subarray(0, 2).toString('latin1')).toBe('PK');

  await dialog.getByRole('radio', { name: /JSON/ }).check();
  const [json] = await Promise.all([page.waitForEvent('download'), dialog.getByRole('button', { name: 'Download JSON' }).click()]);
  const envelope = JSON.parse(readFileSync((await json.path())!, 'utf8')) as { schema: string; record: { name: string }; containsSensitive: boolean };
  expect([envelope.schema, envelope.record.name, envelope.containsSensitive]).toEqual(['vitals.export/v1', 'Harbor HR', false]);
});

/** The first entry of a .zip whose name matches (the local header's name, then its deflated or stored bytes), read with Node's zlib. */
function unzip(zip: Buffer, name: RegExp): string {
  for (let at = zip.indexOf('PK\x03\x04', 0, 'latin1'); at >= 0; at = zip.indexOf('PK\x03\x04', at + 4, 'latin1')) {
    const method = zip.readUInt16LE(at + 8);
    const size = zip.readUInt32LE(at + 18);
    const nameLength = zip.readUInt16LE(at + 26);
    const extra = zip.readUInt16LE(at + 28);
    if (name.test(zip.toString('utf8', at + 30, at + 30 + nameLength))) {
      const data = zip.subarray(at + 30 + nameLength + extra, at + 30 + nameLength + extra + size);
      return (method === 8 ? inflateRawSync(data) : data).toString('utf8');
    }
  }

  throw new Error(`${name} is not in the zip`);
}

/** A PDF's bookmark titles (PDFsharp writes them as UTF-16 hex strings, broken over lines when long). */
function bookmarks(pdf: string): string[] {
  return [...pdf.matchAll(/\/Title<FEFF([0-9A-F\s]+)>/g)].map((m) => Buffer.from(m[1]!.replace(/\s/g, ''), 'hex').swap16().toString('utf16le'));
}

test('export: Harbor HR as a PDF, with the sensitive notice on every page, and as a Word document', async ({ page }) => {
  await signIn(page);
  const dialog = await openExport(page);
  await dialog.getByRole('radio', { name: /PDF/ }).check();
  await dialog.getByRole('switch', { name: 'Sensitive fields' }).click();
  await expect(dialog.locator('.notice--sens p')).toContainText('The file says so at the top and on every page');
  await expect(dialog.locator('.xlabel__name')).toHaveText(/^Harbor-HR-\d{4}-\d{2}-\d{2}\.pdf$/);

  const [pdfDownload] = await Promise.all([page.waitForEvent('download'), dialog.getByRole('button', { name: 'Download PDF' }).click()]);
  expect(pdfDownload.suggestedFilename()).toMatch(/^Harbor-HR-\d{4}-\d{2}-\d{2}\.pdf$/);
  const pdf = readFileSync((await pdfDownload.path())!).toString('latin1');
  expect(pdf.startsWith('%PDF-')).toBe(true);
  expect(pdf).toContain('/Title(Harbor HR)');
  expect(pdf.match(/\/Type\s*\/Page\b/g)!.length).toBeGreaterThanOrEqual(5);
  expect(bookmarks(pdf)).toEqual(expect.arrayContaining(['01 Overview', '06 Certificates and secrets', '11 Attachments', 'Payroll export feed']));
  expect(pdf).toContain('/FontFile2');
  expect(pdf).not.toContain(SAMPLE_SECRET);
  await expect(dialog.getByRole('heading', { name: new RegExp(`^Downloaded ${pdfDownload.suggestedFilename().replace(/\./g, '\\.')} · \\d+ KB$`) })).toBeFocused();

  await dialog.getByRole('radio', { name: /Word/ }).check();
  const [wordDownload] = await Promise.all([page.waitForEvent('download'), dialog.getByRole('button', { name: 'Download Word' }).click()]);
  expect(wordDownload.suggestedFilename()).toMatch(/^Harbor-HR-\d{4}-\d{2}-\d{2}\.docx$/);
  const docx = readFileSync((await wordDownload.path())!);
  const body = unzip(docx, /^word\/document\.xml$/);
  expect(body).toMatch(/<w:pStyle w:val="Title" ?\/>(<w:keepNext ?\/>)?<\/w:pPr><w:r><w:t xml:space="preserve">Harbor HR<\/w:t>/);
  expect(body).toContain('Contains sensitive fields: secrets and certificates (metadata only)');
  expect(body).toContain('Value stored in VITALS');
  expect(body).not.toContain(SAMPLE_SECRET);
  expect(unzip(docx, /core-properties\/[0-9a-f]+\.psmdcp$/)).toContain('<dc:title>Harbor HR</dc:title>');
});

for (const theme of ['Light', 'Dark'] as const) {
  test(`the export dialog meets WCAG 2.2 A and AA in ${theme}`, async ({ page }) => {
    await signIn(page);
    await chooseTheme(page, theme);
    const dialog = await openExport(page);
    await dialog.getByRole('switch', { name: 'Sensitive fields' }).click();
    await expect(dialog.locator('.notice--sens')).toBeVisible();

    await expectAccessible(page);
  });
}
