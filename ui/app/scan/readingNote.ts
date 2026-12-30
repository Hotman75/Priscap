import type { TextLanguages } from '../../bridge';
import type { Translate } from '../../locales/translate';

const known = (tag: string) => new Intl.Locale(tag).maximize();

/** What to know when the text is not read in the language of the user. Null when it is. */
export function readingNote({ wanted, used }: TextLanguages, locale: string, t: Translate): string | null {
  const [mine, read] = [known(wanted), used === null ? null : known(used)];
  const isSameLanguage = mine.language === read?.language;
  if (isSameLanguage && mine.script === read?.script) return null;
  const names = new Intl.DisplayNames(locale, { type: 'language' });
  // Two ways to write one language are told apart, as simplified and traditional Chinese.
  const name = (tag: string) => names.of(isSameLanguage ? `${known(tag).language}-${known(tag).script}` : known(tag).language) ?? tag;
  return used === null ? t('save.text.none', { wanted: name(wanted) }) : t('save.text.other', { wanted: name(wanted), used: name(used) });
}
