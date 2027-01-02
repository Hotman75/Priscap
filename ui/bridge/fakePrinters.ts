import { BridgeError } from './client';
import type { FoundPrinter, InkEstimate, InkWatch, HealthCause, PrinterCard, PrinterHealth, SentResult, SettingChangeResult } from './contract.generated';
import { fakeBuyingGuide } from './fakeBuyingGuide';
import { fakeRefills } from './fakeRefills';
import { fakeCartridgeLog } from './fakeCartridgeLog';
import { fakeCostComparison } from './fakeCostComparison';
import { fakeDeviceSettings } from './fakeDeviceSettings';
import { fakeInkOfPrints } from './fakeInkOfPrints';
import { fakeSentActions } from './fakeSentActions';
import { fakePageCosts } from './fakePageCosts';
import type { Handlers, Send } from './fakeCore';

type PrinterHandlers = Pick<Handlers, Extract<keyof Handlers, `printers.${string}` | `search.${string}`>>;

const trays: PrinterHealth['trays'] = [
  { name: 'Main', state: 'available', isForPhotos: false },
  { name: 'Photo', state: 'available', isForPhotos: true },
];

const ink = (color: number, black: number): PrinterHealth['supplies'] => [
  { name: 'Black', kind: 'ink', colors: ['#000000'], percent: black, state: black > 20 ? 'good' : 'low' },
  { name: 'Color', kind: 'ink', colors: ['#00FFFF', '#FF00FF', '#FFFF00'], percent: color, state: color > 20 ? 'good' : 'low' },
];

const health = (state: PrinterHealth['state'], causes: HealthCause[] = [], supplies = ink(70, 90)): PrinterHealth => ({ state, causes, trays, supplies, acceptsJobs: true });

const officeJet: PrinterCard = {
  id: 'one',
  name: 'HP Officejet 5740',
  model: 'HP Officejet 5740 series',
  address: '192.0.2.10',
  abilities: ['print', 'color', 'twoSided', 'borderless', 'scan', 'feeder', 'identify'],
  pictureUrl: null,
  health: health('ready'),
  hasInk: true,
  pause: null,
};

const laser: PrinterCard = {
  id: 'two',
  name: 'Brother HL-L2350DW',
  model: 'Brother HL-L2350DW series',
  address: '192.0.2.20',
  abilities: ['print', 'twoSided'],
  pictureUrl: null,
  health: { state: 'busy', causes: [], trays: [], supplies: [{ name: 'Toner', kind: 'toner', colors: ['#000000'], percent: null, state: 'good' }], acceptsJobs: true },
  hasInk: false,
  pause: null,
};

const one = (value: PrinterHealth): PrinterCard[] => [{ ...officeJet, health: value }];

const stoppedBy = (kind: HealthCause['kind']): PrinterHealth =>
  health('stopped', [{ kind, severity: 'blocking', isCertain: true, subjects: [], canContinue: false, message: null }]);

