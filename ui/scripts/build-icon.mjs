// Builds assets/app.ico and the images of the Windows package from the two drawings of the logo.
import { mkdir, writeFile } from 'node:fs/promises';
import { assets, openDrawing } from './drawing.mjs';

const sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256];
const packageImages = new URL('../../packaging/msix/images/', import.meta.url);

const { draw, close } = await openDrawing();
const images = [];
for (const size of sizes) images.push(await draw(size));

await mkdir(packageImages, { recursive: true });
await writeFile(new URL('StoreLogo.png', packageImages), await draw(50));
await writeFile(new URL('Square44x44Logo.png', packageImages), await draw(44));
// Windows asks for a margin around the logo of a tile.
await writeFile(new URL('Square150x150Logo.png', packageImages), await draw(100, 150));
await close();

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
