import type { SaveFormat } from '../../bridge/contract.generated';

/** The files that hold what is written on the pages, and not the pages themselves. */
const textFormats: readonly SaveFormat[] = ['word', 'openDocument', 'plainText', 'markdown', 'webPage', 'epub', 'slides'];

export const isTextOnly = (format: SaveFormat) => textFormats.includes(format);

/** The files whose rows and columns, or whole layout, are rebuilt from the pages. */
export const isSpreadsheet = (format: SaveFormat) => format === 'excel' || format === 'openSpreadsheet' || format === 'csv';

export const isRebuilt = (format: SaveFormat) => format === 'webLayout' || isSpreadsheet(format);

/** Whether Windows has to read the pages for such a file. */
export const needsReading = (format: SaveFormat) => format === 'searchablePdf' || isRebuilt(format) || isTextOnly(format);
