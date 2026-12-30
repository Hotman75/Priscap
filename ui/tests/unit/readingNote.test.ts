import { expect, test } from 'vitest';
import { readingNote } from '../../app/scan/readingNote';

const t = ((key: string, values?: Record<string, string>) => [key, ...Object.values(values ?? {})].join('|')) as Parameters<typeof readingNote>[2];

test('nothing is said when the text is read in the language of the user', () => {
  expect(readingNote({ wanted: 'fr', used: 'fr-CA' }, 'en', t)).toBeNull();
  expect(readingNote({ wanted: 'en-GB', used: 'en-US' }, 'en', t)).toBeNull();
});

test('another language is named', () => {
  expect(readingNote({ wanted: 'en-US', used: 'fr-FR' }, 'fr', t)).toBe('save.text.other|anglais|français');
});

test('two ways to write one language are told apart', () => {
  expect(readingNote({ wanted: 'zh-TW', used: 'zh-Hant-TW' }, 'en', t)).toBeNull();
  expect(readingNote({ wanted: 'zh-TW', used: 'zh-Hans-CN' }, 'en', t)).toBe('save.text.other|Traditional Chinese|Simplified Chinese');
});

test('a language that no computer reads here is named too', () => {
  expect(readingNote({ wanted: 'de-DE', used: null }, 'en', t)).toBe('save.text.none|German');
});
