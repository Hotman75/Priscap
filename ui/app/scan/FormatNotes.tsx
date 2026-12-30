import { useLocale } from 'react-aria-components';
import type { SaveFormat, TextLanguages } from '../../bridge/contract.generated';
import type { Translate } from '../../locales/translate';
import { isTextOnly } from '../pages/textFormat';
import { readingNote } from './readingNote';

interface Props {
  format: SaveFormat;
  /** For the formats whose text is read. */
  text: TextLanguages | null;
  pageCount: number;
  t: Translate;
}

/** What a format leaves out or does its own way. */
export function FormatNotes({ format, text, pageCount, t }: Props) {
  const { locale } = useLocale();
  const reading = text ? readingNote(text, locale, t) : null;
  return (
    <>
      {reading && <p className="setting-row-note" role="status">{reading}</p>}
      {isTextOnly(format) && <p className="setting-row-note">{t('save.textOnly')}</p>}
      {(format === 'jpeg' || format === 'png') && pageCount > 1 && <p className="setting-row-note">{t('save.perPage')}</p>}
    </>
  );
}
