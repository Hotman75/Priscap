import type { Translate } from '../../locales/translate';
import { delay, languageName } from './deviceSettingText';
import type { Came, Wanted } from './useSettingChange';

/** The value that was asked for is now the one of the printer. */
export function changedText(wanted: Wanted, t: Translate, locale: string): string {
  switch (wanted.kind) {
    case 'sleep':
      return t('deviceSettings.sleep.changed', { delay: delay(wanted.to, locale) });
    case 'keySound':
      return t('deviceSettings.keySound.changed', { level: t(`deviceSettings.sound.${wanted.to}`) });
    case 'screenLanguage':
      return t('deviceSettings.screenLanguage.changed', { language: languageName(wanted.to, locale) });
  }
}

/** The printer kept its value, which it may not tell. */
export function keptText({ kind, now }: Came, t: Translate, locale: string): string {
  if (now === null) return t(`deviceSettings.${kind}.refused`);
  if (kind === 'keySound') return t('deviceSettings.keySound.notTaken', { level: t(`deviceSettings.sound.${now}`) });
  if (kind === 'screenLanguage') return t('deviceSettings.screenLanguage.notTaken', { language: languageName(now, locale) });
  return now === 0 ? t('deviceSettings.sleep.keptNever') : t('deviceSettings.sleep.notTaken', { delay: delay(now, locale) });
}
