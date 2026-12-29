import { useLocale } from 'react-aria-components';
import { countOfCents, formatOffer, formatRounded } from './amounts';
import { formatPrice, formatUnitCost } from './money';
import { formatMoment } from './moment';
import { usePreferences } from './preferences';

const megabyte = 1_000_000;

/** Dates, sizes, counts and prices, written in the language of the interface. */
export function useFormats() {
  const { locale } = useLocale();
  const { t } = usePreferences();

  return {
    day: (date: Date) => new Intl.DateTimeFormat(locale, { day: 'numeric', month: 'long' }).format(date),
    /** For what may be older than a year. */
    dayOfYear: (date: Date) =>
      new Intl.DateTimeFormat(locale, { day: 'numeric', month: 'long', ...(date.getFullYear() !== new Date().getFullYear() && { year: 'numeric' }) }).format(date),
    moment: (date: Date) => formatMoment(date, new Date(), locale),
    /** The same, within a sentence. */
    momentInside: (date: Date) => formatMoment(date, new Date(), locale, true),
    count: (value: number) => new Intl.NumberFormat(locale).format(value),
    price: (amount: number, currency: string) => formatPrice(amount, currency, locale),
    unitCost: (amount: number, currency: string) => formatUnitCost(amount, currency, locale),
    /** For what is only estimated. */
    roundedPrice: (amount: number, currency: string) => formatRounded(amount, currency, locale),
    offerPrice: (amount: number, currency: string) => formatOffer(amount, currency, locale),
    /** What a page costs, the way it is said: in cents where people count in cents. */
    pageCost: (amount: number, currency: string) => {
      const cents = countOfCents(amount, currency);
      if (cents === null) return formatUnitCost(amount, currency, locale);
      const isOne = new Intl.PluralRules(locale).select(cents) === 'one';
      return t(isOne ? 'cost.cents.one' : 'cost.cents.other', { count: new Intl.NumberFormat(locale).format(cents) });
    },
    size: (bytes: number) => {
      const isLarge = bytes >= megabyte;
      const value = isLarge ? bytes / megabyte : Math.max(bytes / 1000, 1);
      const text = new Intl.NumberFormat(locale, { maximumFractionDigits: isLarge ? 1 : 0 }).format(value);
      return t(isLarge ? 'size.megabytes' : 'size.kilobytes', { value: text });
    },
  };
}
