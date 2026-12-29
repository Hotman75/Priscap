import { expect, test } from 'vitest';
import type { PrinterCard, PrintOffer, PrintRun } from '../../bridge';
import { adaptTo, presetChoices, presetOf, withoutColorInk } from '../../app/print/choices';
import { describeRun } from '../../app/print/runWording';
import { paperName, paperTypeName, trayName } from '../../app/print/wording';
import { describeObstacle } from '../../app/printers/wording';
import { translator } from '../../locales/translate';

const t = translator('en');

const offer: PrintOffer = {
  papers: [
    { id: 'iso_a4_210x297mm', width: 210, height: 297 },
    { id: 'na_index-4x6_4x6in', width: 101.6, height: 152.4 },
  ],
  paperTypes: ['stationery', 'photographic-glossy'],
  trays: ['main'],
  colors: [{ color: 'color', proof: 'announced' }, { color: 'blackAndWhite', proof: 'announced' }],
  sides: ['oneSided', 'twoSidedLongEdge'],
  qualities: ['draft', 'normal'],
  mostCopies: 9,
  canPrintBorderless: true,
  pagesPerSheet: [1, 2],
  defaults: {
    paper: 'iso_a4_210x297mm', paperType: 'stationery', tray: null, color: 'color', sides: 'oneSided', quality: 'normal', copies: 1, isCollated: true,
    pages: '', pagesPerSheet: 1, orientation: 'automatic', scaling: 'shrinkToFit', scalePercent: 100, isBorderless: false, inkSaving: 'none',
  },
};

test('a preset is recognized, whatever the copies and pages', () => {
  const photo = { ...offer.defaults, ...presetChoices('photo', offer), copies: 3, pages: '2' };
  expect(photo.paper).toBe('na_index-4x6_4x6in');
  expect(presetOf(photo, offer)).toBe('photo');
  expect(presetOf({ ...photo, paper: 'iso_a4_210x297mm' }, offer)).toBeNull();
  expect(presetOf({ ...offer.defaults, copies: 2 }, offer)).toBe('everyday');
});

test('a preset that the printer cannot follow is not offered', () => {
  const plain = { ...offer, paperTypes: ['stationery'], qualities: ['normal'] } as PrintOffer;
  expect(presetChoices('photo', plain)).toBeNull();
  expect(presetChoices('draft', plain)).toBeNull();
});

test('another printer keeps only what it can do', () => {
  const previous = { ...offer.defaults, copies: 50, quality: 'high', color: 'blackInkOnly', tray: 'photo', pages: '1-2', paperType: 'photographic-glossy' } as const;
  expect(adaptTo(offer, previous)).toMatchObject({ copies: 9, quality: 'normal', color: 'color', tray: null, pages: '1-2', paperType: 'photographic-glossy' });
});

test('saving the color ink prefers the black cartridge alone', () => {
  expect(withoutColorInk(offer)).toBe('blackAndWhite');
  expect(withoutColorInk({ ...offer, colors: [...offer.colors, { color: 'blackInkOnly', proof: 'measured' }] })).toBe('blackInkOnly');
});

test.each([
  ['iso_a4_210x297mm', 210, 297, 'A4'],
  ['jis_b5_182x257mm', 182, 257, 'JIS B5'],
  ['na_letter_8.5x11in', 215.9, 279.4, 'Letter'],
  ['na_index-4x6_4x6in', 101.6, 152.4, t('paper.photo', { size: '10 × 15 cm' })],
  ['iso_dl_110x220mm', 110, 220, t('paper.envelope', { size: 'DL' })],
  ['na_number-10_4.125x9.5in', 104.8, 241.3, t('paper.envelope', { size: '105 × 241 mm' })],
  ['om_unheard-of_100x200mm', 100, 200, '100 × 200 mm'],
  ['strange', 100, 200, '100 × 200 mm'],
])('paper %s', (id, width, height, expected) => expect(paperName({ id, width, height }, t)).toBe(expected));

test('types and trays are named, even those of a vendor', () => {
  expect(paperTypeName('com.hp.brochure-matte', t)).toBe(t('paperType.brochureMatte'));
  expect(paperTypeName('com.hp.eco-smart_lite', t)).toBe('Eco smart lite');
  expect(trayName('tray-3', t)).toBe(t('tray.numbered', { number: '3' }));
  expect(trayName('by-pass-tray', t)).toBe(t('tray.byPass'));
});