/** Chosen in the address of the page: `?printers=inkLow`. */
const scenarios: Readonly<Record<string, () => PrinterCard[]>> = {
  none: () => [],
  nothingFound: () => [],
  ready: () => one(health('ready')),
  several: () => [officeJet, laser],
  moved: () => one(health('ready')),
  unreachable: () => one({ ...health('unreachable'), trays: [], supplies: [] }),
  inkLow: () => one(health('ready', [{ kind: 'supplyLow', severity: 'attention', isCertain: true, subjects: [1], canContinue: false, message: null }], ink(10, 90))),
  refusing: () => one({ ...health('ready'), acceptsJobs: false }),
  photoTrayEmpty: () => one(health('ready', [{ kind: 'paperEmpty', severity: 'information', isCertain: true, subjects: [1], canContinue: false, message: null }])),
  inkToConfirm: () => one(health('stopped', [{ kind: 'supplyToConfirm', severity: 'blocking', isCertain: true, subjects: [1], canContinue: false, message: null }], ink(10, 90))),
  inkToContinue: () => one(health('stopped', [{ kind: 'supplyToConfirm', severity: 'blocking', isCertain: true, subjects: [1], canContinue: true, message: null }], ink(10, 90))),
  inkStuck: () => one(health('stopped', [{ kind: 'supplyToConfirm', severity: 'blocking', isCertain: true, subjects: [1], canContinue: true, message: null }], ink(10, 90))),
  paperEmpty: () => one(health('stopped', [{ kind: 'paperEmpty', severity: 'blocking', isCertain: true, subjects: [0], canContinue: false, message: null }])),
  paperAdded: () => one(health('stopped', [{ kind: 'paperEmpty', severity: 'blocking', isCertain: true, subjects: [0], canContinue: false, message: null }])),
  feedFailure: () => one(stoppedBy('feedFailure')),
  feedFailureAndEmpty: () => one({ ...stoppedBy('feedFailure'), causes: [...stoppedBy('feedFailure').causes, ...stoppedBy('paperEmpty').causes] }),
  paperJam: () => one(stoppedBy('paperJam')),
  jamCleared: () => one(stoppedBy('paperJam')),
  feederBlocked: () => one(health('ready', [{ ...stoppedBy('scanFeederBlocked').causes[0]!, severity: 'attention' }])),
  longMessage: () =>
    one(health('stopped', [{ kind: 'other', severity: 'blocking', isCertain: false, subjects: [], canContinue: false, message: `http://device.example/${'0123456789'.repeat(17)}` }])),
  unknownMessage: () =>
    one(health('stopped', [{ kind: 'other', severity: 'blocking', isCertain: false, subjects: [], canContinue: false, message: 'Waste ink pad near end of life' }])),
  longPause: () => [{ ...officeJet, pause: { days: 47, isRead: false } }],
  referenceUnknown: () => one(health('ready', [], ink(10, 90))),
  referenceUnread: () => one(health('ready', [], ink(10, 90))),
  referencesNoted: () => [{ ...officeJet, name: 'Canon TS3350', model: 'Canon PIXMA TS3350 series', health: health('ready', [], ink(10, 90)) }],
  siteStuck: () => one(health('ready')),
  referenceSubscribed: () => one(health('ready')),
  referenceHalfKnown: () => one(health('ready', [], ink(10, 5))),
  referencesKnown: () => one(health('ready', [], ink(10, 5))),
  levelsUnknown: () => [{ ...officeJet, health: health('ready', [], []), hasInk: null }],
  inkCauses: () => one(health('ready')),
  inkTurnedOn: () => one(health('ready')),
  reminderStuck: () => one(health('ready')),
  priceStuck: () => one(health('ready')),
  reminderAlone: () => one(health('ready')),
  levelsWatched: () => one(health('ready')),
  levelsEarly: () => one(health('ready')),
  levelsCompared: () => one(health('ready')),
  countersSilent: () => one(health('ready')),
  refillUnknown: () => one(health('ready', [], [{ ...ink(70, 90)[0]!, percent: null, state: 'unknown' }, ink(70, 90)[1]!])),
  refillFollowed: () => one(health('ready', [], [{ ...ink(70, 90)[0]!, percent: null, state: 'unknown' }, ink(70, 90)[1]!])),
  refillEnding: () => one(health('ready', [], [{ ...ink(70, 90)[0]!, percent: null, state: 'unknown' }, ink(70, 90)[1]!])),
  refillLost: () => one(health('ready', [], [{ ...ink(70, 90)[0]!, percent: null, state: 'unknown' }, ink(70, 90)[1]!])),
  refillNew: () => one(health('ready', [], [{ ...ink(70, 90)[0]!, percent: null, state: 'unknown' }, ink(70, 90)[1]!])),
  refillUncounted: () => one(health('ready', [], [{ ...ink(70, 90)[0]!, percent: null, state: 'unknown' }, ink(70, 90)[1]!])),
  refillSilent: () => one(health('ready', [], [{ ...ink(70, 90)[0]!, percent: null, state: 'unknown' }, ink(70, 90)[1]!])),
  cartridgeRefused: () => one(health('stopped', [{ kind: 'supplyMissing', severity: 'blocking', isCertain: true, subjects: [], canContinue: false, message: null }])),
  colorEmpty: () => one(health('ready', [{ kind: 'supplyEmpty', severity: 'attention', isCertain: true, subjects: [1], canContinue: false, message: null }], [ink(70, 90)[0]!, { ...ink(70, 90)[1]!, percent: 0, state: 'empty' }])),
  tonerEmpty: () => [{ ...laser, health: { ...health('stopped', [{ kind: 'supplyEmpty', severity: 'blocking', isCertain: true, subjects: [0], canContinue: false, message: null }]), supplies: [{ ...laser.health.supplies[0]!, state: 'empty' }] } }],
  blackInk: () => one(health('ready', [], [ink(70, 90)[0]!])),
  tonerLow: () => [{ ...laser, model: 'Example Laser 200', health: { ...health('ready'), supplies: [{ ...laser.health.supplies[0]!, state: 'low' }] } }],
  fourInks: () => [
    {
      ...laser,
      health: {
        ...health('ready'),
        supplies: (['#000000', '#00FFFF', '#FF00FF', '#FFFF00'] as const).map((color, i) => ({ name: '', kind: 'toner', colors: [color], percent: 80 - i * 20, state: 'good' })),
      },
    },
  ],
};

