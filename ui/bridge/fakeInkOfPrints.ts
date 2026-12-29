import type { InkOfPrints, MeasuredPrint } from './contract.generated';

const color = ['#00FFFF', '#FF00FF', '#FFFF00'];
const black = ['#000000'];

/** At that time, so many days ago. */
const at = (daysAgo: number, hour: number, minute: number) => {
  const date = new Date();
  date.setDate(date.getDate() - daysAgo);
  return date.setHours(hour, minute, 0, 0);
};

const prints = (): MeasuredPrint[] => [
  { at: at(0, 14, 32), pages: 12, cartridges: [{ colors: black, pagePercent: 81 }, { colors: color, pagePercent: 74 }] },
  { at: at(1, 18, 5), pages: 3, cartridges: [{ colors: black, pagePercent: 44 }, { colors: color, pagePercent: 38 }] },
  { at: at(1, 9, 12), pages: 1, cartridges: [{ colors: black, pagePercent: 19 }] },
];

/** What the stand-in core tells of the ink of each print. */
export function fakeInkOfPrints(scenario: string | null): InkOfPrints {
  switch (scenario) {
    case 'printsUncounted':
      return { countsInk: false, isMeasuring: false, unmeasured: 0, prints: [] };
    case 'printsNone':
      return { countsInk: true, isMeasuring: false, unmeasured: 0, prints: [] };
    case 'printsMeasuring':
      return { countsInk: true, isMeasuring: true, unmeasured: 0, prints: [] };
    default:
      return { countsInk: true, isMeasuring: false, unmeasured: 1, prints: prints() };
  }
}
