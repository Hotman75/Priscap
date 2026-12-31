import { expect, test } from 'vitest';
import { formatFor, kindOf } from '../../app/scan/fileKinds';

test('a kind keeps the format already picked in it', () => {
  expect(kindOf('archivePdf')).toBe('pdf');
  expect(formatFor('pdf', 'archivePdf')).toBe('archivePdf');
  expect(formatFor('image', 'archivePdf')).toBe('jpeg');
  expect(formatFor('image', 'svg')).toBe('svg');
  expect(kindOf('slides')).toBe('slides');
  expect(kindOf('csv')).toBe('sheet');
  expect(formatFor('sheet', 'word')).toBe('excel');
  expect(kindOf('webLayout')).toBe('web');
  expect(kindOf('webPage')).toBe('text');
  expect(kindOf('epub')).toBe('text');
  expect(formatFor('text', 'word')).toBe('plainText');
});
