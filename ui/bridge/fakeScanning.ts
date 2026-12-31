import { BridgeError } from './client';
import type { CropFrame, DeskState, EditableWord, FeederContent, PageDesk, PageEdit, ScanProblem, ScanRun, ScanSourceChoice, WorkDocument, WorkPage } from './contract.generated';
import type { Handlers, Send } from './fakeCore';
import type { FakeDocuments } from './fakePrinting';

type ScanningHandlers = Pick<Handlers, Extract<keyof Handlers, `scan.${string}` | `pages.${string}` | `saveFolder.${string}` | `unfinished.${string}`>>;

const width = 595;
const height = 842;
const whole: CropFrame = { left: 0, top: 0, width: 1, height: 1 };

const sentence = ['Meeting', 'with', 'Paul', 'Martin', 'on', 'Monday', '12', 'March'];
const fonts = ['Arial', 'Georgia', 'Times New Roman'];
const letter = 11;
const baseline = 222;

interface FakePage {
  id: number;
  words: string[];
  corrections: number;
  quarterTurns: number;
  crop: CropFrame | null;
  isBlank: boolean;
  isStuck: boolean;
  suggestion: CropFrame | null;
}

/** The words of a page one after the other, in points. */
function placed({ words }: FakePage) {
  let left = 70;
  return words.map((text, index) => {
    const width = text.length * letter;
    const word = { index, text, left, width };
    if (text) left += width + letter;
    return word;
  });
}

function wordsOf(page: FakePage): EditableWord[] {
  if (page.isBlank || page.quarterTurns !== 0) return [];
  const frame = page.crop ?? whole;
  return placed(page)
    .filter(({ text }) => text)
    .map(({ index, text, left, width: wide }) => ({
      index,
      text,
      left: (left / width - frame.left) / frame.width,
      top: ((baseline - 19) / height - frame.top) / frame.height,
      width: wide / width / frame.width,
      height: 24 / height / frame.height,
    }));
}

/** A page with its number, turned, and cut to the frame. */
function drawing(page: FakePage, frame: CropFrame, isAsScanned = false): string {
  const { id, quarterTurns, isBlank } = page;
  const isSideways = quarterTurns % 2 === 1;
  const [across, down] = isSideways ? [height, width] : [width, height];
  const lines = Array.from({ length: 14 }, (_, i) => `<path d="M70 ${250 + i * 36}h${i % 4 === 3 ? 240 : 450}" stroke="#999" stroke-width="5"/>`).join('');
  const written = placed(page)
    .map(({ text, left, width: wide }) => (text ? `<text x="${left}" y="${baseline}" textLength="${wide}" lengthAdjust="spacingAndGlyphs" font-family="Arial" font-size="20">${text.replaceAll('&', '&amp;').replaceAll('<', '&lt;')}</text>` : ''))
    .join('');
  const text = isBlank ? '' : `<text x="70" y="170" font-family="sans-serif" font-size="80" fill="#0b7fb0">${id}</text>${written}${lines}`;
  const turn = `translate(${across / 2} ${down / 2}) rotate(${quarterTurns * 90 + (isAsScanned ? 3 : 0)}) translate(${-width / 2} ${-height / 2})`;
  const box = [frame.left * across, frame.top * down, frame.width * across, frame.height * down];
  const svg = `<svg xmlns="http://www.w3.org/2000/svg" viewBox="${box.join(' ')}" width="${box[2]}" height="${box[3]}"><rect width="${across}" height="${down}" fill="#fff"/><g transform="${turn}">${text}</g></svg>`;
  return `data:image/svg+xml,${encodeURIComponent(svg)}`;
}

function describe(page: FakePage): WorkPage {
  const frame = page.crop ?? whole;
  const [across, down] = page.quarterTurns % 2 === 1 ? [height, width] : [width, height];
  return {
    id: page.id,
    thumbnail: drawing(page, frame),
    large: drawing(page, frame),
    whole: drawing(page, whole),
    original: page.isBlank ? null : drawing(page, whole, true),
    width: across * frame.width,
    height: down * frame.height,
    crop: page.crop,
    isStraightened: !page.isBlank,
    isBlank: page.isBlank,
    isStuck: page.isStuck,
    suggestion: page.suggestion,
    corrections: page.corrections,
    uncorrected: page.corrections === 0 ? null : drawing({ ...page, words: sentence }, frame),
  };
}

