import { useLocale } from 'react-aria-components';
import type { SaveFormat, TextLanguages } from '../../bridge/contract.generated';
import type { Translate } from '../../locales/translate';
import { isSpreadsheet, isTextOnly } from '../pages/textFormat';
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
      {format === 'slides' && <p className="setting-row-note">{t('save.slides')}</p>}
      {format === 'svg' && <p className="setting-row-note">{t('save.svg')}</p>}
      {format === 'webLayout' && <p className="setting-row-note">{t('save.webLayout')}</p>}
      {isSpreadsheet(format) && <p className="setting-row-note">{t(format === 'csv' ? 'save.csv' : 'save.sheet')}</p>}
      {isTextOnly(format) && <p className="setting-row-note">{t('save.textOnly')}</p>}
      {(format === 'jpeg' || format === 'png' || format === 'svg') && pageCount > 1 && <p className="setting-row-note">{t('save.perPage')}</p>}
    </>
  );
}
