import { BridgeError } from './client';
import type { PrinterCard, RefillableCartridge, RefillEstimate, RefillGuide } from './contract.generated';

const january2 = new Date(2027, 0, 2, 12).getTime();
const estimates: Readonly<Record<string, RefillEstimate>> = {
  refillFollowed: { at: january2, pagesSince: 60, pagesLeft: 140, isEnding: false },
  refillEnding: { at: january2, pagesSince: 180, pagesLeft: 20, isEnding: true },
  refillLost: { at: january2, pagesSince: null, pagesLeft: null, isEnding: false },
};

/** The refilled cartridges of the stand-in core. */
export function fakeRefills(scenario: string | null) {
  const noted = new Map<string, RefillEstimate>();
  const given = estimates[scenario ?? ''];
  if (given) noted.set('Ink#000000:0', given);

  const read = ({ health }: PrinterCard): RefillGuide => ({
    canCount: scenario !== 'refillUncounted',
    cartridges: health.supplies
      .filter(({ kind }) => kind === 'ink' || kind === 'toner')
      .map((supply): RefillableCartridge => {
        const key = `${supply.kind === 'ink' ? 'Ink' : 'Toner'}${supply.colors.join('')}:0`;
        const fullPages = supply.colors.length === 1 && scenario !== 'refillNew' ? 200 : null;
        return { supply, key, fullPages, estimate: noted.get(key) ?? null };
      }),
  });

  return {
    read(printer: PrinterCard): RefillGuide {
      if (scenario === 'refillSilent') throw new BridgeError('error.noAnswer');
      return read(printer);
    },
    ending(printer: PrinterCard): RefillGuide {
      const guide = read(printer);
      return { ...guide, cartridges: guide.cartridges.filter(({ estimate }) => estimate?.isEnding) };
    },
    note(printer: PrinterCard, key: string, isRefilled: boolean) {
      if (scenario === 'refillNew') throw new BridgeError('error.storageFailed');
      if (!isRefilled) noted.delete(key);
      else noted.set(key, { at: january2, pagesSince: 0, pagesLeft: read(printer).cartridges.find((cartridge) => cartridge.key === key)?.fullPages ?? null, isEnding: false });
      return {};
    },
  };
}
