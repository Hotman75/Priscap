import { type ReactNode, useEffect, useLayoutEffect, useMemo, useRef, useState } from 'react';
import { I18nProvider } from 'react-aria-components';
import type { AppSettings, Bridge } from '../../bridge';
import { resolveLanguage, translator } from '../../locales/translate';
import { type Preferences, PreferencesContext } from './preferences';

interface Props {
  bridge: Bridge;
  initial: AppSettings;
  children: ReactNode;
}

export function PreferencesProvider({ bridge, initial, children }: Props) {
  const [settings, setSettings] = useState(initial);
  const latest = useRef(initial);
  const saved = useRef(initial);
  const saving = useRef<Promise<unknown>>(Promise.resolve());
  const language = resolveLanguage(settings.language, navigator.language);

  useEffect(
    () =>
      bridge.on('settings.changed', (next) => {
        saved.current = next;
      }),
    [bridge],
  );

  useLayoutEffect(() => {
    const root = document.documentElement;
    root.lang = language;
    if (settings.theme === 'system') delete root.dataset.theme;
    else root.dataset.theme = settings.theme;
  }, [language, settings.theme]);

  const preferences = useMemo<Preferences>(() => {
    const show = (next: AppSettings) => {
      latest.current = next;
      setSettings(next);
    };
    return {
      settings,
      t: translator(language),
      async change(part) {
        const wanted = { ...latest.current, ...part };
        show(wanted);
        try {
          // One at a time: the core could otherwise finish them in another order and keep an old choice.
          const save = saving.current.then(() => bridge.call('settings.save', wanted));
          saving.current = save.catch(() => {});
          await save;
        } catch (error) {
          // A newer choice may already be on screen: only this one is undone.
          if (latest.current === wanted) show(saved.current);
          throw error;
        }
      },
    };
  }, [bridge, language, settings]);

  return (
    <PreferencesContext value={preferences}>
      <I18nProvider locale={language}>{children}</I18nProvider>
    </PreferencesContext>
  );
}
