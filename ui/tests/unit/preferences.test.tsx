import { act, cleanup, render, screen } from '@testing-library/react';
import { afterEach, expect, test } from 'vitest';
import type { Preferences } from '../../app/preferences/preferences';
import { usePreferences } from '../../app/preferences/preferences';
import { PreferencesProvider } from '../../app/preferences/PreferencesProvider';
import type { AppSettings, Bridge } from '../../bridge';

afterEach(cleanup);

const initial: AppSettings = { theme: 'light', language: 'english', inkSaving: 'none', updateChecks: 'daily' };
let preferences: Preferences;

function Probe() {
  preferences = usePreferences();
  return <p>{preferences.t('nav.print')}</p>;
}

/** A core whose saves are settled by the test, in the order it wants. */
function setUp() {
  const saves: { resolve(): void; reject(): void }[] = [];
  let changed: (settings: AppSettings) => void = () => {};
  const bridge = {
    call: (_: string, wanted: AppSettings) =>
      new Promise((resolve, reject) => {
        saves.push({
          resolve: () => (changed(wanted), resolve(wanted)),
          reject: () => reject(new Error('disk full')),
        });
      }),
    on: (_: string, listener: typeof changed) => ((changed = listener), () => {}),
  } as unknown as Bridge;
  render(
    <PreferencesProvider bridge={bridge} initial={initial}>
      <Probe />
    </PreferencesProvider>,
  );
  return saves;
}

const root = document.documentElement;

test('a choice shows at once', async () => {
  const saves = setUp();
  await act(async () => void preferences.change({ language: 'french', theme: 'dark' }));
  expect(screen.getByText('Imprimer')).toBeTruthy();
  expect(root.lang).toBe('fr');
  expect(root.dataset.theme).toBe('dark');
  await act(async () => saves[0]!.resolve());
  await act(async () => void preferences.change({ theme: 'system' }));
  expect(root.dataset.theme).toBeUndefined();
});

test('a choice that cannot be saved is undone', async () => {
  const saves = setUp();
  let failed = false;
  await act(async () => void preferences.change({ theme: 'dark' }).catch(() => (failed = true)));
  await act(async () => saves[0]!.reject());
  expect(failed).toBe(true);
  expect(preferences.settings).toEqual(initial);
});

test('choices are saved one at a time, in order', async () => {
  const saves = setUp();
  await act(async () => void preferences.change({ theme: 'dark' }));
  await act(async () => void preferences.change({ theme: 'system' }));
  expect(saves).toHaveLength(1);
  await act(async () => saves[0]!.resolve());
  expect(saves).toHaveLength(2);
  await act(async () => saves[1]!.resolve());
  expect(preferences.settings.theme).toBe('system');
});

test('an old failure does not undo a newer choice', async () => {
  const saves = setUp();
  await act(async () => void preferences.change({ theme: 'dark' }).catch(() => {}));
  await act(async () => void preferences.change({ language: 'french' }));
  await act(async () => saves[0]!.reject());
  await act(async () => saves[1]!.resolve());
  expect(preferences.settings).toEqual({ theme: 'dark', language: 'french', inkSaving: 'none', updateChecks: 'daily' });
});
