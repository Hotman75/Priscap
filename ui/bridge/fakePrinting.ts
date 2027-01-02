import { BridgeError } from './client';
import type { DocumentChoice, OpenedDocument, PrintAnswer, PrintChoices, PrintOffer, PrintRequest, PrintRun } from './contract.generated';
import type { Handlers, Send } from './fakeCore';

type PrintingHandlers = Pick<Handlers, Extract<keyof Handlers, `documents.${string}` | `print.${string}` | 'upkeep.testPage'>>;

/** Four pages, unless the name is one of these. */
const lengths: Readonly<Record<string, number>> = { 'Ticket.pdf': 1, 'Letter.pdf': 2 };

const offer: PrintOffer = {
  papers: [
    { id: 'iso_a4_210x297mm', width: 210, height: 297 },
    { id: 'iso_a5_148x210mm', width: 148, height: 210 },
    { id: 'na_letter_8.5x11in', width: 215.9, height: 279.4 },
    { id: 'na_index-4x6_4x6in', width: 101.6, height: 152.4 },
    { id: 'iso_dl_110x220mm', width: 110, height: 220 },
  ],
  paperTypes: ['stationery', 'photographic-glossy', 'com.hp.brochure-matte'],
  trays: ['main', 'photo'],
  colors: [
    { color: 'color', proof: 'announced' },
    { color: 'blackAndWhite', proof: 'reported' },
    { color: 'blackInkOnly', proof: 'measured' },
    { color: 'colorInksOnly', proof: 'unverified' },
  ],
  sides: ['oneSided', 'twoSidedLongEdge', 'twoSidedShortEdge'],
  qualities: ['draft', 'normal', 'high'],
  mostCopies: 99,
  canPrintBorderless: true,
  pagesPerSheet: [1, 2, 4, 6, 9, 16],
  defaults: {
    paper: 'iso_a4_210x297mm', paperType: 'stationery', tray: null, color: 'color', sides: 'oneSided', quality: 'normal', copies: 1, isCollated: true,
    pages: '', pagesPerSheet: 1, orientation: 'automatic', scaling: 'shrinkToFit', scalePercent: 100, isBorderless: false, inkSaving: 'none',
  },
};

/** One side of a sheet, drawn with the number of its pages. */
function drawing({ color, pagesPerSheet }: PrintChoices, pages: number[], width: number, height: number): string {
  const ink = color === 'color' ? '#0b7fb0' : '#555';
  const lines = Array.from({ length: 12 }, (_, i) => `<path d="M${width * 0.12} ${height * (0.3 + i * 0.045)}h${width * (i % 4 === 3 ? 0.4 : 0.76)}" stroke="#999" stroke-width="2"/>`);
  const title = `<text x="${width * 0.12}" y="${height * 0.2}" font-family="sans-serif" font-size="${width * 0.11}" fill="${ink}">${pages.join(' + ')}</text>`;
  const sheet = `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 ${width} ${height}" width="${width * 4}" height="${height * 4}" data-pages="${pagesPerSheet}"><rect width="100%" height="100%" fill="#fff"/>${title}${lines.join('')}</svg>`;
  return `data:image/svg+xml,${encodeURIComponent(sheet)}`;
}

function pagesOf(text: string, pageCount: number): number[] {
  const all = Array.from({ length: pageCount }, (_, i) => i + 1);
  if (!text.trim()) return all;
  return text.split(',').flatMap((part) => {
    const match = /^\s*(\d+)\s*(?:-\s*(\d+)\s*)?$/.exec(part);
    if (!match) throw new BridgeError('error.pagesNotUnderstood');
    const [first, last] = [Number(match[1]), Number(match[2] ?? match[1])];
    if (last > pageCount || first < 1) throw new BridgeError('error.noSuchPage', { count: String(pageCount) });
    return all.slice(first - 1, last);
  });
}

const groups = <T>(items: readonly T[], size: number): T[][] =>
  Array.from({ length: Math.ceil(items.length / size) }, (_, i) => items.slice(i * size, (i + 1) * size));

const isPhoto = ({ paperType }: PrintChoices) => paperType.startsWith('photographic');

/** How many pages come from each file, for every open document. */
export type FakeDocuments = Map<string, { name: string; lengths: number[] }>;

