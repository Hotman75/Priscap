/** A small A4 document: one square in the top left corner of each page, and the number of the page.
 * @param line Small words under them. */
export function pdf(pageCount: number, line = ''): Buffer {
  const parts: string[] = [];
  const add = (content: string) => parts.push(content);
  const pageIds = Array.from({ length: pageCount }, (_, index) => 4 + 2 * index);
  add('<< /Type /Catalog /Pages 2 0 R >>');
  add(`<< /Type /Pages /Count ${pageCount} /Kids [${pageIds.map((id) => `${id} 0 R`).join(' ')}] >>`);
  add('<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>');
  pageIds.forEach((id, index) => {
    const drawing = `0 0.4 0.8 rg 60 702 80 80 re f 0 g BT /F1 200 Tf 220 330 Td (${index + 1}) Tj ET${line && ` BT /F1 14 Tf 60 200 Td (${line}) Tj ET`}`;
    add(`<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Resources << /Font << /F1 3 0 R >> >> /Contents ${id + 1} 0 R >>`);
    add(`<< /Length ${drawing.length} >>\nstream\n${drawing}\nendstream`);
  });

  let file = '%PDF-1.4\n';
  const offsets = parts.map((part, index) => {
    const offset = file.length;
    file += `${index + 1} 0 obj\n${part}\nendobj\n`;
    return offset;
  });
  const table = file.length;
  file += `xref\n0 ${parts.length + 1}\n0000000000 65535 f \n${offsets.map((offset) => `${String(offset).padStart(10, '0')} 00000 n \n`).join('')}`;
  file += `trailer\n<< /Size ${parts.length + 1} /Root 1 0 R >>\nstartxref\n${table}\n%%EOF\n`;
  return Buffer.from(file, 'latin1');
}
