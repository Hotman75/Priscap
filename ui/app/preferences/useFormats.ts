import { useLocale } from 'react-aria-components';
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
    moment: (date: Date) => formatMoment(date, new Date(), locale),
    /** The same, within a sentence. */
    momentInside: (date: Date) => formatMoment(date, new Date(), locale, true),
    count: (value: number) => new Intl.NumberFormat(locale).format(value),
    price: (amount: number, currency: string) => formatPrice(amount, currency, locale),
    unitCost: (amount: number, currency: string) => formatUnitCost(amount, currency, locale),
    size: (bytes: number) => {
      const isLarge = bytes >= megabyte;
      const value = isLarge ? bytes / megabyte : Math.max(bytes / 1000, 1);
      const text = new Intl.NumberFormat(locale, { maximumFractionDigits: isLarge ? 1 : 0 }).format(value);
      return t(isLarge ? 'size.megabytes' : 'size.kilobytes', { value: text });
    },
  };
}
