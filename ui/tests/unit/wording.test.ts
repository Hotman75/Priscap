import { expect, test } from 'vitest';
import { describeCause, describePrinter, needsHelp, otherNotes, shortStatus, supplyName } from '../../app/printers/wording';
import type { HealthCause, PrinterCard, PrinterHealth } from '../../bridge';
import { translator } from '../../locales/translate';

const t = translator('en');
const trays: PrinterHealth['trays'] = [
  { name: 'Main', state: 'available', isForPhotos: false },
  { name: 'Photo', state: 'empty', isForPhotos: true },
];
const supplies: PrinterHealth['supplies'] = [
  { name: 'K', kind: 'ink', colors: ['#000000'], percent: 90, state: 'good' },
  { name: 'Tri', kind: 'ink', colors: ['#00FFFF', '#FF00FF', '#FFFF00'], percent: 5, state: 'low' },
  { name: 'Light Gray', kind: 'ink', colors: ['#C0C0C0'], percent: 5, state: 'low' },
];
const cause = (part: Partial<HealthCause>): HealthCause => ({ kind: 'paperEmpty', severity: 'blocking', isCertain: true, subjects: [], canContinue: false, ...part });
const health = (state: PrinterHealth['state'], ...causes: HealthCause[]): PrinterHealth => ({ state, causes, trays, supplies, acceptsJobs: true });
const printer = (value: PrinterHealth): PrinterCard => ({ id: '1', name: 'X', model: null, address: null, abilities: [], pictureUrl: null, hasInk: null, pause: null, health: value });

test('a cause that stops the printer is the title', () => {
  const stopped = health('stopped', cause({ kind: 'paperJam' }));
  expect(describePrinter(printer(stopped), t).title).toBe('Paper is jammed.');
  expect(shortStatus(stopped, t)).toBe('Paper jam');
});

test('a cause is not repeated for a printer that no longer answers', () => {
  const gone = health('unreachable', cause({ kind: 'paperJam' }));
  expect(describePrinter(printer(gone), t).title).toBe('Your X is not responding.');
  expect(shortStatus(gone, t)).toBe('Not responding');
});

test('low ink does not stop a ready printer', () => {
  const low = health('ready', cause({ kind: 'supplyLow', severity: 'attention', subjects: [1, 2] }));
  expect(describePrinter(printer(low), t)).toEqual({ title: 'Your X is ready.', text: 'A cartridge is almost empty: color, Light Gray.' });
  expect(shortStatus(low, t)).toBe('Ready');
});

test('a ready printer that refuses documents is not said to be ready', () => {
  const refusing = { ...health('ready'), acceptsJobs: false };
  expect(describePrinter(printer(refusing), t).title).toBe('Your X is refusing documents.');
  expect([shortStatus(refusing, t), needsHelp(refusing)]).toEqual(['Refusing documents', true]);
});

test('every other cause is told once, and none for a printer that no longer answers', () => {
  const causes = [
    cause({ kind: 'supplyLow', severity: 'attention', subjects: [1] }),
    cause({ kind: 'wasteAlmostFull', severity: 'attention' }),
    cause({ kind: 'other', severity: 'information' }),
    cause({ kind: 'other', severity: 'information' }),
  ];
  const kinds = (state: PrinterHealth['state'], ...more: HealthCause[]) => otherNotes(health(state, ...more, ...causes), t).map((note) => note.cause.kind);
  expect(kinds('ready')).toEqual(['wasteAlmostFull', 'other']);
  expect(kinds('busy')).toEqual(['supplyLow', 'wasteAlmostFull', 'other']);
  expect(kinds('stopped', cause({ kind: 'paperJam' }))).toEqual(['supplyLow', 'wasteAlmostFull', 'other']);
  expect(kinds('unreachable')).toEqual([]);
});

test('a cartridge without a name leaves no colon behind', () => {
  expect(describeCause(cause({ kind: 'supplyLow' }), health('ready'), t).title).toBe('A cartridge is almost empty.');
  expect(describeCause(cause({ kind: 'supplyToConfirm' }), health('stopped'), t).title).toBe('The printer is waiting for your OK. Cartridge almost empty.');
  // Away from the printer's own page, the text sends there.
  expect(describeCause(cause({ kind: 'supplyToConfirm', canContinue: true }), health('stopped'), t).text).toBe(t('cause.supplyToConfirm.elsewhere'));
  expect(describeCause(cause({ kind: 'supplyLow' }), health('ready'), translator('fr')).title).toBe('Cartouche presque vide.');
});

test('an empty tray is only a lack of paper when it stops the printer', () => {
  const title = (part: Partial<HealthCause>) => describeCause(cause(part), health('ready'), t).title;
  expect(title({ subjects: [1] })).toBe('It can’t find any paper.');
  expect(title({ subjects: [1], severity: 'information' })).toBe('The photo tray is empty.');
  expect(title({ subjects: [0], severity: 'information' })).toBe('One of the trays is empty.');
});

test('an empty photo tray and very low ink leave the printer ready, each one told once', () => {
  const both = health(
    'ready',
    cause({ kind: 'supplyLow', severity: 'attention', subjects: [1] }),
    cause({ severity: 'information', subjects: [1] }),
  );
  expect(describePrinter(printer(both), t)).toEqual({ title: 'Your X is ready.', text: 'A cartridge is almost empty: color.' });
  expect(otherNotes(both, t).map(({ title }) => title)).toEqual(['The photo tray is empty.']);
  expect([shortStatus(both, t), needsHelp(both)]).toEqual(['Ready', false]);
});

test('what is not certain is said to be so', () => {
  expect(describeCause(cause({ isCertain: false }), health('stopped'), t).text).toContain('may be wrong');
});

test('a color without a name of ours keeps the one of the printer', () => {
  expect(supplies.map((supply) => supplyName(supply, t))).toEqual(['Black', 'Color', 'Light Gray']);
});
