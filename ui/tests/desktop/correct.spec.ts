import { readdir, readFile, writeFile } from 'node:fs/promises';
import { join } from 'node:path';
import { expect, test } from '@playwright/test';
import { drop } from './drop';
import { pdf } from './pdf';
import { RealApp } from './realApp';
import { SimulatedPrinter } from './simulatedPrinter';

test('a word of a document is corrected, then printed, and its file stays as it was', async () => {
  test.setTimeout(120_000);
  const printer = await SimulatedPrinter.start();
  const app = await RealApp.start().catch(async (error: unknown) => {
    await printer.stop();
    throw error;
  });
  const { page } = app;
  const screenshots = process.env.APP_SCREENSHOTS;
  const capture = async (name: string) => {
    if (screenshots) await page.screenshot({ path: join(screenshots, `${name}.png`) });
  };
  try {
    await page.locator('.top-bar .icon-button').click();
    await page.getByText('English', { exact: true }).click();
    await page.keyboard.press('Escape');
    await page.getByText('Enter its address').click();
    await page.getByRole('textbox').fill(printer.address);
    await page.getByRole('button', { name: 'Add', exact: true }).click();
    await expect(page.getByRole('heading', { level: 1 })).toContainText('is ready.', { timeout: 20_000 });

    const file = join(app.folder, 'Letter.pdf');
    const original = pdf(1, 'Meeting with Paul Martin on Monday');
    await writeFile(file, original);
    await drop(page, file);
    await expect(page.locator('.print-start')).toBeEnabled({ timeout: 15_000 });

    await page.locator('.correct-way').click();
    await page.getByRole('button', { name: 'Paul', exact: true }).click({ timeout: 20_000 });
    await capture('app-correct-writing');
    await page.locator('.word-field input').fill('Anna');
    await page.keyboard.press('Enter');
    await expect(page.getByText('1 word corrected')).toBeVisible({ timeout: 20_000 });
    await expect(page.getByRole('button', { name: 'Anna', exact: true })).toBeFocused({ timeout: 20_000 });
    await capture('app-correct-done');

    await page.locator('.correct > header > .button-main').click();
    await expect(page.locator('.run .message')).toContainText('1 page', { timeout: 60_000 });
    await capture('app-correct-printed');
    const sheets = (await readdir(printer.folder, { recursive: true })).filter((name) => /job-\d+-p\d+\.png$/.test(name));
    expect(sheets).toHaveLength(1);
    if (screenshots) await writeFile(join(screenshots, 'app-correct-sheet.png'), await readFile(join(printer.folder, sheets[0]!)));
    expect((await readFile(file)).equals(original)).toBe(true);
  } finally {
    await app.stopAndForget();
    await printer.stop();
  }
});