interface Step {
  edit: PageEdit;
  pages: FakePage[];
}

/** The pages of one desk, with what undoes and redoes. */
class FakeDesk {
  #desk: PageDesk;
  #send: Send;
  #id = 0;
  #name = '';
  #pages: FakePage[] | null = null;
  #past: Step[] = [];
  #future: Step[] = [];
  #isSaved = false;

  constructor(desk: PageDesk, send: Send) {
    this.#desk = desk;
    this.#send = send;
  }

  get state(): DeskState {
    if (!this.#pages) return { desk: this.#desk, document: null };
    const document: WorkDocument = {
      id: `${this.#desk}-${this.#id}`,
      name: this.#name,
      pages: this.#pages.map(describe),
      undo: this.#past.at(-1)?.edit ?? null,
      redo: this.#future.at(-1)?.edit ?? null,
      isSaved: this.#isSaved,
    };
    return { desk: this.#desk, document };
  }

  get pages(): FakePage[] {
    if (!this.#pages) throw new BridgeError('error.pagesGone');
    return this.#pages;
  }

  receive(name: string, page: FakePage) {
    if (!this.#pages) {
      this.#id++;
      this.#name = name;
      this.#pages = [];
    }
    this.#pages = [...this.#pages, page];
    this.#isSaved = false;
    this.#tell();
  }

  change(edit: PageEdit, change: (pages: FakePage[]) => FakePage[]) {
    this.#past.push({ edit, pages: this.pages });
    this.#future = [];
    this.#pages = change(this.pages);
    this.#isSaved = false;
    this.#tell();
    return {};
  }

  travel(isBack: boolean) {
    const [from, to] = isBack ? [this.#past, this.#future] : [this.#future, this.#past];
    const step = from.pop();
    if (step) {
      to.push({ edit: step.edit, pages: this.pages });
      this.#pages = step.pages;
      this.#isSaved = false;
      this.#tell();
    }
    return {};
  }

  markSaved() {
    this.#isSaved = true;
    this.#tell();
  }

  /** Pages that nothing was done to yet. */
  take(name: string, pages: FakePage[]) {
    this.#id++;
    this.#name = name;
    this.#pages = pages;
    this.#past = [];
    this.#future = [];
    this.#tell();
  }

  close() {
    this.#pages = null;
    this.#past = [];
    this.#future = [];
    this.#tell();
    return {};
  }

  #tell() {
    this.#send('pages.changed', this.state);
  }
}

/**
 * @param scenario "feeder": sheets wait there. "jam": the second one gets stuck. "blank": the second page is empty.
 * "worn": the second one gets stuck, as others did before. "stuck": the second sheet stopped moving while it was read.
 * "photo": a frame is suggested. "unfinished": a scan was left behind. "none": no scanner.
 * "noText": no language can be read. "textAdded": the same, until the user comes back to the window. "otherText": text is read in a language that is not the one of the user.
 */
export function fakeScanning(scenario: string | null, send: Send, documents: FakeDocuments = new Map()): ScanningHandlers {
  const desks: Record<PageDesk, FakeDesk> = { scan: new FakeDesk('scan', send), copy: new FakeDesk('copy', send), print: new FakeDesk('print', send) };
  /** The open document whose pages are on the desk of prints. */
  let taken: string | null = null;
  let made = 0;
  let run: ScanRun | null = null;
  const runs: Partial<Record<PageDesk, ScanRun>> = {};
  const isWorn = scenario === 'worn';
  let feeder: FeederContent = scenario === 'feeder' || scenario === 'jam' || isWorn || scenario === 'blank' || scenario === 'stuck' ? 'loaded' : 'empty';
  let isJammed = scenario === 'jam' || isWorn;
  const text = { wanted: 'en', used: scenario === 'noText' || scenario === 'textAdded' ? null : scenario === 'otherText' ? 'fr-FR' : 'en-US' };
  if (scenario === 'textAdded') window.addEventListener('focus', () => (text.used = 'en-US'), { once: true });
  let folder = 'Documents';
  let unfinished = scenario === 'unfinished' ? [{ id: 'left', name: 'Scan 27 December', pageCount: 2 }] : [];
  let count = 0;
  let pages = 0;

  const activity = () => ({ runs: Object.values(runs) });
  const set = (next: ScanRun) => {
    run = next;
    runs[next.desk] = next;
    send('scan.changed', activity());
  };
  const isActive = () => run !== null && (run.stage === 'scanning' || run.stage === 'stopping');
  const nextPage = (): FakePage => {
    const id = ++pages;
    return {
      id, words: sentence, corrections: 0, quarterTurns: 0, crop: null, isBlank: scenario === 'blank' && id === 2, isStuck: scenario === 'stuck' && id === 2,
      suggestion: scenario === 'photo' ? { left: 0.1, top: 0.1, width: 0.6, height: 0.4 } : null,
    };
  };

  const read = (id: string, name: string, left: number) =>
    setTimeout(() => {
      if (run?.id !== id) return;
      if (run.stage === 'stopping') return set({ ...run, stage: 'stopped' });
      if (isJammed && run.pagesRead === 1) {
        isJammed = false;
        return set({ ...run, stage: 'failed', problem: 'feederJam' satisfies ScanProblem, code: 'ScannerAdfJam', feederIncidents: isWorn ? 3 : 1 });
      }
      desks[run.desk].receive(name, nextPage());
      const isLast = left === 1;
      if (isLast && run.source !== 'glass') feeder = 'empty';
      set({ ...run, pagesRead: run.pagesRead + 1, stage: isLast ? 'done' : 'scanning' });
      if (!isLast) read(id, name, left - 1);
    }, 400);

  const chosen = (ids: readonly number[], change: (page: FakePage) => FakePage) => (all: FakePage[]) =>
    all.map((page) => (ids.includes(page.id) ? change(page) : page));

  return {
    'scan.offer': () => {
      if (scenario === 'none') throw new BridgeError('error.noScanner');
      const colors = ['color', 'gray'] as const;
      return {
        sources: [
          { source: 'glass', resolutions: [75, 100, 200, 300, 600, 1200], colors },
          { source: 'feeder', resolutions: [75, 100, 200, 300, 600], colors },
        ],
        defaults: { source: null, content: 'document', color: 'color', resolution: 300, size: 'automatic' },
      };
    },
    'scan.feeder': () => ({ content: feeder }),
    'scan.start': ({ desk, printerId, choices, documentName }) => {
      if (isActive()) throw new BridgeError('error.alreadyScanning');
      const source: ScanSourceChoice = choices.source ?? (feeder === 'loaded' ? 'feeder' : 'glass');
      const id = `scan-${++count}`;
      set({ id, desk, printerId, printerName: 'HP OfficeJet 5740', source, stage: 'scanning', pagesRead: 0, problem: null, code: null, feederIncidents: 0 });
      if (source !== 'glass' && feeder !== 'loaded') setTimeout(() => run && set({ ...run, stage: 'failed', problem: 'feederEmpty', code: 'ScannerAdfEmpty' }), 100);
      else read(id, documentName, source === 'glass' ? 1 : 3);
      return {};
    },
    'scan.stop': () => {
      if (run && isActive()) set({ ...run, stage: 'stopping' });
      return {};
    },
    'scan.read': activity,
    'scan.dismiss': ({ desk }) => {
      if (!(isActive() && run?.desk === desk) && runs[desk]) {
        delete runs[desk];
        send('scan.changed', activity());
      }
      return {};
    },
    'pages.read': ({ desk }) => desks[desk].state,
    'pages.turn': ({ desk, pages: ids, quarterTurns }) =>
      desks[desk].change('turn', chosen(ids, (page) => ({ ...page, crop: null, quarterTurns: (page.quarterTurns + quarterTurns + 4) % 4 }))),
    'pages.crop': ({ desk, pages: ids, frame }) => desks[desk].change('crop', chosen(ids, (page) => ({ ...page, crop: frame, suggestion: null }))),
    'pages.delete': ({ desk, pages: ids }) => desks[desk].change('delete', (all) => all.filter(({ id }) => !ids.includes(id))),
    'pages.move': ({ desk, pages: ids, before }) =>
      desks[desk].change('move', (all) => {
        const rest = all.filter(({ id }) => !ids.includes(id));
        const place = before === null ? rest.length : rest.findIndex(({ id }) => id === before);
        return rest.toSpliced(place, 0, ...all.filter(({ id }) => ids.includes(id)));
      }),
    'pages.undo': ({ desk }) => desks[desk].travel(true),
    'pages.redo': ({ desk }) => desks[desk].travel(false),
    'pages.close': ({ desk }) => desks[desk].close(),
    'pages.takeDocument': ({ id }) => {
      const document = documents.get(id);
      if (!document) throw new BridgeError('error.documentGone');
      if (id !== taken) desks.print.take(document.name, Array.from({ length: document.lengths.reduce((sum, each) => sum + each, 0) }, nextPage));
      taken = id;
      return desks.print.state;
    },
    'pages.toPrint': ({ desk }) => {
      if (desks[desk].pages.some((page) => page.words.includes('!!!'))) throw new BridgeError('error.pagesGone');
      const pageCount = desks[desk].pages.length;
      const { name } = desks[desk].state.document!;
      const id = `${desk}-made-${++made}`;
      documents.set(id, { name, lengths: [pageCount] });
      if (desk === 'print') taken = id;
      return { id, name, pageCount, isIncomplete: false, isSigned: false };
    },
    'pages.measure': ({ desk, quality, maximumBytes }) => {
      const usual = desks[desk].pages.length * { original: 2_400_000, standard: 800_000, small: 250_000 }[quality];
      const least = desks[desk].pages.length * 400_000;
      const bytes = maximumBytes === null ? usual : Math.min(usual, Math.max(maximumBytes, least));
      return { bytes, fits: maximumBytes === null || bytes <= maximumBytes };
    },
    'pages.textLanguages': () => text,
    'pages.words': ({ desk, page: id }) => {
      if (text.used === null) throw new BridgeError('error.textNotRead');
      const page = desks[desk].pages.find((p) => p.id === id);
      if (!page) throw new BridgeError('error.pagesGone');
      return { words: wordsOf(page), fonts };
    },
    'pages.correct': ({ desk, page: id, index, was, text: next, font }) => {
      if (desks[desk].pages.find((p) => p.id === id)?.words[index] !== was) throw new BridgeError('error.pageChanged');
      if (next === '???') throw new BridgeError('error.wordNotCorrected');
      desks[desk].change('correct', chosen([id], (page) => ({ ...page, words: page.words.with(index, next), corrections: page.corrections + 1 })));
      return { font: font ?? 'Arial', fits: next.length <= 16 };
    },
    'pages.save': ({ desk, name, format }) => {
      const extension = { pdf: 'pdf', searchablePdf: 'pdf', archivePdf: 'pdf', word: 'docx', openDocument: 'odt', plainText: 'txt', markdown: 'md', webPage: 'html', webLayout: 'html', epub: 'epub', jpeg: 'jpg', png: 'png', tiff: 'tif', slides: 'pptx', excel: 'xlsx', openSpreadsheet: 'ods', csv: 'csv', svg: 'svg' }[format];
      const isText = ['docx', 'odt', 'txt', 'md', 'html', 'epub', 'pptx', 'xlsx', 'ods', 'csv'].includes(extension);
      if ((format === 'searchablePdf' || isText) && text.used === null) throw new BridgeError('error.textNotRead');
      const files = format === 'jpeg' || format === 'png' || format === 'svg' ? desks[desk].pages.length : 1;
      desks[desk].markSaved();
      return { name: `${name}.${extension}`, folder, files, bytes: 2_400_000, fits: true, losesPassword: false };
    },
    'pages.showSaved': () => ({}),
    'saveFolder.read': () => ({ name: folder }),
    'saveFolder.choose': () => {
      folder = 'Factures';
      return { name: folder };
    },
    'unfinished.read': () => ({ scans: unfinished }),
    'unfinished.resume': ({ id }) => {
      const scan = unfinished.find((each) => each.id === id);
      if (!scan) throw new BridgeError('error.pagesGone');
      unfinished = [];
      for (let i = 0; i < scan.pageCount; i++) desks.scan.receive(scan.name, nextPage());
      return {};
    },
    'unfinished.discard': ({ id }) => {
      unfinished = unfinished.filter((each) => each.id !== id);
      return {};
    },
  };
}
