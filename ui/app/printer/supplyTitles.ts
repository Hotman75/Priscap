import type { PrinterSupply, SupplyChoice } from '../../bridge';
import { numbered } from './costWording';

/** The title of each cartridge, by key. Two that would read alike get the name that the printer gives them, otherwise a number. */
export function supplyTitles(choices: readonly Pick<SupplyChoice, 'key' | 'supply'>[], titleOf: (supply: PrinterSupply) => string): ReadonlyMap<string, string> {
  const named = choices.map(({ supply }) => ({ title: titleOf(supply), name: supply.name }));
  const titles = named.map(({ title, name }) => {
    const alike = named.filter((other) => other.title === title);
    const isTold = alike.length > 1 && name !== '' && alike.filter((other) => other.name === name).length === 1;
    return isTold && name !== title ? `${title} (${name})` : title;
  });
  const unique = numbered(titles);
  return new Map(choices.map(({ key }, index) => [key, unique[index]!]));
}
