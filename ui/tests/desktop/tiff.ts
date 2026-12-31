/** A gray file with as many pages as asked, one inch by two. Each page has one more black band than the one before. */
export function tiff(pages: number): Buffer {
  const [width, height] = [100, 200];
  const parts = [Buffer.from([0x49, 0x49, 42, 0, 8, 0, 0, 0])];
  let end = 8;
  for (let page = 1; page <= pages; page++) {
    const tags = 11;
    const pixels = end + 2 + tags * 12 + 4 + 8;
    const directory = Buffer.alloc(pixels - end);
    directory.writeUInt16LE(tags, 0);
    const resolution = pixels - 8;
    const entries = [
      [256, 4, width], [257, 4, height], [258, 3, 8], [259, 3, 1], [262, 3, 1], [273, 4, pixels],
      [278, 4, height], [279, 4, width * height], [282, 5, resolution], [283, 5, resolution], [296, 3, 2],
    ] as const;
    entries.forEach(([tag, type, value], i) => {
      const at = 2 + i * 12;
      directory.writeUInt16LE(tag, at);
      directory.writeUInt16LE(type, at + 2);
      directory.writeUInt32LE(1, at + 4);
      directory.writeUInt32LE(value, at + 8);
    });
    directory.writeUInt32LE(page < pages ? pixels + width * height : 0, 2 + tags * 12);
    directory.writeUInt32LE(100, resolution - end);
    directory.writeUInt32LE(1, resolution - end + 4);
    const rows = Buffer.alloc(width * height, 255);
    for (let band = 0; band < page; band++) rows.fill(0, (10 + band * 30) * width, (25 + band * 30) * width);
    parts.push(directory, rows);
    end = pixels + rows.length;
  }
  return Buffer.concat(parts);
}
