import { realpathSync } from 'node:fs';
import { resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { defineConfig } from 'vite';
import { phoneContent } from './phoneContent.ts';

const here = fileURLToPath(new URL('.', import.meta.url));

/** The page that opens on the phone. It is built apart: the app and this page share nothing but their look. */
export default defineConfig({
  root: `${here}/phone`,
  // The address of the page starts with a secret that changes each time.
  base: './',
  plugins: [phoneContent()],
  build: {
    outDir: resolve(here, process.env.UI_DIST ?? '../artifacts/ui/dist', 'phone'),
    emptyOutDir: true,
    // Phones are not always up to date.
    target: ['chrome100', 'safari15.4', 'firefox100'],
    assetsInlineLimit: 0,
    modulePreload: { polyfill: false },
  },
  server: { fs: { allow: [here, realpathSync(`${here}/node_modules`)] } },
});
