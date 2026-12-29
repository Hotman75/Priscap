import { expect, test } from 'vitest';
import { formatPrice, formatUnitCost, parsePrice } from '../../app/preferences/money';

test.each([
  ['20', 20],
  ['20,00 €', 20],
  ['€20.00', 20],
  ['20.5', 20.5],
  ['19,9', 19.9],
  ['1’234.50', 1234.5],
  ['20 EUR', 20],
  ['€.99', 0.99],
  [',99', 0.99],
  ['0,99', 0.99],
  ['Rs.1500', 1500],
  ['1 234,50 €', 1234.5],
  ['1\u202f234,50\u00a0€', 1234.5],
  ['1,234.50', 1234.5],
  ['1.234,50', 1234.5],
  ['1,000', 1000],
  ['1.000.000', 1_000_000],
  ['Rs. 1500', 1500],
  ['20 kr.', 20],
])('%s is a price', (text, amount) => expect(parsePrice(text, 'EUR')).toBe(amount));

test.each(['', 'free', '0', '-5', '20 30,5,1', '1,23,456', '12,5000', '1.234,567.8', '200000000', '20 € 5', '0.500', '$20', '20 £', '20 USD', 'chf 20'])('"%s" is not a price', (text) =>
  expect(parsePrice(text, 'EUR')).toBeUndefined(),
);

test('a sign shared by several currencies is accepted for each', () => {
  for (const currency of ['USD', 'CAD', 'AUD', 'XXX']) expect(parsePrice('$20', currency), currency).toBe(20);
  expect(parsePrice('CHF 1’234.50', 'CHF')).toBe(1234.5);
});

test('three decimals count where the currency has them', () => expect(parsePrice('5.250', 'KWD')).toBe(5.25));

test('what is shown is read back', () => {
  for (const locale of ['en-US', 'fr-FR', 'de-DE', 'fr-CH', 'da-DK'])
    for (const currency of ['EUR', 'USD', 'CHF', 'DKK', 'KWD', 'XXX']) expect(parsePrice(formatPrice(1234.5, currency, locale), currency), `${locale} ${currency}`).toBe(1234.5);
});

test('a small cost keeps one more decimal', () => {
  const plain = (text: string) => text.replace(/\s/g, ' ');
  expect(plain(formatUnitCost(0.1, 'EUR', 'fr-FR'))).toBe('0,10 €');
  expect(plain(formatUnitCost(0.054, 'EUR', 'fr-FR'))).toBe('0,054 €');
  expect(formatUnitCost(3.42, 'JPY', 'en-US')).toBe('¥3.4');
  expect(formatUnitCost(0.054, 'XXX', 'en-US')).toBe('0.054');
});
