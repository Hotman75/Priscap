import { expect, test } from 'vitest';
import { formatMoment } from '../../app/preferences/moment';

const now = new Date(2026, 11, 29, 0, 10);
const written = (date: Date, locale: string) => formatMoment(date, now, locale).replace(/\s/g, ' ');

test('a recent moment is told by its day', () => {
  expect(written(new Date(2026, 11, 29, 0, 5), 'fr-FR')).toBe('Aujourd’hui, 0:05');
  // Some minutes ago, but the day before.
  expect(written(new Date(2026, 11, 28, 23, 55), 'en-US')).toBe('Yesterday, 11:55 PM');
});

test('an older moment is told by its date, with the year when it is another', () => {
  expect(written(new Date(2026, 11, 3, 9, 12), 'en-US')).toMatch(/^December 3(,| at) 9:12 AM$/);
  expect(written(new Date(2025, 11, 3, 9, 12), 'en-US')).toMatch(/^December 3, 2025(,| at) 9:12 AM$/);
});
