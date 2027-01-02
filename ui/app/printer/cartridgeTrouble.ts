import type { HealthCause, PrinterCard, PrinterHealth, PrinterSupply } from '../../bridge';
import type { Translate } from '../../locales/translate';
import { inkKey, isToReplace } from '../printers/wording';
import type { PrinterPage } from './pages';

/** "the black cartridge", inside a sentence. Undefined when it has no such name: a toner, or a color that the app does not know. */
export function theCartridge(supply: PrinterSupply | undefined, t: Translate): string | undefined {
  const color = supply?.kind === 'ink' ? inkKey(supply)?.replace('supply.', '') : undefined;
  return color && t(`theCartridge.${color as 'black' | 'color' | 'cyan' | 'magenta' | 'yellow'}`);
}

export const atStart = (words: string) => words.charAt(0).toUpperCase() + words.slice(1);

export interface CartridgePair {
  black: PrinterSupply;
  color: PrinterSupply;
}

/** A printer with a black and a color cartridge: the only kind that may go on with one of them. */
export function pairOf({ supplies }: PrinterHealth): CartridgePair | undefined {
  const inks = supplies.filter(({ kind }) => kind === 'ink');
  const black = inks.find((supply) => inkKey(supply) === 'supply.black');
  const color = inks.find((supply) => inkKey(supply) === 'supply.color');
  return inks.length === 2 && black && color ? { black, color } : undefined;
}

/** The one to take out: nothing to gain when the other one is at its end too. */
export function cartridgeToTakeOut(health: PrinterHealth): PrinterSupply | undefined {
  const pair = pairOf(health);
  const ending = pair ? [pair.black, pair.color].filter(isToReplace) : [];
  const empty = ending.filter(({ state }) => state === 'empty');
  if (empty.length === 1) return empty[0];
  return ending.length === 1 ? ending[0] : undefined;
}

const isCartridge = ({ kind }: PrinterSupply) => kind === 'ink' || kind === 'toner';

/** What a cause speaks of may be a drum, or not be told. */
const speaksOfCartridge = ({ subjects }: HealthCause, { supplies }: PrinterHealth) =>
  subjects.length > 0 ? subjects.some((place) => supplies[place] && isCartridge(supplies[place])) : supplies.some(isCartridge);

/** Some printers say that the toner is at its end without giving its level. */
export const hasEndingToner = (health: PrinterHealth) =>
  endingToners(health).length > 0 ||
  (health.supplies.some(({ kind }) => kind === 'toner') && health.causes.some((cause) => cause.kind === 'supplyEmpty' && speaksOfCartridge(cause, health)));

export const endingToners = ({ supplies }: PrinterHealth) => supplies.filter((supply) => supply.kind === 'toner' && isToReplace(supply));

/** The page that helps with what the printer says of a cartridge. */
export function pageFor(cause: HealthCause, { health }: PrinterCard): PrinterPage | undefined {
  if (cause.kind === 'supplyMissing') return 'cartridge-refused';
  if (cause.kind !== 'supplyEmpty' || !speaksOfCartridge(cause, health)) return undefined;
  if (cartridgeToTakeOut(health)) return 'one-cartridge';
  return hasEndingToner(health) ? 'toner-continue' : undefined;
}
