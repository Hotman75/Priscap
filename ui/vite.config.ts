import { realpathSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import react from '@vitejs/plugin-react';
import { defineConfig } from 'vitest/config';
import { phoneContent } from './phoneContent.ts';

const here = fileURLToPath(new URL('.', import.meta.url));

export default defineConfig({
  root: here,
  plugins: [react(), phoneContent()],
  build: {
    outDir: process.env.UI_DIST ?? '../artifacts/ui/dist',
    emptyOutDir: true,
    target: 'esnext',
    // Fonts and images stay files: the content security policy is simpler that way.
    assetsInlineLimit: 0,
    modulePreload: { polyfill: false },
  },
  server: {
    host: '127.0.0.1',
    // The packages can live on another drive, behind a link.
    fs: { allow: [here, fileURLToPath(new URL('../assets', import.meta.url)), realpathSync(`${here}/node_modules`)] },
  },
  test: { environment: 'jsdom', include: ['tests/unit/**/*.test.{ts,tsx}'], restoreMocks: true },
});
