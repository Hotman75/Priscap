import { BridgeError } from './client';
import type { DocumentChoice, PrintChoices, PrintOffer, PrintRequest, PrintRun } from './contract.generated';
import type { Handlers, Send } from './fakeCore';

type PrintingHandlers = Pick<Handlers, Extract<keyof Handlers, `documents.${string}` | `print.${string}`>>;

const pageCount = 4;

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

function pagesOf(text: string): number[] {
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

/** The documents and the prints of the stand-in core. `?print=` chooses what goes wrong. */
export function fakePrinting(scenario: string | null, dropped: ReadonlyMap<string, string>, send: Send): PrintingHandlers {
  let nextId = 1;
  let run: PrintRun | null = null;
  let timer: ReturnType<typeof setTimeout> | undefined;

  const open = (name: string): DocumentChoice => {
    if (/\.(docx?|zip)$/.test(name)) throw new BridgeError('error.documentUnsupported');
    return { status: 'opened', document: { id: `document-${nextId++}`, name, pageCount, isIncomplete: scenario === 'incomplete' }, lockedId: null, name };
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

  const preview = ({ choices }: PrintRequest) => {
    const pages = pagesOf(choices.pages);
    const { width, height } = offer.papers.find(({ id }) => id === choices.paper)!;
    const isTwoSided = choices.sides !== 'oneSided' && !isPhoto(choices);
    const sides = groups(pages, choices.pagesPerSheet);
    const draw = (side: number[]) => drawing(choices, side, width, height);
    return {
      sheetWidth: width,
      sheetHeight: height,
      sheets: groups(sides, isTwoSided ? 2 : 1).map(([front, back]) => ({ front: draw(front!), back: back ? draw(back) : null, isSideways: choices.orientation === 'landscape' })),
      pageCount: pages.length,
      adapted: isPhoto(choices) && choices.sides !== 'oneSided' ? (['sides'] as const) : [],
      colorProof: offer.colors.find(({ color }) => color === choices.color)!.proof,
    };
  };

  return {
    'documents.choose': () => {
      if (scenario === 'canceled') return { status: 'canceled', document: null, lockedId: null, name: '' };
      if (scenario === 'locked') return { status: 'locked', document: null, lockedId: 'locked', name: 'Contract.pdf' };
      return open(scenario === 'longName' ? `${'A very long name for a report, '.repeat(6)}final.pdf` : 'Report.pdf');
    },
    'documents.openDropped': ({ token }) => open(dropped.get(token)!),
    'documents.unlock': ({ password }) => {
      if (password !== 'open') throw new BridgeError('error.wrongPassword');
      return open('Contract.pdf');
    },
    'documents.close': () => ({}),
    'print.offer': () => {
      if (scenario === 'noOffer') throw new BridgeError('error.noAnswer');
      return offer;
    },
    'print.preview': preview,
    'print.start': ({ print, ignoresWarnings }) => {
      if (scenario === 'refused') throw new BridgeError('error.printRefused');
      if (scenario === 'noPaper' && !ignoresWarnings) {
        return {
          isStarted: false,
          obstacles: {
            state: 'stopped', acceptsJobs: true, supplies: [],
            causes: [{ kind: 'paperEmpty', severity: 'blocking', isCertain: true, subjects: [0] }],
            trays: [{ name: 'Main', state: 'empty', isForPhotos: false }],
          },
          ignored: ['quality'],
        };
      }
      const planned = preview(print);
      const toPrint = planned.sheets.flatMap(({ front, back }) => (back ? [front, back] : [front])).length * print.choices.copies;
      clearTimeout(timer);
      set({
        id: `run-${nextId++}`, documentName: 'Report.pdf', printerId: print.printerId, printerName: 'HP Officejet 5740',
        stage: 'sending', sent: 0, toSend: toPrint, printed: 0, toPrint, pagesToPrint: planned.pageCount * print.choices.copies, isHandedOver: false, cause: null, failure: null, ignored: [],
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
    },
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
