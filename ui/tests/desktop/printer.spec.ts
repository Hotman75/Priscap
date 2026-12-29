import { join } from 'node:path';
import { expect, test } from '@playwright/test';
import { RealApp } from './realApp';
import { SimulatedPrinter } from './simulatedPrinter';

test('a printer is added by its address, shown as it is, and kept', async () => {
  test.setTimeout(90_000);
  const printer = await SimulatedPrinter.start();
  let app = await RealApp.start().catch(async (error: unknown) => {
    await printer.stop();
    throw error;
  });
  const capture = async (name: string) => {
    if (process.env.APP_SCREENSHOTS) await app.page.screenshot({ path: join(process.env.APP_SCREENSHOTS, `${name}.png`) });
  };
  try {
    let { page } = app;
    const title = () => page.getByRole('heading', { level: 1 });
    await page.locator('.top-bar .icon-button').click();
    await page.getByText('English', { exact: true }).click();
    await page.keyboard.press('Escape');

    await page.getByText('Enter its address').click();
    await page.getByRole('textbox').fill(printer.address);
    await page.getByRole('button', { name: 'Add', exact: true }).click();
    await expect(title()).toContainText('is ready.', { timeout: 20_000 });

    const picture = page.locator('.home-printer img');
    await expect(picture).toHaveAttribute('src', /\/content\//, { timeout: 20_000 });
    await expect.poll(() => picture.evaluate((image: HTMLImageElement) => image.naturalWidth)).toBeGreaterThan(0);
    await expect(page.getByText('Black', { exact: true })).toBeVisible();
    await capture('app-printer');

    await printer.become('tray-empty');
    await page.evaluate(() => document.dispatchEvent(new Event('visibilitychange')));
    await expect(title()).toHaveText('It can’t find any paper.', { timeout: 15_000 });
    await capture('app-printer-empty');
    await printer.become('normal');
    await page.getByRole('button', { name: 'I added paper' }).click();
    await expect(title()).toContainText('is ready.', { timeout: 15_000 });

    await page.getByRole('button', { name: 'Printer settings' }).click();
    await page.getByRole('button', { name: 'Make it ring' }).click();
    await expect(page.getByText('The printer got the request')).toBeVisible({ timeout: 15_000 });
    await page.getByLabel('Name').fill('Office');
    await page.getByRole('button', { name: 'Save', exact: true }).click();
    await expect(title()).toHaveText('Office');
    expect(app.problems).toEqual([]);
    await app.stop();

    app = await RealApp.start(app.folder);
    page = app.page;
    await expect(title()).toHaveText('Your Office is ready.', { timeout: 15_000 });
    expect(app.problems).toEqual([]);
  } finally {
    await app.stopAndForget();
    await printer.stop();
  }
});
