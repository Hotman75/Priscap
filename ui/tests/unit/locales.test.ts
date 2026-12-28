import { readFileSync } from 'node:fs';
import { expect, test } from 'vitest';
import en from '../../locales/en.json';
import fr from '../../locales/fr.json';
import { resolveLanguage, translator } from '../../locales/translate';

const parameters = (text: string) => [...text.matchAll(/\{(\w+)\}/g)].map((match) => match[1]).sort();

test('every text exists in both languages', () => {
  expect(Object.keys(fr).sort()).toEqual(Object.keys(en).sort());
});

test('a text has the same parameters in both languages', () => {
  for (const key of Object.keys(en) as (keyof typeof en)[]) expect(parameters(fr[key]), key).toEqual(parameters(en[key]));
});

test('every error of the core has a text', () => {
  const contract = readFileSync('bridge/contract.generated.ts', 'utf8');
  const line = contract.split('\n').find((text) => text.startsWith('export type ErrorCode'));
  const codes = [...(line ?? '').matchAll(/'([^']+)'/g)].map((match) => match[1]);
  expect(codes).not.toHaveLength(0);
  expect(Object.keys(en)).toEqual(expect.arrayContaining(codes));
});

test('every cause of trouble says what happens and what to do', () => {
  const contract = readFileSync('bridge/contract.generated.ts', 'utf8');
  const line = contract.split('\n').find((text) => text.startsWith('export type HealthCauseKind'));
  const kinds = [...(line ?? '').matchAll(/'([^']+)'/g)].map((match) => match[1]);
  expect(kinds).toContain('paperJam');
  expect(Object.keys(en)).toEqual(expect.arrayContaining(kinds.flatMap((kind) => [`cause.${kind}`, `cause.${kind}.do`])));
});

test.each([
  ['ScanProblem', 'scan.problem.'],
  ['PageEdit', 'pages.undo.'],
  ['PageEdit', 'pages.redo.'],
  ['JobCauseKind', 'job.'],
  ['PrintFailure', 'printFailure.'],
  ['PrintStage', 'print.run.'],
  ['ProofLevel', 'print.proof.'],
  ['PrintSettingKind', 'print.setting.'],
])('every %s has a text', (type, prefix) => {
  const contract = readFileSync('bridge/contract.generated.ts', 'utf8');
  const line = contract.split('\n').find((text) => text.startsWith(`export type ${type} `));
  const values = [...(line ?? '').matchAll(/'([^']+)'/g)].map((match) => match[1]);
  expect(values.length).toBeGreaterThan(3);
  expect(Object.keys(en)).toEqual(expect.arrayContaining(values.map((value) => prefix + value)));
});

test('French punctuation never starts a line', () => {
  for (const [key, text] of Object.entries(fr)) expect(text, key).not.toMatch(/ [:;?!»]|«(?!\u00a0)|'/);
});

test('the language follows Windows unless one is chosen', () => {
  expect(resolveLanguage('system', 'fr-CA')).toBe('fr');
  expect(resolveLanguage('system', 'de-DE')).toBe('en');
  expect(resolveLanguage('french', 'en-US')).toBe('fr');
  expect(resolveLanguage('english', 'fr-FR')).toBe('en');
});

test('parameters are put in the text', () => {
  expect(translator('en')('preferences.version', { version: '1.2.3' })).toBe('Version 1.2.3');
});
