import type { SaveFormat } from '../../bridge/contract.generated';

/** The files that hold what is written on the pages, and not the pages themselves. */
export const isTextOnly = (format: SaveFormat) => format === 'word' || format === 'openDocument' || format === 'plainText';
