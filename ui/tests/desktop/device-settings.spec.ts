import { expect, test } from '@playwright/test';
import { RealApp } from './realApp';
import { SimulatedPrinter } from './simulatedPrinter';

test('the settings a printer tells are shown', async () => {
  test.setTimeout(90_000);
  const printer = await SimulatedPrinter.start('hp');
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
    await expect(page.getByRole('heading', { level: 1 })).toContainText('is ready.', { timeout: 20_000 });
    await page.getByRole('button', { name: 'Printer settings' }).click();
    await expect(page.getByRole('heading', { name: 'Security' })).toBeVisible({ timeout: 20_000 });
    await expect(page.getByText('Some settings may be missing')).toHaveCount(0);
    const sound = page.getByRole('group', { name: 'Sound of the keys' });
    await sound.getByRole('button', { name: 'Loud' }).click();
    await expect(page.getByText('The sound of the keys is now: Loud. Checked on the printer.')).toBeVisible({ timeout: 20_000 });
    await page.getByRole('button', { name: 'Undo' }).click();
    await expect(page.getByText('The sound of the keys is now: Soft. Checked on the printer.')).toBeVisible({ timeout: 20_000 });
    await page.getByRole('combobox', { name: 'Language of its screen' }).selectOption('French');
    await page.getByRole('button', { name: 'Change the language' }).click();
    await expect(page.getByText('Its screen is now in this language: French. Checked on the printer.')).toBeVisible({ timeout: 20_000 });
    await page.getByRole('button', { name: 'Undo' }).click();
    await expect(page.getByText('Its screen is now in this language: English. Checked on the printer.')).toBeVisible({ timeout: 20_000 });
    await page.getByRole('button', { name: /^Installs its updates by itself/ }).click();
    await expect(page.getByText(/^Your printer (installs its updates|does not update) by itself/)).toBeVisible({ timeout: 20_000 });
    expect(app.problems).toEqual([]);
  } finally {
    await app.stopAndForget();
    await printer.stop();
  }
});
