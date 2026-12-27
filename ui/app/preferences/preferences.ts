import { createContext, useContext } from 'react';
import type { AppSettings } from '../../bridge';
import type { Translate } from '../../locales/translate';

export interface Preferences {
  settings: AppSettings;
  /** Applied at once, and put back if the core cannot save it. */
  change(part: Partial<AppSettings>): Promise<void>;
  t: Translate;
}

export const PreferencesContext = createContext<Preferences | null>(null);

export function usePreferences(): Preferences {
  const preferences = useContext(PreferencesContext);
  if (!preferences) throw new Error('PreferencesProvider is missing.');
  return preferences;
}
