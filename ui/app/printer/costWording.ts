import type { MonthlySpending, PlanVerdict, PrinterSupply, TankVerdict } from '../../bridge';
import type { TextKey, Translate } from '../../locales/translate';
import { countOfCents } from '../preferences/amounts';
import type { useFormats } from '../preferences/useFormats';
import { counted } from '../print/wording';
import { inkKey, supplyName } from '../printers/wording';

type Formats = Pick<ReturnType<typeof useFormats>, 'count' | 'pageCost' | 'roundedPrice'>;
type Cartridge = Pick<PrinterSupply, 'name' | 'kind' | 'colors'>;

const colorOf = (cartridge: Cartridge) => inkKey(cartridge)?.replace('supply.', '') as 'black' | 'color' | 'cyan' | 'magenta' | 'yellow' | undefined;

export function cartridgeTitle(cartridge: Cartridge, t: Translate): string {
  if (cartridge.kind === 'drum') return supplyName(cartridge, t);
  const color = colorOf(cartridge);
  if (color) return t(`cartridge.${color}`);
  return cartridge.name ? t(cartridge.kind === 'toner' ? 'cartridge.toner' : 'cartridge.named', { name: cartridge.name }) : supplyName(cartridge, t);
}

/** Two cartridges of the same color are told apart by their number. */
export const numbered = (names: readonly string[]): string[] =>
  names.map((name, index) => (names.filter((other) => other === name).length > 1 ? `${name} ${names.slice(0, index + 1).filter((other) => other === name).length}` : name));

/** How much is printed, and what each cartridge takes of a page. */
export function describeSpending({ pagesPerMonth, perPage, shares }: MonthlySpending, currency: string, t: Translate, formats: Formats): string {
  const { count, pageCost } = formats;
  const pages = Math.round(pagesPerMonth);
  const cents = shares.map((share) => countOfCents(share.perPage, currency));
  const total = countOfCents(perPage, currency);
  // The parts are rounded alike, and the whole is their sum: a reader who adds them up finds the same.
  const isWhole = total !== null && total >= 10;
  const parts = total === null || cents.some((part) => part === null) ? null : cents.map((part) => (isWhole ? Math.round(part!) : part!));
  const sum = parts && parts.reduce((all, part) => all + part, 0) / 100;
  const cost = pageCost(sum || perPage, currency);
  const text = t(`costs.monthlyPages.${pages === 0 ? 'few' : pages === 1 ? 'one' : 'other'}`, { count: count(pages), cost });
  if (shares.length < 2) return `${text}.`;
  const details = shares.map((share, index) => {
    const color = colorOf(share);
    const part = parts ? count(parts[index]!) : pageCost(share.perPage, currency);
    return color ? t(`costs.share.${color}`, { cost: part }) : t('costs.share.named', { cost: part, name: supplyName(share, t) });
  });
  return t('costs.shares', { text, shares: details.join(', ') });
}

export interface Verdict {
  title: string;
  text?: string;
  /** Whether it is worth it. */
  isBetter: boolean;
}

/** Below this share of what is spent, the estimate cannot tell the two apart. */
const sameShare = 0.05;

export function describePlan({ missingPages, savedPerMonth }: PlanVerdict, { perMonth, pagesPerMonth }: MonthlySpending, currency: string, t: Translate, { count, roundedPrice }: Formats): Verdict {
  if (missingPages > 0) {
    const pages = Math.max(1, Math.round(pagesPerMonth));
    return { title: counted('costs.plan.tooSmall', pages, t, count(pages)), text: counted('costs.plan.missing', missingPages, t, count(missingPages)), isBetter: false };
  }
  if (Math.abs(savedPerMonth) < perMonth * sameShare) return { title: t('costs.plan.same'), text: t('costs.plan.check'), isBetter: false };
  const price = roundedPrice(Math.abs(savedPerMonth), currency);
  return savedPerMonth > 0
    ? { title: t('costs.plan.less', { price }), text: t('costs.plan.check'), isBetter: true }
    : { title: t('costs.plan.more', { price }), text: t('costs.plan.keep'), isBetter: false };
}

/** A length of time, said the way one would aloud: "just over 2 years" for 27 months. */
export function describeMonths(months: number, t: Translate): string {
  if (months < 12) return t(months === 1 ? 'costs.time.months.one' : 'costs.time.months.other', { count: String(months) });
  const years = Math.floor(months / 12);
  const rest = months % 12;
  const say = (key: 'about' | 'over' | 'half', count: number) => t(`costs.time.${key}.${count === 1 ? 'one' : 'other'}` as TextKey, { count: String(count) });
  if (rest <= 1) return say('about', years);
  if (rest <= 4) return say('over', years);
  if (rest <= 7) return say('half', years);
  return rest <= 10 ? t('costs.time.almost', { count: String(years + 1) }) : say('about', years + 1);
}

export function describeTank({ isInkCheaper, months }: TankVerdict, t: Translate): Verdict {
  if (!isInkCheaper) return { title: t('costs.tank.never'), text: t('costs.tank.never.text'), isBetter: false };
  if (months === null) return { title: t('costs.tank.late'), text: t('costs.tank.late.text'), isBetter: false };
  if (months === 0) return { title: t('costs.tank.now'), text: t('costs.tank.pace'), isBetter: true };
  return { title: t('costs.tank.paid', { time: describeMonths(months, t) }), text: t('costs.tank.pace'), isBetter: true };
}
