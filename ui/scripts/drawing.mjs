// Draws the logo as PNG, with the simplified drawing for small sizes.
import { readFile } from 'node:fs/promises';
import { chromium } from '@playwright/test';

export const assets = new URL('../../assets/', import.meta.url);
const largestSimplified = 24;

/** @returns a function that draws the logo at a size, on a transparent square that may be larger. */
export async function openDrawing() {
  const browser = await chromium.launch({ channel: 'msedge' });
  const page = await browser.newPage();
  const drawings = {
    small: (await readFile(new URL('app-small.svg', assets))).toString('base64'),
    full: (await readFile(new URL('app.svg', assets))).toString('base64'),
  };
  async function draw(size, canvas = size) {
    const drawing = size <= largestSimplified ? drawings.small : drawings.full;
    await page.setViewportSize({ width: canvas, height: canvas });
    await page.setContent(
      `<style>body{margin:0;display:grid;place-items:center;height:100vh}img{display:block;width:${size}px;height:${size}px}</style><img src="data:image/svg+xml;base64,${drawing}">`,
    );
    await page.locator('img').evaluate((image) => image.decode());
    return page.screenshot({ omitBackground: true });
  }
  return { draw, close: () => browser.close() };
}
