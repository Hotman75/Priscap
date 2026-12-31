import type { SaveFormat } from '../../bridge/contract.generated';

/** The files that hold what is written on the pages, and not the pages themselves. */
const textFormats: readonly SaveFormat[] = ['word', 'openDocument', 'plainText', 'markdown', 'webPage', 'epub', 'slides'];

export const isTextOnly = (format: SaveFormat) => textFormats.includes(format);

/** Whether Windows has to read the pages for such a file. */
export const needsReading = (format: SaveFormat) => format === 'searchablePdf' || format === 'webLayout' || isTextOnly(format);
