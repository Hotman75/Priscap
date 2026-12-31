import { readFile } from 'node:fs/promises';
import type { Plugin } from 'vite';

const name = 'virtual:phone-content';
const icons = ['check', 'chevron-left', 'circle-exclamation-point', 'download', 'file-text', 'image', 'plus', 'printer', 'scan-line'];

/** The texts and the drawings of the page of the phone, and only those: a phone does not load the rest of the app. */
export function phoneContent(): Plugin {
  return {
    name: 'phone-content',
    resolveId: (id) => (id === name ? `\0${name}` : undefined),
    async load(id) {
      if (id !== `\0${name}`) return undefined;

      const texts: Record<string, Record<string, string>> = {};
      for (const language of ['en', 'fr']) {
        const file = new URL(`./locales/${language}.json`, import.meta.url);
        this.addWatchFile(decodeURIComponent(file.pathname).replace(/^\/(?=[A-Za-z]:)/, ''));
        const all = Object.entries(JSON.parse(await readFile(file, 'utf8')) as Record<string, string>);
        texts[language] = Object.fromEntries(all.filter(([key]) => key.startsWith('phone.page.') || key.startsWith('size.')));
      }

      const drawings: Record<string, unknown> = {};
      for (const icon of icons) {
        const { __iconData } = await import(`lucide-react/dist/esm/icons/${icon}.mjs`) as { __iconData: { node: [string, Record<string, string>][] } };
        drawings[icon] = __iconData.node.map(([tag, { key: _, ...attributes }]) => [tag, attributes]);
      }

      return `export const texts = ${JSON.stringify(texts)};\nexport const icons = ${JSON.stringify(drawings)};`;
    },
  };
}
