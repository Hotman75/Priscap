import { currencyFormat, parseAmount } from './money';

/** The currencies whose hundredth is called a cent. */
const withCents = ['EUR', 'USD', 'CAD', 'AUD', 'NZD'];

export const isCountedInCents = (currency: string) => withCents.includes(currency);

/** An estimate: its decimals mean nothing beyond a few units. */
export const formatRounded = (amount: number, currency: string, locale: string) => currencyFormat(locale, currency, amount >= 3 ? 0 : undefined).format(amount);

/** A price as a shop writes it: "€250" rather than "€250.00". */
export function formatOffer(amount: number, currency: string, locale: string) {
  return currencyFormat(locale, currency, Number.isInteger(amount) ? 0 : undefined).format(amount);
}

/** @returns null when the amount is better written in units of the currency. */
export function countOfCents(amount: number, currency: string): number | null {
  if (!isCountedInCents(currency)) return null;
  const cents = amount * 100;
  const rounded = cents < 9.95 ? Math.round(cents * 10) / 10 : Math.round(cents);
  return rounded < 100 ? rounded : null;
}

/** Reads a number of cents. With the sign of the currency, what was meant is not certain. */
export function parseCents(text: string, currency: string): number | undefined {
  if (/\p{Sc}/u.test(text) || text.toUpperCase().includes(currency)) return undefined;
  const cents = parseAmount(text, currency, true);
  return cents === undefined ? undefined : cents / 100;
}

/** Reads a whole number of pages. Half a page is not understood rather than taken for more. */
export function parsePages(text: string): number | undefined {
  const typed = text.replace(/\p{L}+/gu, '').trim();
  if (!/^(?:\d+|\d{1,3}(?:[\s.,'’]\d{3})+)$/.test(typed)) return undefined;
  const pages = Number(typed.replace(/\D/g, ''));
  return pages > 0 && pages <= 1_000_000 ? pages : undefined;
}
