import { globSync, readFileSync } from 'node:fs';
import { expect, test } from 'vitest';

const tokens = readFileSync('design-system/tokens.css', 'utf8');
const styles = globSync('{app,design-system,phone}/**/*.css').map((path) => path.replaceAll('\\', '/'));

test('every token used is defined', () => {
  const defined = new Set([...tokens.matchAll(/^ {2}(--[\w-]+):/gm)].map((match) => match[1]));
  // Measures that a component works out, for its own style alone.
  const local = (path: string, name: string) =>
    new RegExp(`^ +${name}:`, 'm').test(readFileSync(path, 'utf8')) ||
    globSync(`${path.slice(0, path.lastIndexOf('/'))}/*.{ts,tsx}`).some((component) => readFileSync(component, 'utf8').includes(`'${name}':`));
  const missing = styles.flatMap((path) =>
    [...readFileSync(path, 'utf8').matchAll(/var\((--[\w-]+)/g)].filter((match) => !defined.has(match[1]) && !local(path, match[1]!)).map((match) => `${path} ${match[1]}`),
  );
  expect(styles.length).toBeGreaterThan(5);
  expect(missing).toEqual([]);
});

test('colors are only written in the tokens', () => {
  const colored = styles.filter((path) => !path.endsWith('tokens.css') && /#[0-9a-f]{3,8}\b|\b(rgb|hsl|oklch)a?\(/i.test(readFileSync(path, 'utf8')));
  expect(colored).toEqual([]);
});
