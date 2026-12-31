import { writeFile } from 'node:fs/promises';
import { basename, join } from 'node:path';
import { expect, test, type Page } from '@playwright/test';
import { drop } from './drop';
import { RealApp } from './realApp';
import { SimulatedPrinter } from './simulatedPrinter';
import { tiff } from './tiff';

/** How dark each page of the rail is, next to the first one: a page has one more band than the one before. */
async function darkness(page: Page): Promise<number[]> {
  const dark = await page.locator('.preview-rail li img').evaluateAll((images) =>
    images.map((image) => {
      const { naturalWidth: width, naturalHeight: height } = image as HTMLImageElement;
      if (width === 0) return 0;
      const canvas = document.createElement('canvas');
      Object.assign(canvas, { width, height });
      const context = canvas.getContext('2d')!;
      context.drawImage(image as HTMLImageElement, 0, 0);
      return context.getImageData(0, 0, width, height).data.reduce((sum, value, i) => (i % 4 === 0 ? sum + 255 - value : sum), 0);
    }),
  );
  return dark.map((value) => Math.round(value / dark[0]!));
}

test('a TIFF shows all its pages, and a damaged one says what to do', async () => {
  test.setTimeout(120_000);
  const printer = await SimulatedPrinter.start();
  const app = await RealApp.start().catch(async (error: unknown) => {
    await printer.stop();
    throw error;
  });
  const { page } = app;
  const screenshots = process.env.APP_SCREENSHOTS;
  try {
    await page.locator('.top-bar .icon-button').click();
    await page.getByText('English', { exact: true }).click();
    await page.keyboard.press('Escape');
    await page.getByText('Enter its address').click();
    await page.getByRole('textbox').fill(printer.address);
    await page.getByRole('button', { name: 'Add', exact: true }).click();
    await expect(page.getByRole('heading', { level: 1 })).toContainText('is ready.', { timeout: 20_000 });

    const damaged = join(app.folder, 'Damaged.tif');
    await writeFile(damaged, tiff(1).subarray(0, 60));
    await drop(page, damaged);
    await expect(page.getByText('Windows cannot read this picture on this computer.')).toBeVisible({ timeout: 15_000 });
    if (screenshots) await page.screenshot({ path: join(screenshots, 'app-picture-not-read.png') });

    const fax = join(app.folder, 'Fax.tif');
    await writeFile(fax, tiff(3));
    // Files of this computer, to look at by hand.
    for (const [file, pages] of [[fax, 3], ...(process.env.APP_PICTURES?.split(';').map((entry) => entry.split('=')) ?? []).map(([path, count]) => [path!, Number(count)])] as [string, number][]) {
      await drop(page, file);
      await expect(page.getByRole('heading', { name: basename(file) })).toBeVisible({ timeout: 30_000 });
      await expect(page.locator('.preview-rail li')).toHaveCount(pages > 1 ? pages : 0, { timeout: 15_000 });
      const sheet = page.locator('.preview-table img').first();
      await expect.poll(() => sheet.evaluate((image: HTMLImageElement) => image.naturalWidth), { timeout: 20_000 }).toBeGreaterThan(0);
      if (screenshots) await page.screenshot({ path: join(screenshots, `app-picture-${basename(file)}.png`) });
      if (file === fax) await expect.poll(() => darkness(page), { timeout: 20_000 }).toEqual([1, 2, 3]);
    }
    expect(app.problems).toEqual([]);
  } finally {
    await app.stopAndForget();
    await printer.stop();
  }
});
