import { copyFile, readdir, readFile, writeFile } from 'node:fs/promises';
import { basename, join } from 'node:path';
import { expect, type Page, test } from '@playwright/test';
import { pdf } from './pdf';
import { RealApp } from './realApp';
import { SimulatedPrinter } from './simulatedPrinter';

/** Drops a file of the disk on the window: only a real file has a path the app can read. */
async function drop(page: Page, path: string) {
  await page.evaluate(() => {
    const input = document.createElement('input');
    input.type = 'file';
    input.id = 'dropped-by-test';
    document.body.append(input);
  });
  // The browser itself takes the path: the test tool would only send the content.
  const session = await page.context().newCDPSession(page);
  const { root } = await session.send('DOM.getDocument');
  const { nodeId } = await session.send('DOM.querySelector', { nodeId: root.nodeId, selector: '#dropped-by-test' });
  await session.send('DOM.setFileInputFiles', { nodeId, files: [path] });
  await session.detach();
  await page.evaluate(() => {
    const input = document.querySelector<HTMLInputElement>('#dropped-by-test')!;
    const dataTransfer = new DataTransfer();
    for (const file of input.files!) dataTransfer.items.add(file);
    input.remove();
    for (const type of ['dragover', 'drop']) document.body.dispatchEvent(new DragEvent(type, { dataTransfer, bubbles: true, cancelable: true }));
  });
}

test('a dropped document is previewed, printed, and every page comes out', async () => {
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
  const printed = async () => (await readdir(printer.folder, { recursive: true })).filter((name) => /job-\d+-p\d+\.png$/.test(name)).sort();
  try {
    await page.locator('.top-bar .icon-button').click();
    await page.getByText('English', { exact: true }).click();
    await page.keyboard.press('Escape');
    await page.getByText('Enter its address').click();
    await page.getByRole('textbox').fill(printer.address);
    await page.getByRole('button', { name: 'Add', exact: true }).click();
    await expect(page.getByRole('heading', { level: 1 })).toContainText('is ready.', { timeout: 20_000 });

    await page.evaluate(() => {
      const dataTransfer = new DataTransfer();
      dataTransfer.items.add(new File(['x'], 'from a web page.png'));
      document.body.dispatchEvent(new DragEvent('drop', { dataTransfer, bubbles: true, cancelable: true }));
    });
    await expect(page.getByText('This file is not on your computer yet.')).toBeVisible();

    const file = join(app.folder, 'Three pages.pdf');
    await writeFile(file, pdf(3));
    await drop(page, file);
    await expect(page.getByRole('heading', { name: 'Three pages.pdf' })).toBeVisible({ timeout: 15_000 });
    const sheet = page.locator('.preview-table img').first();
    await expect.poll(() => sheet.evaluate((image: HTMLImageElement) => image.naturalWidth), { timeout: 20_000 }).toBeGreaterThan(0);
    await expect(page.locator('.preview-rail li')).toHaveCount(3);
    await capture('app-print');

    await page.locator('.print-more').click();
    await page.getByLabel('Direction').selectOption('landscape');
    await page.keyboard.press('Escape');
    await expect.poll(() => sheet.evaluate((image) => image.getBoundingClientRect().width > image.getBoundingClientRect().height), { timeout: 15_000 }).toBe(true);
    await expect.poll(() => sheet.evaluate((image: HTMLImageElement) => image.complete && image.naturalWidth > 0)).toBe(true);
    await capture('app-print-landscape');

    await page.getByLabel('Pages', { exact: true }).fill('2-3');
    await expect(page.locator('.preview-rail li')).toHaveCount(2, { timeout: 15_000 });
    await page.locator('.print-start').click();
    await expect(page.locator('.run .message')).toContainText('2 pages', { timeout: 60_000 });
    await capture('app-print-done');

    const pages = await printed();
    expect(pages).toHaveLength(2);
    if (screenshots) for (const name of pages) await copyFile(join(printer.folder, name), join(screenshots, `received-${basename(name)}`));
    expect(app.problems).toEqual([]);
  } catch (error) {
    const [today] = await readdir(join(app.folder, 'logs'));
    console.log(await readFile(join(app.folder, 'logs', today!), 'utf8'), app.problems);
    throw error;
  } finally {
    await app.stopAndForget();
    await printer.stop();
  }
});
