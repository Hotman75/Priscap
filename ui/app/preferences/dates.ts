/** French says "1er mars", which the browser writes "1 mars". */
export function formatDate(date: Date, locale: string, options: Intl.DateTimeFormatOptions): string {
  const format = new Intl.DateTimeFormat(locale, options);
  if (options.day !== 'numeric' || new Intl.Locale(locale).language !== 'fr') return format.format(date);
  return format.formatToParts(date).map(({ type, value }) => (type === 'day' && value === '1' ? '1er' : value)).join('');
}