const watches: Readonly<Record<string, InkWatch>> = {
  inkCauses: {
    days: 34,
    daysLeft: 0,
    pages: 41,
    causes: [
      { cause: 'printAfterRest', percent: 46 },
      { cause: 'turnedOn', percent: 21 },
      { cause: 'print', percent: 14 },
      { cause: 'lowInk', percent: 8 },
      { cause: 'unseen', percent: 11 },
    ],
    tip: { cause: 'printAfterRest', percent: 46, days: 10 },
    reminderDays: null,
  },
  inkTurnedOn: { days: 60, daysLeft: 0, pages: 12, causes: [{ cause: 'turnedOn', percent: 100 }], tip: { cause: 'turnedOn', percent: 100, days: null }, reminderDays: null },
  reminderStuck: { days: 40, daysLeft: 0, pages: 20, causes: [{ cause: 'printAfterRest', percent: 60 }], tip: { cause: 'printAfterRest', percent: 60, days: 10 }, reminderDays: 6 },
  reminderAlone: { days: 40, daysLeft: 0, pages: 20, causes: [{ cause: 'print', percent: 60 }], tip: null, reminderDays: 6 },
};

/** For a printer that does not count the ink of its cleanings. */
const estimates: Readonly<Record<string, InkEstimate>> = {
  levelsWatched: { daysLeft: 18, cartridges: [] },
  levelsEarly: { daysLeft: 0, cartridges: [] },
  levelsCompared: { daysLeft: 0, cartridges: [{ colors: ['#00FFFF', '#FF00FF', '#FFFF00'], upkeepPercent: 38 }, { colors: ['#000000'], upkeepPercent: 0 }] },
};

/** One that is not offered is never sent. */
const sentResults: Record<Exclude<SettingChangeResult, 'notOffered'>, SentResult> = { changed: 'accepted', changedWithOthers: 'acceptedWithOtherChanges', notTaken: 'notTaken', unverified: 'unknown' };

