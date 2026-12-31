import { mkdtemp } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { expect, test } from '@playwright/test';
import { RealApp } from './realApp';
import { SimulatedPrinter } from './simulatedPrinter';

// What Windows allows depends on the network of the machine: a code, or the reason why there is none.
test('the door for the phone opens, or tells why it cannot', async () => {
  test.setTimeout(90_000);
  const printer = await SimulatedPrinter.start('hp');
  const app = await RealApp.start(await mkdtemp(join(tmpdir(), 'printer-app-'))).catch(async (error: unknown) => {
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
    await expect(page.getByRole('heading', { level: 1 })).toHaveText(/is (ready|connected)\.$/, { timeout: 20_000 });
    for (let visit = 0; visit < 2; visit++) {
      await page.locator('button:has(.lucide-smartphone)').click();
      await expect(page.locator('.phone-card svg, .page .message-title, .page .message').first()).toBeVisible({ timeout: 20_000 });
      await expect(page.getByText('Getting the code ready…')).toHaveCount(0);
      await page.getByRole('button', { name: 'Back', exact: true }).click();
      await expect(page.locator('button:has(.lucide-smartphone)')).toBeVisible();
    }
    expect(app.problems).toEqual([]);
  } finally {
    await app.stopAndForget();
    await printer.stop();
  }
});
