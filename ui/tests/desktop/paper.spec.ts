import { mkdir, mkdtemp, readdir, readFile, writeFile } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { expect, type Page, test } from '@playwright/test';
import { RealApp } from './realApp';
import { SimulatedPrinter } from './simulatedPrinter';

const scansOf = (data: string) => join(data, 'My scans');

/** Opens the app in English, with one simulated device added. */
async function withDevice(device: 'hp' | 'scanner', act: (app: RealApp, printer: SimulatedPrinter) => Promise<void>) {
  const printer = await SimulatedPrinter.start(device);
  const data = await mkdtemp(join(tmpdir(), 'printer-app-'));
  await mkdir(scansOf(data));
  // The dialog of Windows cannot be driven from here: its folder is written as if it had been chosen before.
  await writeFile(join(data, 'save-folder.json'), JSON.stringify({ version: 1, data: { folder: scansOf(data) } }));
  const app = await RealApp.start(data).catch(async (error: unknown) => {
    await printer.stop();
    throw error;
  });
  const { page } = app;
  try {
    await page.locator('.top-bar .icon-button').click();
    await page.getByText('English', { exact: true }).click();
    await page.keyboard.press('Escape');
    await page.getByText('Enter its address').click();
    await page.getByRole('textbox').fill(printer.address);
    await page.getByRole('button', { name: 'Add', exact: true }).click();
    await expect(page.locator('.top-bar-tab').first()).toBeVisible();
    await expect(page.getByRole('heading', { level: 1 })).toHaveText(/is (ready|connected)\.$/, { timeout: 20_000 });
    await act(app, printer);
    expect(app.problems).toEqual([]);
  } catch (error) {
    const [today] = await readdir(join(app.folder, 'logs'));
    console.log(await readFile(join(app.folder, 'logs', today!), 'utf8'), app.problems);
    throw error;
  } finally {
    await app.stopAndForget();
    await printer.stop();
  }
}

async function capture(page: Page, name: string) {
  if (process.env.APP_SCREENSHOTS) await page.screenshot({ path: join(process.env.APP_SCREENSHOTS, `${name}.png`) });
}

const thumbnails = (page: Page) => page.locator('.pages-rail li:has(img)');
const start = (page: Page) => page.locator('.print-start');

/** The large picture has come from the core, and is one. */
const expectPicture = (page: Page) =>
  expect.poll(() => page.locator('.pages-stage img').first().evaluate((image: HTMLImageElement) => image.naturalWidth), { timeout: 20_000 }).toBeGreaterThan(0);

test('the sheets of a feeder become a PDF in the chosen folder', async () => {
  test.setTimeout(120_000);
  await withDevice('scanner', async (app) => {
    const { page } = app;
    await page.locator('.top-bar-tab').nth(1).click();
    await expect(page.getByText('Your sheets are ready')).toBeVisible({ timeout: 20_000 });
    await start(page).click();
    await expect(page.getByRole('button', { name: 'Save as PDF' })).toBeVisible({ timeout: 60_000 });
    await expect(thumbnails(page)).toHaveCount(3);
    await expectPicture(page);
    await capture(page, 'app-scan');
    await page.getByRole('button', { name: 'Turn right', exact: true }).click();
    await expect(page.getByRole('button', { name: 'Undo: turn' })).toBeEnabled();
    await expectPicture(page);
    await start(page).click();
    await expect(page.locator('.message-ok')).toBeVisible({ timeout: 30_000 });
    await capture(page, 'app-scan-saved');
    const files = await readdir(scansOf(app.folder));
    expect(files).toHaveLength(1);
    const file = await readFile(join(scansOf(app.folder), files[0]!), 'latin1');
    expect(file.startsWith('%PDF-')).toBe(true);
    expect(file.match(/\/Type\s*\/Page\b/g)).toHaveLength(3);
  });
});

test('a scan becomes a searchable PDF, read by Windows itself', async () => {
  test.setTimeout(120_000);
  await withDevice('scanner', async (app) => {
    const { page } = app;
    await page.locator('.top-bar-tab').nth(1).click();
    await expect(page.getByText('Your sheets are ready')).toBeVisible({ timeout: 20_000 });
    await start(page).click();
    await expect(page.getByRole('button', { name: 'Save as PDF' })).toBeVisible({ timeout: 60_000 });
    await page.getByLabel('Format', { exact: true }).selectOption('searchablePdf');
    await start(page).click();
    await expect(page.locator('.message-ok')).toBeVisible({ timeout: 60_000 });
    await capture(page, 'app-scan-searchable');
    expect(await readdir(scansOf(app.folder))).toHaveLength(1);
  });
});

test('a scan becomes a web page of its own', async () => {
  test.setTimeout(120_000);
  await withDevice('scanner', async (app) => {
    const { page } = app;
    await page.locator('.top-bar-tab').nth(1).click();
    await expect(page.getByText('Your sheets are ready')).toBeVisible({ timeout: 20_000 });
    await start(page).click();
    await expect(page.getByRole('button', { name: 'Save as PDF' })).toBeVisible({ timeout: 60_000 });
    await page.getByLabel('Format', { exact: true }).selectOption('webLayout');
    await start(page).click();
    await expect(page.locator('.message-ok')).toBeVisible({ timeout: 60_000 });
    await capture(page, 'app-scan-web');
    const files = await readdir(scansOf(app.folder));
    expect(files).toHaveLength(1);
    const file = await readFile(join(scansOf(app.folder), files[0]!), 'utf8');
    expect(file).toMatch(/^<!doctype html/i);
    expect(file.match(/LITTLE/g)).toHaveLength(3);
    if (process.env.APP_SCREENSHOTS) await writeFile(join(process.env.APP_SCREENSHOTS, 'app-scan-web.html'), file);
  });
});

test('a scan becomes a spreadsheet', async () => {
  test.setTimeout(120_000);
  await withDevice('scanner', async (app) => {
    const { page } = app;
    await page.locator('.top-bar-tab').nth(1).click();
    await expect(page.getByText('Your sheets are ready')).toBeVisible({ timeout: 20_000 });
    await start(page).click();
    await expect(page.getByRole('button', { name: 'Save as PDF' })).toBeVisible({ timeout: 60_000 });
    await page.getByLabel('Format', { exact: true }).selectOption('csv');
    await start(page).click();
    await expect(page.locator('.message-ok')).toBeVisible({ timeout: 60_000 });
    const files = await readdir(scansOf(app.folder));
    expect(files).toHaveLength(1);
    expect(files[0]).toMatch(/\.csv$/);
    expect((await readFile(join(scansOf(app.folder), files[0]!), 'utf8')).match(/LITTLE/g)).toHaveLength(3);
  });
});

test('a page of the glass is copied on paper', async () => {
  test.setTimeout(120_000);
  await withDevice('hp', async ({ page }, printer) => {
    await page.locator('.top-bar-tab').nth(2).click();
    await expect(start(page)).not.toHaveAttribute('aria-disabled', 'true', { timeout: 20_000 });
    await start(page).click();
    await expect(thumbnails(page)).toHaveCount(1, { timeout: 60_000 });
    await expectPicture(page);
    await capture(page, 'app-copy');
    await start(page).click();
    await expect(page.locator('.run .message-ok')).toBeVisible({ timeout: 60_000 });
    await capture(page, 'app-copy-done');
    const printed = (await readdir(printer.folder, { recursive: true })).filter((name) => /job-\d+-p\d+\.png$/.test(name));
    expect(printed).toHaveLength(1);
  });
});