/** The documents and the prints of the stand-in core. `?print=` chooses what goes wrong. */
export function fakePrinting(scenario: string | null, dropped: ReadonlyMap<string, string>, send: Send, opened: FakeDocuments = new Map()): PrintingHandlers {
  let nextId = 1;
  let run: PrintRun | null = null;
  let timer: ReturnType<typeof setTimeout> | undefined;

  const keep = (name: string, pages: number[]): OpenedDocument => {
    const id = `document-${nextId++}`;
    opened.set(id, { name, lengths: pages });
    return { id, name, pageCount: pages.reduce((sum, each) => sum + each, 0), isIncomplete: scenario === 'incomplete', isSigned: scenario === 'signed' };
  };
  const open = (name: string): DocumentChoice => {
    if (/\.(docx?|zip)$/.test(name)) throw new BridgeError('error.documentUnsupported');
    if (name.startsWith('Locked')) return { status: 'locked', document: null, lockedId: name, name };
    return { status: 'opened', document: keep(name, [lengths[name] ?? 4]), lockedId: null, name };
  };
  const set = (next: PrintRun | null) => {
    run = next;
    send('print.changed', { run });
  };
  const follow = (steps: Partial<PrintRun>[], delay: number) => {
    const [step, ...rest] = steps;
    if (!step) return;
    timer = setTimeout(() => {
      if (run) set({ ...run, ...step });
      follow(rest, delay);
    }, delay);
  };

  /** Documents printed together never share a sheet. */
  const perDocument = (pages: number[], files: number[]) => {
    const ends = files.map((_, i) => files.slice(0, i + 1).reduce((sum, each) => sum + each, 0));
    return ends.map((end, i) => pages.filter((page) => page <= end && page > end - files[i]!));
  };
  const preview = ({ documentId, choices }: PrintRequest) => {
    const files = opened.get(documentId)?.lengths ?? [4];
    const pages = pagesOf(choices.pages, files.reduce((sum, each) => sum + each, 0));
    const { width, height } = offer.papers.find(({ id }) => id === choices.paper)!;
    const isTwoSided = choices.sides !== 'oneSided' && !isPhoto(choices);
    const draw = (side: number[]) => drawing(choices, side, width, height);
    return {
      sheetWidth: width,
      sheetHeight: height,
      sheets: perDocument(pages, files).flatMap((each) => groups(groups(each, choices.pagesPerSheet), isTwoSided ? 2 : 1)).map(([front, back]) => ({ front: draw(front!), back: back ? draw(back) : null, isSideways: choices.orientation === 'landscape' })),
      pageCount: pages.length,
      adapted: isPhoto(choices) && choices.sides !== 'oneSided' ? (['sides'] as const) : [],
      colorProof: offer.colors.find(({ color }) => color === choices.color)!.proof,
      isOneJob: scenario !== 'sideBySide',
    };
  };

  /** What the printer says instead of starting. */
  const refuse = (ignoresWarnings: boolean): PrintAnswer | null => {
    if (scenario === 'refused') throw new BridgeError('error.printRefused');
    if (scenario !== 'noPaper' || ignoresWarnings) return null;
    return {
      isStarted: false,
      obstacles: {
        state: 'stopped', acceptsJobs: true, supplies: [],
        causes: [{ kind: 'paperEmpty', severity: 'blocking', isCertain: true, subjects: [0], canContinue: false, message: null }],
        trays: [{ name: 'Main', state: 'empty', isForPhotos: false }],
      },
      ignored: ['quality'],
    };
  };
  const begin = (documentName: string, printerId: string, toPrint: number, pagesToPrint: number): PrintAnswer => {
    clearTimeout(timer);
    set({
      id: `run-${nextId++}`, documentName, printerId, printerName: 'HP Officejet 5740',
      stage: 'sending', sent: 0, toSend: toPrint, printed: 0, toPrint, pagesToPrint, isHandedOver: false, cause: null, failure: null, ignored: [],
    });
    const printing = Array.from({ length: toPrint }, (_, printed): Partial<PrintRun> => ({ stage: 'printing', sent: toPrint, isHandedOver: true, printed }));
    const ends: Readonly<Record<string, Partial<PrintRun>[]>> = {
      sending: [],
      stopped: [printing[0]!, { stage: 'stopped', cause: 'printerStopped' }],
      lost: [printing[0]!, { stage: 'failed', failure: 'contactLost', printed: 1 }],
      unknown: [{ stage: 'unknown' }],
    };
    follow(ends[scenario ?? ''] ?? [{ stage: 'waiting', sent: toPrint, isHandedOver: true }, ...printing, { stage: 'completed', printed: toPrint }], 300);
    return { isStarted: true, obstacles: null, ignored: [] };
  };

  return {
    'documents.choose': () => {
      if (scenario === 'canceled') return { status: 'canceled', document: null, lockedId: null, name: '' };
      if (scenario === 'locked') return { status: 'locked', document: null, lockedId: 'locked', name: 'Contract.pdf' };
      return open(scenario === 'longName' ? `${'A very long name for a report, '.repeat(6)}final.pdf` : 'Report.pdf');
    },
    'documents.openDropped': ({ token }) => open(dropped.get(token)!),
    'documents.unlock': ({ lockedId, password }) => {
      if (password !== 'open') throw new BridgeError('error.wrongPassword');
      const name = lockedId === 'locked' ? 'Contract.pdf' : lockedId;
      return { status: 'opened', document: keep(name, [4]), lockedId: null, name };
    },
    'documents.join': ({ ids }) => {
      const parts = ids.map((id) => opened.get(id));
      if (!parts.every((part) => part !== undefined)) throw new BridgeError('error.documentGone');
      return keep(`${parts[0]!.name} + ${parts.length - 1}`, parts.flatMap((part) => part.lengths));
    },
    'documents.close': ({ id }) => {
      opened.delete(id);
      return {};
    },
    'print.offer': () => {
      if (scenario === 'noOffer') throw new BridgeError('error.noAnswer');
      return offer;
    },
    'print.preview': preview,
    // The first sheet has a picture, the second only text.
    'print.inkGain': ({ print: { choices }, sheet }) => ({ percent: choices.inkSaving === 'none' || isPhoto(choices) ? null : sheet === 1 ? 0 : choices.inkSaving === 'balanced' ? 24 : 41 }),
    'print.start': ({ print, ignoresWarnings }) => {
      const refusal = refuse(ignoresWarnings);
      if (refusal) return refusal;
      const planned = preview(print);
      const toPrint = planned.sheets.flatMap(({ front, back }) => (back ? [front, back] : [front])).length * print.choices.copies;
      return begin(opened.get(print.documentId)?.name ?? 'Report.pdf', print.printerId, toPrint, planned.pageCount * print.choices.copies);
    },
    'upkeep.testPage': ({ id, name, ignoresWarnings }) => refuse(ignoresWarnings) ?? begin(name, id, 1, 1),
    'print.cancel': () => {
      clearTimeout(timer);
      if (run) set({ ...run, stage: 'canceling' });
      follow([{ stage: 'canceled' }], 300);
      return {};
    },
    'print.read': () => ({ run }),
    'print.dismiss': () => {
      set(null);
      return {};
    },
  };
}
