import { useId } from 'react';
import { useLocale } from 'react-aria-components';
import type { WorkDocument } from '../../bridge';
import { Button } from '../../design-system/components/Button';
import { Message } from '../../design-system/components/Message';
import { Select } from '../../design-system/components/Select';
import { SettingRow } from '../../design-system/components/SettingRow';
import type { Translate } from '../../locales/translate';
import { isTextOnly } from '../pages/textFormat';
import type { Saving } from '../pages/useSaving';
import { readingNote } from './readingNote';

const megabyte = 1_000_000;
const limits = [10, 5, 2, 1] as const;
const noLimit = '';

interface Props {
  saving: Saving;
  document: WorkDocument;
  size(bytes: number): string;
  t: Translate;
}

/** The name, the kind of file and the place. */
export function SavePanel({ saving, document, size, t }: Props) {
  const id = useId();
  const { locale } = useLocale();
  const { choices, change, folder, measure } = saving;
  const isPdf = choices.format === 'pdf' || choices.format === 'searchablePdf' || choices.format === 'archivePdf';
  const isPerPage = choices.format === 'jpeg' || choices.format === 'png';
  const reading = saving.text ? readingNote(saving.text, locale, t) : null;
  const failure = saving.saving.failure ?? saving.browsing.failure;

  return (
    <>
      {failure && <Message tone="blocked" text={t(failure.code, failure.parameters)} />}
      <div className="print-rows">
        <SettingRow label={t('save.name')} fieldId={`${id}name`}>
          <input
            id={`${id}name`}
            type="text"
            value={choices.name}
            maxLength={120}
            autoComplete="off"
            spellCheck={false}
            aria-invalid={choices.name.trim() === ''}
            onChange={(event) => change({ name: event.target.value })}
          />
        </SettingRow>
        <SettingRow
          label={t('save.format')}
          fieldId={`${id}format`}
          note={
            <>
              {reading && <p className="setting-row-note" role="status">{reading}</p>}
              {isTextOnly(choices.format) && <p className="setting-row-note">{t('save.textOnly')}</p>}
              {isPerPage && document.pages.length > 1 && <p className="setting-row-note">{t('save.perPage')}</p>}
            </>
          }
        >
          <Select
            id={`${id}format`}
            value={choices.format}
            options={(['pdf', 'searchablePdf', 'archivePdf', 'word', 'openDocument', 'plainText', 'jpeg', 'png', 'tiff'] as const).map((value) => ({ value, text: t(`save.format.${value}`) }))}
            onChange={(format) => change({ format })}
          />
        </SettingRow>
        {isPdf && (
          <>
            <SettingRow label={t('save.quality')} fieldId={`${id}quality`}>
              <Select
                id={`${id}quality`}
                value={choices.quality}
                options={(['original', 'standard', 'small'] as const).map((value) => ({ value, text: t(`save.quality.${value}`) }))}
                onChange={(quality) => change({ quality })}
              />
            </SettingRow>
            <SettingRow
              label={t('save.limit')}
              fieldId={`${id}limit`}
              note={measure && !measure.fits && <p className="setting-row-note setting-row-error" role="alert">{t('save.tooLarge', { size: size(measure.bytes) })}</p>}
            >
              <Select
                id={`${id}limit`}
                value={choices.maximumBytes === null ? noLimit : String(choices.maximumBytes)}
                options={[
                  { value: noLimit, text: t('save.limit.none') },
                  ...limits.map((count) => ({ value: String(count * megabyte), text: size(count * megabyte) })),
                ]}
                onChange={(value) => change({ maximumBytes: value === noLimit ? null : Number(value) })}
              />
            </SettingRow>
          </>
        )}
        <SettingRow label={t('save.folder')} note={folder && <p className="setting-row-note save-folder">{folder}</p>}>
          <Button disabled={saving.browsing.isRunning} onClick={saving.chooseFolder}>
            {t('save.folder.choose')}
          </Button>
        </SettingRow>
      </div>
    </>
  );
}
