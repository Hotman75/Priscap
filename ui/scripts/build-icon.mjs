// Builds assets/app.ico from the two drawings: a detailed one, and a simplified one for small sizes.
import { readFile, writeFile } from 'node:fs/promises';
import { chromium } from '@playwright/test';

const assets = new URL('../../assets/', import.meta.url);
const sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256];
const largestSimplified = 24;

const browser = await chromium.launch({ channel: 'msedge' });
const page = await browser.newPage();
const drawings = {
  small: (await readFile(new URL('app-small.svg', assets))).toString('base64'),
  full: (await readFile(new URL('app.svg', assets))).toString('base64'),
};
const images = [];
for (const size of sizes) {
  const drawing = size <= largestSimplified ? drawings.small : drawings.full;
  await page.setViewportSize({ width: size, height: size });
  await page.setContent(
    `<style>body{margin:0}img{display:block;width:${size}px;height:${size}px}</style><img src="data:image/svg+xml;base64,${drawing}">`,
  );
  await page.locator('img').evaluate((image) => image.decode());
  images.push(await page.screenshot({ omitBackground: true }));
}
await browser.close();

// ICO: a header, one 16-byte entry per image, then the PNG files.
const header = Buffer.alloc(6 + 16 * sizes.length);
header.writeUInt16LE(1, 2);
header.writeUInt16LE(sizes.length, 4);
let offset = header.length;
sizes.forEach((size, index) => {
  const entry = 6 + 16 * index;
  header.writeUInt8(size % 256, entry);
  header.writeUInt8(size % 256, entry + 1);
  header.writeUInt16LE(1, entry + 4);
  header.writeUInt16LE(32, entry + 6);
  header.writeUInt32LE(images[index].length, entry + 8);
  header.writeUInt32LE(offset, entry + 12);
  offset += images[index].length;
});
await writeFile(new URL('app.ico', assets), Buffer.concat([header, ...images]));
