import { defineConfig } from '@playwright/test';

// Another port lets several runs go side by side.
const port = Number(process.env.UI_TEST_PORT ?? 5199);

export default defineConfig({
  outputDir: process.env.UI_TEST_RESULTS ?? '../artifacts/ui/test-results',
  fullyParallel: true,
  use: { channel: 'msedge' },
  projects: [
    { name: 'browser', testDir: 'tests/browser', use: { baseURL: `http://127.0.0.1:${port}` } },
    { name: 'desktop', testDir: 'tests/desktop', testIgnore: '**/window.spec.ts' },
    // These move the real mouse: no other window may open meanwhile.
    { name: 'mouse', testDir: 'tests/desktop', testMatch: '**/window.spec.ts', workers: 1, fullyParallel: false },
  ],
  // The desktop tests drive the real app, which brings its own interface.
  webServer: process.env.APP_EXE ? undefined : {
    command: `npx vite --port ${port} --strictPort`,
    url: `http://127.0.0.1:${port}`,
    reuseExistingServer: false,
  },
});
