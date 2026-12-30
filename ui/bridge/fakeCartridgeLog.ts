import { BridgeError } from './client';
import type { CartridgeLog, CartridgeStay, LoggedCartridge } from './contract.generated';

const day = (month: number, date: number) => new Date(new Date().getFullYear(), month - 1, date, 12).getTime();
const euros = (amount: number) => ({ amount, currency: 'EUR' });

const stay = (since: number, until: number | null, pages: number | null, amount: number | null = null, more: Partial<CartridgeStay> = {}): CartridgeStay => ({
  since,
  until,
  pages,
  isFirst: false,
  isAtLeast: false,
  isUnsure: false,
  price: amount === null ? null : euros(amount),
  isPriceCarried: false,
  pageCost: amount !== null && pages !== null && until !== null ? amount / pages : null,
  ...more,
});
const first = { isFirst: true, isAtLeast: true };

const ink = (colors: readonly string[], stays: readonly CartridgeStay[]): LoggedCartridge => ({ cartridge: `ink${colors.join('')}`, name: '', kind: 'ink', colors, stays });
const black = ['#000000'];
const color = ['#00FFFF', '#FF00FF', '#FFFF00'];

const scenarios: Readonly<Record<string, readonly LoggedCartridge[]>> = {
  ready: [
    ink(black, [stay(day(11, 8), null, 68, 20), stay(day(6, 10), day(11, 8), 200, 20), stay(day(1, 3), day(6, 10), 210, null, first)]),
    ink(color, [stay(day(9, 2), null, 44), stay(day(1, 3), day(9, 2), 310, null, first)]),
  ],
  levelsEarly: [ink(black, [stay(day(12, 20), null, 12, null, first)]), ink(color, [stay(day(12, 20), null, 12, null, first)])],
  levelsUnknown: [],
  pagesUncounted: [ink(black, [stay(day(6, 10), null, null, 20), stay(day(1, 3), day(6, 10), null, null, first)])],
  cartridgeUnsure: [ink(black, [stay(day(11, 8), null, 30, 20, { isPriceCarried: true }), stay(day(3, 1), day(11, 8), 520, 20, { isUnsure: true, isAtLeast: true, pageCost: null }), stay(day(1, 3), day(3, 1), 90, null, first)])],
};

/** The cartridges that followed one another, in the stand-in core. */
export function fakeCartridgeLog(scenario: string | null) {
  let cartridges = scenarios[scenario ?? 'ready'] ?? scenarios.ready!;
  let openings = 0;
  let isOpening = false;
  const answer = (): CartridgeLog => ({ currency: 'EUR', countsPages: scenario !== 'pagesUncounted', since: cartridges[0]?.stays.at(-1)?.since ?? null, cartridges });
  return {
    read() {
      // The link reads the log first, then its screen does. In development, each opens twice in a row.
      if (!isOpening) {
        openings++;
        isOpening = true;
        setTimeout(() => (isOpening = false));
      }
      if (scenario === 'logUnread' && openings === 2) throw new BridgeError('error.unexpected');
      return answer();
    },
    setPrice(cartridge: string, since: number, amount: number | null): CartridgeLog {
      if (scenario === 'priceStuck') throw new BridgeError('error.storageFailed');
      const priced = (each: CartridgeStay) => stay(each.since, each.until, each.pages, amount, { isFirst: each.isFirst, isAtLeast: each.isAtLeast, isUnsure: each.isUnsure });
      cartridges = cartridges.map((each) => (each.cartridge === cartridge ? { ...each, stays: each.stays.map((old) => (old.since === since ? priced(old) : old)) } : each));
      return answer();
    },
  };
}
