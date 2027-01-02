import type { PrinterSetting } from '../../bridge';
import type { Translate } from '../../locales/translate';
import { paperName } from '../print/wording';

const minutesPerHour = 60;

/** "5 minutes", "2 hours", in the language of the interface. */
export function delay(minutes: number, locale: string, unitDisplay: 'long' | 'short' = 'long'): string {
  const isHours = minutes % minutesPerHour === 0;
  return new Intl.NumberFormat(locale, { style: 'unit', unit: isHours ? 'hour' : 'minute', unitDisplay }).format(isHours ? minutes / minutesPerHour : minutes);
}

/** The name of a language, with the capital of a value that stands alone. */
export function languageName(code: string, locale: string): string {
  let name = code;
  try {
    name = new Intl.DisplayNames(locale, { type: 'language' }).of(code) ?? code;
  } catch {
    // Not a code after all: shown as the printer wrote it.
  }
  return name.charAt(0).toLocaleUpperCase(locale) + name.slice(1);
}

/** What a setting of the printer is at, in words. */
export function settingValue({ kind, minutes, isOn, sound, text, paper }: PrinterSetting, t: Translate, locale: string): string {
  if (minutes !== null) return minutes === 0 ? t('deviceSettings.never') : t('deviceSettings.after', { delay: delay(minutes, locale) });
  if (sound) return t(`deviceSettings.sound.${sound}`);
  if (paper) return paperName(paper, t);
  if (kind === 'adminPassword') return t(isOn ? 'deviceSettings.password.set' : 'deviceSettings.password.none');
  if (isOn !== null) return t(isOn ? 'deviceSettings.on' : 'deviceSettings.off');
  return kind === 'screenLanguage' && text ? languageName(text, locale) : (text ?? '');
}

/** What is worth knowing of it. */
export function settingNote({ kind, isOn }: PrinterSetting, t: Translate): string | undefined {
  switch (kind) {
    case 'defaultPaper':
      return t('deviceSettings.defaultPaper.note');
    case 'automaticUpdates':
      return t('deviceSettings.automaticUpdates.note');
    case 'onlineServices':
      return t('deviceSettings.onlineServices.note');
    case 'adminPassword':
      return isOn ? undefined : t('deviceSettings.adminPassword.note');
    default:
      return undefined;
  }
}
