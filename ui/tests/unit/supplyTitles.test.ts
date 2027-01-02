import { expect, test } from 'vitest';
import type { PrinterSupply } from '../../bridge';
import { supplyTitles } from '../../app/printer/supplyTitles';

const titlesOf = (...names: string[]) => [
  ...supplyTitles(
    names.map((name, index) => ({ key: String(index), supply: { name, kind: 'ink', colors: ['#000000'], percent: null, state: 'good' } satisfies PrinterSupply })),
    () => 'Black',
  ).values(),
];

test('two cartridges of the same color are told apart by the name that the printer gives', () => {
  expect(titlesOf('PGBK')).toEqual(['Black']);
  expect(titlesOf('PGBK', 'BK')).toEqual(['Black (PGBK)', 'Black (BK)']);
  expect(titlesOf('Black', 'Photo black')).toEqual(['Black', 'Black (Photo black)']);
});

test('without a name of their own, they get a number', () => {
  expect(titlesOf('', '')).toEqual(['Black 1', 'Black 2']);
  expect(titlesOf('BK', 'BK')).toEqual(['Black 1', 'Black 2']);
});
