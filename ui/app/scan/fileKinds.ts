import type { SaveFormat } from '../../bridge/contract.generated';

/** What one chooses between before the details: several formats can be of one kind. */
export const fileKinds = {
  pdf: ['pdf', 'searchablePdf', 'archivePdf'],
  word: ['word'],
  openDocument: ['openDocument'],
  slides: ['slides'],
  sheet: ['excel', 'openSpreadsheet', 'csv'],
  image: ['jpeg', 'png', 'tiff', 'svg'],
  web: ['webLayout'],
  text: ['plainText', 'markdown', 'webPage', 'epub'],
} as const satisfies Record<string, readonly SaveFormat[]>;

export type FileKind = keyof typeof fileKinds;

export const allKinds = Object.keys(fileKinds) as FileKind[];

const holds = (kind: FileKind, format: SaveFormat) => (fileKinds[kind] as readonly SaveFormat[]).includes(format);

export const kindOf = (format: SaveFormat): FileKind => allKinds.find((kind) => holds(kind, format))!;

/** The format to save in: the one already picked if it is of that kind, or else the first. */
export const formatFor = (kind: FileKind, current: SaveFormat): SaveFormat => (holds(kind, current) ? current : fileKinds[kind][0]);
