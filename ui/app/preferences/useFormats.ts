import { useLocale } from 'react-aria-components';
import { usePreferences } from './preferences';

const megabyte = 1_000_000;

/** Dates and sizes, written in the language of the interface. */
export function useFormats() {
  const { locale } = useLocale();
  const { t } = usePreferences();

  return {
    day: (date: Date) => new Intl.DateTimeFormat(locale, { day: 'numeric', month: 'long' }).format(date),
    size: (bytes: number) => {
      const isLarge = bytes >= megabyte;
      const value = isLarge ? bytes / megabyte : Math.max(bytes / 1000, 1);
      const text = new Intl.NumberFormat(locale, { maximumFractionDigits: isLarge ? 1 : 0 }).format(value);
      return t(isLarge ? 'size.megabytes' : 'size.kilobytes', { value: text });
    },
  };
}
