import { join } from 'node:path';
import { expect, test } from '@playwright/test';
import { RealApp } from './realApp';
import { SimulatedPrinter } from './simulatedPrinter';

test('the reference of a cartridge that gets low is copied by the real window', async () => {
  test.setTimeout(60_000);
  const printer = await SimulatedPrinter.start();
  const app = await RealApp.start().catch(async (error: unknown) => {
    await printer.stop();
    throw error;
  });
  try {
    const { page } = app;
    await page.locator('.top-bar .icon-button').click();
    await page.getByText('English', { exact: true }).click();
    await page.keyboard.press('Escape');
    await page.getByText('Enter its address').click();
    await page.getByRole('textbox').fill(printer.address);
    await page.getByRole('button', { name: 'Add', exact: true }).click();
    await page.getByRole('button', { name: 'Ink and maintenance' }).click({ timeout: 20_000 });
    await expect(page.getByText('Reference to ask for: HP 62.')).toBeVisible({ timeout: 15_000 });
    await page.getByRole('button', { name: 'Copy the reference' }).click();
    await expect(page.getByRole('button', { name: 'Copied' })).toBeVisible();
    if (process.env.APP_SCREENSHOTS) await page.screenshot({ path: join(process.env.APP_SCREENSHOTS, 'app-reference.png') });
    expect(app.problems).toEqual([]);
  } finally {
    await app.stopAndForget();
    await printer.stop();
  }
});
