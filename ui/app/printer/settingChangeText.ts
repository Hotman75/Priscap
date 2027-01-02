import type { Translate } from '../../locales/translate';
import { delay } from './deviceSettingText';
import type { Came, Wanted } from './useSettingChange';

/** The value that was asked for is now the one of the printer. */
export function changedText(wanted: Wanted, t: Translate, locale: string): string {
  return wanted.kind === 'sleep'
    ? t('deviceSettings.sleep.changed', { delay: delay(wanted.to, locale) })
    : t('deviceSettings.keySound.changed', { level: t(`deviceSettings.sound.${wanted.to}`) });
}

/** The printer kept its value, which it may not tell. */
export function keptText({ kind, now }: Came, t: Translate, locale: string): string {
  if (now === null) return t(`deviceSettings.${kind}.refused`);
  if (kind === 'keySound') return t('deviceSettings.keySound.notTaken', { level: t(`deviceSettings.sound.${now}`) });
  return now === 0 ? t('deviceSettings.sleep.keptNever') : t('deviceSettings.sleep.notTaken', { delay: delay(now, locale) });
}
