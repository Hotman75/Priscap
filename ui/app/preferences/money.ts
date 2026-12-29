const unknownCurrency = 'XXX';

export function currencyFormat(locale: string, currency: string, digits?: number) {
  const range = digits === undefined ? {} : { minimumFractionDigits: digits, maximumFractionDigits: digits };
  // Without a known currency, an amount is written alone rather than with an odd sign.
  return currency === unknownCurrency
    ? new Intl.NumberFormat(locale, digits === undefined ? { minimumFractionDigits: 2, maximumFractionDigits: 2 } : range)
    : new Intl.NumberFormat(locale, { style: 'currency', currency, ...range });
}

const usualDigits = (currency: string) => currencyFormat('en', currency).resolvedOptions().maximumFractionDigits ?? 2;

export const formatPrice = (amount: number, currency: string, locale: string) => currencyFormat(locale, currency).format(amount);

/** One more decimal for an amount so small that the usual ones would hide the difference between two printers. */
export function formatUnitCost(amount: number, currency: string, locale: string) {
  const digits = usualDigits(currency);
  const isSmall = amount < 10 / 10 ** digits;
  return currencyFormat(locale, currency, isSmall ? digits + 1 : digits).format(amount);
}

const signOf = (currency: string) =>
  new Intl.NumberFormat('en', { style: 'currency', currency, currencyDisplay: 'narrowSymbol' }).formatToParts(0).find(({ type }) => type === 'currency')?.value ?? '';

/** Whether a price is written in another currency than the one it would be kept in. */
function namesAnother(text: string, currency: string) {
  if (currency === unknownCurrency) return false;
  const codes = text.toUpperCase().match(/\p{L}+/gu) ?? [];
  const signs = text.match(/\p{Sc}/gu) ?? [];
  const known = Intl.supportedValuesOf('currency');
  return codes.some((code) => code !== currency && known.includes(code)) || (signs.length > 0 && /\p{Sc}/u.test(signOf(currency)) && signs.some((sign) => !signOf(currency).includes(sign)));
}

/** Reads a price typed by a person. Returns undefined when it cannot be understood, or for nothing at all. */
export function parsePrice(text: string, currency: string): number | undefined {
  const amount = parseAmount(text, currency);
  return amount === 0 ? undefined : amount;
}

/**
 * Reads an amount that may be zero, with or without its currency, in the habits of any language.
 * Returns undefined when it cannot be understood.
 * @param isUnitCost What one page costs: never thousands where money has decimals, so "0.005" and "1.234" have three decimals.
 */
export function parseAmount(text: string, currency: string, isUnitCost = false): number | undefined {
  if (namesAnother(text, currency)) return undefined;
  const typed = text
    .trim()
    // The point of "Rs." belongs to it, the one of "$.99" to the amount.
    .replace(/^(?:\p{L}+\.?|\p{Sc}|\s)*(?=[\d.,])/u, '')
    .replace(/[\p{L}\p{Sc}.\s]*$/u, '')
    .replace(/[\s'’]/g, '')
    .replace(/^(?=[.,])/, '0');
  if (!/^\d+(?:[.,]\d+)*$/.test(typed)) return undefined;

  const parts = typed.split(/[.,]/);
  const separators = typed.match(/[.,]/g) ?? [];
  const last = parts.at(-1)!;
  const isRepeated = separators.length > 1 && separators.at(-1) === separators.at(-2);
  // "1,000" is a thousand, except in the few currencies that have three decimals.
  const hasDecimals = separators.length > 0 && !isRepeated && (last.length < 3 || (last.length === 3 && usualDigits(currency) === 3) || (isUnitCost && usualDigits(currency) > 0));
  const groups = hasDecimals ? parts.slice(0, -1) : parts;
  const groupSeparators = hasDecimals ? separators.slice(0, -1) : separators;
  // "0.500" is no number of thousands: what was meant is not certain.
  if (groups.length > 1 && groups[0]!.startsWith('0')) return undefined;
  if (groups.slice(1).some((group) => group.length !== 3) || new Set(groupSeparators).size > 1) return undefined;

  const amount = Number(groups.join('') + (hasDecimals ? `.${last}` : ''));
  return amount <= 100_000_000 ? amount : undefined;
}
