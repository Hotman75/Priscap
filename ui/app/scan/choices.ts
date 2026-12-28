import type { FeederContent, ScanChoices, ScanColorChoice, ScanOffer, ScanRun, ScanSourceChoice } from '../../bridge';

/** What nearly all scanners can do, when one does not say. */
const usualResolutions = [150, 300, 600];

/** The sources that the choice may lead to: all of them when it is automatic. */
const possibleSources = ({ sources }: ScanOffer, source: ScanSourceChoice | null) =>
  source === null ? sources : sources.filter((offer) => offer.source === source);

/** What every one of these lists holds. */
const shared = <T>(lists: readonly (readonly T[])[]): readonly T[] => (lists[0] ?? []).filter((value) => lists.every((list) => list.includes(value)));

export function resolutionsOf(offer: ScanOffer, source: ScanSourceChoice | null): readonly number[] {
  const known = possibleSources(offer, source).map(({ resolutions }) => resolutions).filter((list) => list.length > 0);
  const both = shared(known);
  return both.length > 0 ? both : usualResolutions;
}

export const colorsOf = (offer: ScanOffer, source: ScanSourceChoice | null): readonly ScanColorChoice[] =>
  shared(possibleSources(offer, source).map(({ colors }) => colors));

const nearest = (wanted: number, offered: readonly number[]) =>
  offered.reduce((best, each) => (Math.abs(each - wanted) < Math.abs(best - wanted) ? each : best));

/** Keeps what this scanner can do as well. */
export function adaptTo(offer: ScanOffer, previous: ScanChoices): ScanChoices {
  const source = offer.sources.some((each) => each.source === previous.source) ? previous.source : null;
  const colors = colorsOf(offer, source);
  return {
    ...previous,
    source,
    color: colors.length === 0 || colors.includes(previous.color) ? previous.color : colors[0]!,
    resolution: nearest(previous.resolution, resolutionsOf(offer, source)),
  };
}

/** To go on after a problem: from the same place, unless the user has turned to another scanner. */
export const sourceToResume = (run: ScanRun, printerId: string | null): ScanSourceChoice | null => (run.printerId === printerId ? run.source : null);

/** Where the pages will come from, for the user to know: the core decides when the scan starts. Sheets in the feeder come first, even stuck. */
export function sourceUsed({ source }: ScanChoices, offer: ScanOffer, feeder: FeederContent): ScanSourceChoice {
  if (source !== null) return source;
  const offered = offer.sources.map((each) => each.source);
  if ((feeder === 'loaded' || feeder === 'blocked') && offered.includes('feeder')) return 'feeder';
  return offered.includes('glass') ? 'glass' : (offered[0] ?? 'glass');
}
