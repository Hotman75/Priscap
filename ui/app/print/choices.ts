import type { PaperSize, PrintChoices, PrintOffer } from '../../bridge';

export type Preset = 'everyday' | 'draft' | 'photo';

const photoSides = [102, 152] as const;
const isNear = (length: number, expected: number) => Math.abs(length - expected) <= 3;

/** 10 × 15 cm, or 4 × 6 in. */
export const isPhotoSize = ({ width, height }: PaperSize) => isNear(width, photoSides[0]) && isNear(height, photoSides[1]);

export const isPhotoType = (type: string) => type.startsWith('photographic');

/** The core never saves ink on these. */
export const keepsAllInk = (type: string) => /photo|gloss/i.test(type);

/** What each preset changes. Copies and pages stay as they are: they depend on the document. */
export function presetChoices(preset: Preset, offer: PrintOffer): Partial<PrintChoices> | null {
  const { copies: _copies, pages: _pages, ...usual } = offer.defaults;
  switch (preset) {
    case 'everyday':
      return usual;
    case 'draft':
      return offer.qualities.includes('draft') ? { ...usual, quality: 'draft' } : null;
    case 'photo': {
      const paperType = offer.paperTypes.find(isPhotoType);
      if (!paperType) return null;
      return {
        ...usual,
        paperType,
        paper: offer.papers.find(isPhotoSize)?.id ?? usual.paper,
        quality: offer.qualities.includes('high') ? 'high' : usual.quality,
        scaling: 'fill',
        isBorderless: offer.canPrintBorderless,
      };
    }
  }
}

const holds = (choices: PrintChoices, part: Partial<PrintChoices>) =>
  (Object.keys(part) as (keyof PrintChoices)[]).every((key) => choices[key] === part[key]);

/** The preset that the choices follow, if any. */
export function presetOf(choices: PrintChoices, offer: PrintOffer): Preset | null {
  return (
    (['everyday', 'draft', 'photo'] as const).find((preset) => {
      const part = presetChoices(preset, offer);
      return part !== null && holds(choices, part);
    }) ?? null
  );
}

/** Keeps for another printer what it can do as well. */
export function adaptTo(offer: PrintOffer, previous: PrintChoices | null): PrintChoices {
  const { defaults } = offer;
  if (!previous) return defaults;
  const keep = <T>(value: T, offered: readonly T[], usual: T) => (offered.includes(value) ? value : usual);
  return {
    ...previous,
    paper: keep(previous.paper, offer.papers.map(({ id }) => id), defaults.paper),
    paperType: keep(previous.paperType, offer.paperTypes, defaults.paperType),
    // The trays of two printers may share a name, not what lies in them.
    tray: defaults.tray,
    color: keep(previous.color, offer.colors.map(({ color }) => color), defaults.color),
    sides: keep(previous.sides, offer.sides, defaults.sides),
    quality: keep(previous.quality, offer.qualities, defaults.quality),
    copies: Math.min(previous.copies, offer.mostCopies),
    isBorderless: previous.isBorderless && offer.canPrintBorderless,
  };
}

/** Black and white without the color cartridge when the printer can, or the ordinary one. */
export const withoutColorInk = ({ colors }: PrintOffer) =>
  (['blackInkOnly', 'blackAndWhite'] as const).find((choice) => colors.some(({ color }) => color === choice));
