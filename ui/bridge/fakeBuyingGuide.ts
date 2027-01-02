import { BridgeError } from './client';
import type { BuyingGuide, PrinterCard, PrinterSupply, SupplyChoice } from './contract.generated';

const references: Readonly<Record<string, string>> = { Black: 'HP 62XL', Color: 'HP 62' };
const toners: Readonly<Record<string, string>> = { '#000000': 'TN-243BK', '#00FFFF': 'TN-243C', '#FF00FF': 'TN-243M', '#FFFF00': 'TN-243Y' };
const drum: PrinterSupply = { name: 'Drum Unit', kind: 'drum', colors: [], percent: null, state: 'good' };
const january2 = new Date(2027, 0, 2, 12).getTime();

/** Which cartridges to buy, in the stand-in core. */
export function fakeBuyingGuide(scenario: string | null) {
  const noted = new Map<string, { reference: string; at: number }>();
  if (scenario === 'referencesNoted') {
    noted.set('ink#000000', { reference: 'PG-545', at: january2 });
    noted.set('ink#00FFFF#FF00FF#FFFF00', { reference: 'CL-546', at: january2 });
  }
  let reads = 0;

  const toldOf = ({ name, kind, colors }: PrinterSupply): string | null => {
    if (['referenceUnknown', 'referencesNoted', 'siteStuck'].includes(scenario ?? '')) return null;
    // In development, React opens each screen twice: the first two reads are the same visit.
    if (scenario === 'referenceUnread' && reads <= 2) return null;
    if (scenario === 'referenceHalfKnown' && name !== 'Color') return null;
    return kind === 'drum' ? 'DR-243CL' : kind === 'toner' ? (toners[colors[0]!] ?? null) : (references[name] ?? null);
  };
  const choiceOf = (supply: PrinterSupply): SupplyChoice => {
    const key = `${supply.kind}${supply.colors.join('')}`;
    if (scenario === 'referenceSubscribed' && supply.name === 'Color') return { supply, key, reference: null, notedAt: null, isSubscribed: true };
    const told = toldOf(supply);
    const own = told ? undefined : noted.get(key);
    return { supply, key, reference: told ?? own?.reference ?? null, notedAt: own?.at ?? null, isSubscribed: false };
  };

  return {
    read({ model, health }: PrinterCard): BuyingGuide {
      reads += 1;
      const [maker, ...rest] = (model ?? '').replace(' series', '').split(' ');
      return {
        cartridges: health.supplies.map(choiceOf),
        drums: scenario === 'fourInks' ? [choiceOf(drum)] : [],
        hasAnswered: scenario !== 'referenceUnread' || reads > 2,
        site: maker ? { maker, model: rest.join(' ') } : null,
      };
    },
    note(changes: readonly { key: string; reference: string | null }[]) {
      if (scenario === 'referenceHalfKnown') throw new BridgeError('error.storageFailed');
      for (const { key, reference } of changes) {
        if (reference) noted.set(key, { reference, at: january2 });
        else noted.delete(key);
      }
      return {};
    },
    openSite() {
      if (scenario === 'siteStuck') throw new BridgeError('error.siteNotOpened');
      return {};
    },
  };
}
