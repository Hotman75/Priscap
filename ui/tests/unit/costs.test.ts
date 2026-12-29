import { expect, test } from 'vitest';
import { countOfCents, formatOffer, formatRounded, parseCents, parsePages } from '../../app/preferences/amounts';
import { parseAmount } from '../../app/preferences/money';
import { describeMonths, describePlan, describeSpending, describeTank, numbered } from '../../app/printer/costWording';
import { translator } from '../../locales/translate';

const t = translator('en');
const formats = { count: (value: number) => String(value), pageCost: (cost: number) => String(cost), roundedPrice: (amount: number, currency: string) => formatRounded(amount, currency, 'en-US') };
const spending = { perMonth: 10, pagesPerMonth: 40, perPage: 0.25, shares: [] };
const plan = (missingPages: number, savedPerMonth: number) => describePlan({ missingPages, savedPerMonth }, spending, 'EUR', t, formats).title;

test.each([
  [1, 'about 1 month'],
  [11, 'about 11 months'],
  [12, 'about 1 year'],
  [14, 'just over 1 year'],
  [18, 'about 1 and a half years'],
  [21, 'almost 2 years'],
  [23, 'about 2 years'],
  [27, 'just over 2 years'],
  [120, 'about 10 years'],
])('%i months is said "%s"', (months, said) => expect(describeMonths(months, t)).toBe(said));

test('a plan is worth it, or not, or too small', () => {
  expect(plan(0, 5)).toBe('About €5 less per month');
  expect(plan(0, -3)).toBe('About €3 more per month');
  expect(plan(0, 0.2)).toBe('About the same price');
  expect(plan(10, 8)).toBe('This plan does not cover your 40 pages per month');
});

test('a tank printer pays for itself, or never does', () => {
  const tank = (isInkCheaper: boolean, months: number | null) => describeTank({ isInkCheaper, months }, t).title;
  expect(tank(true, 27)).toBe('Pays for itself in just over 2 years');
  expect(tank(true, 0)).toBe('Pays for itself right away');
  expect(tank(true, null)).toBe('Does not pay for itself within 10 years');
  expect(tank(false, null)).toBe('Never pays for itself');
});

test('cents are read as cents, never with the sign of the currency', () => {
  expect(parseCents('2', 'EUR')).toBe(0.02);
  expect(parseCents('0,5', 'EUR')).toBe(0.005);
  expect(parseCents('0', 'EUR')).toBe(0);
  for (const text of ['€0.02', '0.02 EUR', 'two', '']) expect(parseCents(text, 'EUR'), text).toBeUndefined();
});

test('what a page costs is never read as thousands', () => {
  expect(parseCents('1.234', 'EUR')).toBeCloseTo(0.01234);
  // Where money has no decimals, a page may well cost thousands.
  expect(parseAmount('1.500', 'VND', true)).toBe(1500);
  expect(parseAmount('1,500', 'KRW', true)).toBe(1500);
  expect(parseAmount('1.5', 'KRW', true)).toBe(1.5);
  for (const currency of ['GBP', 'CHF']) {
    expect(parseAmount('0.005', currency, true)).toBe(0.005);
    expect(parseAmount('0,005', currency, true)).toBe(0.005);
    expect(parseAmount('1.234', currency, true)).toBe(1.234);
    // A price still has its thousands.
    expect(parseAmount('1.234', currency)).toBe(1234);
  }
});

test('half a page is not understood', () => {
  for (const [text, pages] of [['50', 50], ['50 pages', 50], ['1 000', 1000], ['1,000', 1000], ['12\u202f500', 12500]] as const) expect(parsePages(text), text).toBe(pages);
  for (const text of ['12,5', '12.5', '1,0000', '0', '-5', '', 'ten', '2000000']) expect(parsePages(text), text).toBeUndefined();
});

test('someone who hardly prints is not given a page they did not print', () => {
  const told = (pagesPerMonth: number) => describeSpending({ ...spending, pagesPerMonth }, 'EUR', t, formats);
  expect(told(0.2)).toBe('Less than one page per month on average, at 0.25 a page.');
  expect(told(1.2)).toBe('1 page per month on average, at 0.25 a page.');
  expect(told(40)).toBe('40 pages per month on average, at 0.25 a page.');
});

test('amounts are written without needless decimals', () => {
  expect(countOfCents(0.25, 'EUR')).toBe(25);
  expect(countOfCents(0.054, 'EUR')).toBe(5.4);
  expect(countOfCents(1.2, 'EUR')).toBeNull();
  expect(countOfCents(0.25, 'JPY')).toBeNull();
  expect(formatOffer(250, 'EUR', 'en-US')).toBe('€250');
  expect(formatOffer(4.99, 'EUR', 'en-US')).toBe('€4.99');
  expect(formatRounded(9.87, 'EUR', 'en-US')).toBe('€10');
  expect(formatRounded(1.5, 'EUR', 'en-US')).toBe('€1.50');
});

test('twins get a number', () => expect(numbered(['Black', 'Color', 'Black'])).toEqual(['Black 1', 'Color', 'Black 2']));