const run: PrintRun = {
  id: 'r', documentName: 'a.pdf', printerId: 'p', printerName: 'P', stage: 'printing', sent: 4, toSend: 4, printed: 1, toPrint: 4, pagesToPrint: 4, isHandedOver: true, cause: null, failure: null, ignored: [],
};
const jammed = { health: { state: 'stopped', acceptsJobs: true, trays: [], supplies: [], causes: [{ kind: 'paperJam', severity: 'blocking', isCertain: true, subjects: [], canContinue: false, message: null }] } } as unknown as PrinterCard;

test('the page under way is told, and never one past the last', () => {
  expect(describeRun(run, undefined, t).title).toBe(t('print.run.progress', { number: '2', count: '4' }));
  expect(describeRun({ ...run, printed: 4 }, undefined, t).title).toBe(t('print.run.progress', { number: '4', count: '4' }));
});

test('a side that holds several pages, or none, is not called a page', () => {
  const two = { ...run, pagesToPrint: 7 };
  expect(describeRun(two, undefined, t).title).toBe(t('print.run.progress.sides', { number: '2', count: '4' }));
  expect(describeRun({ ...two, stage: 'failed', failure: 'contactLost' }, undefined, t).text).toContain(t('print.run.sidesOut', { count: '1' }));
  expect(describeRun({ ...two, stage: 'completed', printed: 4 }, undefined, t).text).toBe(`${t('print.pageCount.other', { count: '7' })}.`);
  expect(describeRun({ ...two, stage: 'completed', printed: 3 }, undefined, t).text).toBe(`${t('print.sideCount.other', { count: '3' })}.`);
});

test('the app has to stay open until the printer has everything', () => {
  expect(describeRun(run, undefined, t).text).toBe(t('print.run.mayClose'));
  expect(describeRun({ ...run, isHandedOver: false }, undefined, t).text).toBe(t('print.run.keepOpen'));
});

test('an empty tray that holds the print is not said to be replaced by another', () => {
  const tray = { name: '', state: 'empty', isForPhotos: false } as const;
  const health = { state: 'ready', acceptsJobs: true, supplies: [], trays: [tray, { ...tray, state: 'ready', isForPhotos: true }], causes: [] } as unknown as PrinterCard['health'];
  const cause = { kind: 'paperEmpty', severity: 'attention', isCertain: true, subjects: [0], canContinue: false, message: null } as const;
  expect(describeObstacle(cause, health, t).title).toBe(t('cause.paperEmpty'));
});

test('a stopped print tells what the printer complains of, or what it said of the document', () => {
  const stopped = { ...run, stage: 'stopped', cause: 'printerStopped' } as const;
  expect(describeRun(stopped, jammed, t).title).toBe(t('cause.paperJam'));
  expect(describeRun(stopped, undefined, t).text).toBe(t('job.printerStopped'));
});

test('a failure says how many pages came out', () => {
  const { text } = describeRun({ ...run, stage: 'failed', failure: 'contactLost' }, undefined, t);
  expect(text).toContain(t('printFailure.contactLost'));
  expect(text).toContain(t('print.run.pagesOut', { count: '1' }));
});

test('a remark about how the print ends does not worry the user while it runs', () => {
  const { text } = describeRun({ ...run, cause: 'hadProblems' }, undefined, t);
  expect(text).not.toBe(t('job.hadProblems'));
  expect(describeRun({ ...run, cause: 'waitsAtPrinter' }, undefined, t).text).toBe(t('job.waitsAtPrinter'));
});

test('a print that is done says how many pages the printer counted, or that they are worth a look', () => {
  const done = { ...run, stage: 'completed', printed: 3 } as const;
  expect(describeRun(done, undefined, t).text).toContain('3');
  expect(describeRun({ ...done, printed: 0 }, undefined, t).text).toBe('');
  expect(describeRun({ ...done, cause: 'interrupted' }, undefined, t).text).toBe(t('job.hadProblems'));
  expect(describeRun({ ...done, cause: 'waitsForTurn' }, undefined, t).text).toContain('3');
});
