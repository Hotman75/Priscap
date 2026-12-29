import { BridgeError } from './client';
import type { CostComparison, CostComparisonState, CostOffers, MonthlySpending } from './contract.generated';

const spending: MonthlySpending = {
  perMonth: 10,
  pagesPerMonth: 40,
  perPage: 0.25,
  shares: [
    { cartridge: 'inkblack', name: '', kind: 'ink', colors: ['#000000'], perPage: 0.1 },
    { cartridge: 'inkcolor', name: '', kind: 'ink', colors: ['#00FFFF', '#FF00FF', '#FFFF00'], perPage: 0.15 },
  ],
};

const none: CostOffers = { planPrice: null, planPages: null, tankPrice: null, tankPageCost: null };
const offers: Readonly<Record<string, CostOffers>> = {
  costsEmpty: none,
  costsWorse: { planPrice: 13, planPages: 100, tankPrice: 1500, tankPageCost: 0.005 },
  costsPlanSmall: { planPrice: 2, planPages: 30, tankPrice: 250, tankPageCost: 0.3 },
};
const states: Readonly<Record<string, CostComparisonState>> = { levelsEarly: 'early', levelsUnknown: 'unmeasured', pagesUncounted: 'unmeasured', costsUnpriced: 'unpriced', costsLevelsHigh: 'levelsTooHigh' };

/** What the cartridges cost next to other offers, in the stand-in core. */
export function fakeCostComparison(scenario: string | null) {
  const state = states[scenario ?? ''] ?? 'ready';
  let typed = offers[scenario ?? ''] ?? { planPrice: 5, planPages: 50, tankPrice: 250, tankPageCost: 0.02 };

  const read = (): CostComparison => {
    const base = { currency: 'EUR', state, since: new Date(new Date().getFullYear(), 11, 20, 12).getTime(), offers: typed };
    if (state !== 'ready') return { ...base, spending: null, plan: null, tank: null };
    const { planPrice, planPages, tankPrice, tankPageCost } = typed;
    const saved = tankPageCost === null ? 0 : (spending.perPage - tankPageCost) * spending.pagesPerMonth;
    const months = tankPrice === null || saved <= 0 ? null : Math.ceil(tankPrice / saved);
    return {
      ...base,
      spending,
      plan: planPrice === null || planPages === null ? null : { missingPages: Math.max(0, spending.pagesPerMonth - planPages), savedPerMonth: spending.perMonth - planPrice },
      tank: tankPrice === null || tankPageCost === null ? null : { isInkCheaper: saved > 0, months: months !== null && months <= 120 ? months : null },
    };
  };
  return {
    read,
    setOffers(changed: CostOffers) {
      if (scenario === 'priceStuck') throw new BridgeError('error.storageFailed');
      typed = changed;
      return read();
    },
  };
}
