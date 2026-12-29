import type { CartridgeCost, PageCosts } from './contract.generated';
import { BridgeError } from './client';

const cost = (kind: 'ink' | 'toner', colors: readonly string[], pages: number | null, amount: number | null = null): CartridgeCost => ({
  cartridge: `${kind}${colors.join('')}`,
  name: '',
  kind,
  colors,
  pages,
  price: amount === null ? null : { amount, currency: 'EUR' },
});

const color = ['#00FFFF', '#FF00FF', '#FFFF00'];
const black = ['#000000'];

const scenarios: Readonly<Record<string, readonly CartridgeCost[]>> = {
  ready: [cost('ink', color, 110), cost('ink', black, 200, 20)],
  levelsEarly: [cost('ink', color, null), cost('ink', black, null, 20)],
  levelsUnknown: [],
  pagesUncounted: [cost('ink', color, null), cost('ink', black, null, 20), { ...cost('ink', black, null), cartridge: 'inkSecondBlack' }],
  fourInks: [cost('toner', black, 1200, 64.9), cost('toner', ['#00FFFF'], 1000), cost('toner', ['#FF00FF'], 1000), cost('toner', ['#FFFF00'], null)],
};

/** What the pages cost, in the stand-in core. */
export function fakePageCosts(scenario: string | null) {
  let cartridges = scenarios[scenario ?? 'ready'] ?? scenarios.ready!;
  const read = (): PageCosts => ({ currency: 'EUR', countsPages: scenario !== 'pagesUncounted', cartridges });
  return {
    read,
    setPrice(cartridge: string, amount: number | null): PageCosts {
      if (scenario === 'priceStuck') throw new BridgeError('error.storageFailed');
      cartridges = cartridges.map((each) => (each.cartridge === cartridge ? { ...each, price: amount === null ? null : { amount, currency: 'EUR' } } : each));
      return read();
    },
  };
}
