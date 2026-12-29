import { formatDate } from './dates';

const day = 86_400_000;

const midnight = (date: Date) => Date.UTC(date.getFullYear(), date.getMonth(), date.getDate());

/**
 * A past moment as people say it: "Today, 2:32 PM", "December 3, 9:12 AM".
 * @param isInside Within a sentence: "today, 2:32 PM".
 */
export function formatMoment(date: Date, now: Date, locale: string, isInside = false): string {
  const daysAgo = (midnight(now) - midnight(date)) / day;
  if (daysAgo === 0 || daysAgo === 1) {
    const name = new Intl.RelativeTimeFormat(locale, { numeric: 'auto' }).format(-daysAgo, 'day');
    const time = new Intl.DateTimeFormat(locale, { hour: 'numeric', minute: '2-digit' }).format(date);
    return `${isInside ? name : name.charAt(0).toLocaleUpperCase(locale) + name.slice(1)}, ${time}`;
  }
  const year = date.getFullYear() === now.getFullYear() ? undefined : 'numeric';
  return formatDate(date, locale, { day: 'numeric', month: 'long', year, hour: 'numeric', minute: '2-digit' });
}
