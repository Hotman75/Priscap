import type { PrinterSupply } from '../../bridge';

/** Whether the printer has colors, as far as its cartridges tell. One that does not say is taken for a color printer, like most. */
export function printsColor(supplies: readonly Pick<PrinterSupply, 'kind' | 'colors'>[]): boolean {
  const colors = supplies.filter(({ kind }) => kind === 'ink' || kind === 'toner').flatMap((supply) => supply.colors);
  return colors.length === 0 || colors.some((color) => color.toUpperCase() !== '#000000');
}