/** The printers of the stand-in core. */
export function fakePrinters(scenario: string | null, send: Send): PrinterHandlers {
  let watch: InkWatch = watches[scenario ?? ''] ?? { days: 9, daysLeft: 21, pages: 4, causes: [], tip: null, reminderDays: null };
  const costs = fakePageCosts(scenario);
  const buying = fakeBuyingGuide(scenario);
  const refills = fakeRefills(scenario);
  const log = fakeCartridgeLog(scenario);
  const comparison = fakeCostComparison(scenario);
  const sent = fakeSentActions(scenario);
  const settings = fakeDeviceSettings(scenario);
  let printers = (scenarios[scenario ?? 'ready'] ?? scenarios.ready!)();
  let selectedId = printers[0]?.id ?? null;
  let timer: ReturnType<typeof setTimeout> | undefined;
  let found: FoundPrinter[] = [];
  // In development, React opens each screen twice: the first two reads are the same visit.
  let referenceReads = 0;
  let paperLooks = 0;
  const referenceOf = (name: string): string | null => {
    const isGiven = scenario === 'referenceHalfKnown' ? name === 'Color' : scenario === 'referenceUnread' ? referenceReads > 2 : scenario !== 'referenceUnknown';
    return isGiven ? { Black: 'HP 62XL', Color: 'HP 62' }[name] ?? null : null;
  };
  const network = scenario === 'nothingFound' ? [] : [officeJet, laser];

  const read = () => ({ printers, selectedId });
  const change = (next: PrinterCard[], selected = selectedId) => {
    printers = next;
    selectedId = next.some(({ id }) => id === selected) ? selected : (next[0]?.id ?? null);
    send('printers.changed', read());
    return {};
  };
  const update = (id: string, part: Partial<PrinterCard>) => change(printers.map((printer) => (printer.id === id ? { ...printer, ...part } : printer)));
  const add = (printer: PrinterCard) => {
    change([...printers.filter(({ id }) => id !== printer.id), printer], printer.id);
    return { id: printer.id };
  };
  const seen = () => network.map(({ id, name, abilities }) => ({ id, name, canPrint: true, canScan: abilities.includes('scan'), isKept: printers.some((kept) => kept.id === id) }));

  if (scenario === 'moved') setTimeout(() => send('printers.foundAgain', { id: officeJet.id }), 300);

  return {
    'printers.read': read,
    'printers.select': ({ id }) => change(printers, id),
    'printers.refresh': ({ id }) => {
      // The window looks by itself when it opens, twice in development. Each request of the user looks twice: the second one sees the paper.
      if (scenario === 'paperAdded' && ++paperLooks === 5) return update(id, { health: health('busy') });
      if (scenario === 'jamCleared' && ++paperLooks === 5) return update(id, { health: health('ready') });
      return change(printers);
    },
    'printers.examine': () => ({}),
    'printers.identify': () => ({}),
    'printers.continue': ({ id }) => {
      const goesOn = { health: health('ready', [{ kind: 'supplyLow', severity: 'attention', isCertain: true, subjects: [1], canContinue: false, message: null }], ink(10, 90)) };
      if (scenario === 'inkStuck') {
        // Somebody confirms on the printer itself, a little later.
        timer = setTimeout(() => update(id, goesOn), 5000);
        sent.add('notResumed');
        throw new BridgeError('error.cannotContinue');
      }
      sent.add('accepted');
      return update(id, goesOn);
    },
    'printers.rename': ({ id, name }) => update(id, { name }),
    'printers.remove': ({ id }) => change(printers.filter((printer) => printer.id !== id)),
    'printers.markPauseRead': ({ id }) => update(id, { pause: null }),
    'printers.remindOfPauses': ({ days }) => {
      if (scenario === 'reminderStuck') throw new BridgeError('error.storageFailed');
      watch = { ...watch, reminderDays: days };
      return {};
    },
    'printers.sent': ({ id }) => (id === officeJet.id ? sent.read() : { actions: [] }),
    'printers.settings': ({ id }) => settings.read(id === officeJet.id),
    'printers.setSleep': ({ minutes }) => {
      const change = settings.setSleep(minutes);
      if (change.result !== 'notOffered' && change.before !== minutes) sent.addSleep(minutes, sentResults[change.result]);
      return change;
    },
    'printers.setKeySound': ({ level }) => {
      const change = settings.setKeySound(level);
      if (change.result !== 'notOffered' && change.before !== level) sent.addKeySound(level, sentResults[change.result]);
      return change;
    },
    'printers.setScreenLanguage': ({ language }) => {
      const change = settings.setLanguage(language);
      if (change.result !== 'notOffered' && change.before !== language) sent.addLanguage(language, sentResults[change.result]);
      return change;
    },
    'printers.inkUse': ({ id }) => {
      if (scenario === 'countersSilent') throw new BridgeError('error.noAnswer');
      if (id !== officeJet.id) return { cartridges: [], watch: null, estimate: null };
      const estimate = estimates[scenario ?? ''];
      if (estimate) return { cartridges: [], watch: null, estimate };
      return { watch, estimate: null, cartridges: [{ colors: ['#00FFFF', '#FF00FF', '#FFFF00'], upkeepPercent: 52 }, { colors: ['#000000'], upkeepPercent: 35 }] };
    },
    'printers.inkOfPrints': ({ id }) => fakeInkOfPrints(id === officeJet.id ? scenario : 'printsUncounted'),
    'printers.supplyReferences': ({ id }) => {
      referenceReads += 1;
      const low = printers.find((printer) => printer.id === id)!.health.supplies.filter(({ state }) => state === 'low');
      return { toBuy: low.map((supply) => ({ supply, reference: referenceOf(supply.name) })), hasAnswered: scenario !== 'referenceUnread' || referenceReads > 2 };
    },
    'printers.buyingGuide': ({ id }) => buying.read(printers.find((printer) => printer.id === id)!),
    'printers.noteReferences': ({ references }) => buying.note(references),
    'printers.refills': ({ id }) => refills.read(printers.find((printer) => printer.id === id)!),
    'printers.endingRefills': ({ id }) => refills.ending(printers.find((printer) => printer.id === id)!),
    'printers.noteRefill': ({ id, key, isRefilled }) => refills.note(printers.find((printer) => printer.id === id)!, key, isRefilled),
    'printers.openMakerSite': buying.openSite,
    'printers.pageCosts': costs.read,
    'printers.setCartridgePrice': ({ cartridge, amount }) => costs.setPrice(cartridge, amount),
    'printers.cartridgeLog': log.read,
    'printers.setStayPrice': ({ cartridge, since, amount }) => log.setPrice(cartridge, since, amount),
    'printers.costComparison': comparison.read,
    'printers.setCostOffers': ({ offers }) => comparison.setOffers(offers),
    'printers.addFound': ({ id }) => add(network.find((printer) => printer.id === id)!),
    'printers.addAt': ({ address }) => {
      if (!/^[\d.]+$/.test(address)) throw new BridgeError('error.addressInvalid');
      if (address !== officeJet.address) throw new BridgeError('error.noAnswer');
      return add(officeJet);
    },
    'search.start': ({ isWide }) => {
      clearTimeout(timer);
      found = [];
      send('search.changed', { isRunning: true, isWide, found });
      timer = setTimeout(() => {
        found = seen();
        send('search.changed', { isRunning: false, isWide, found });
      }, 600);
      return {};
    },
    'search.stop': () => {
      clearTimeout(timer);
      return {};
    },
    'search.read': () => ({ isRunning: false, isWide: false, found }),
  };
}
