import type { SavedDocument } from '../../bridge';
import { Button } from '../../design-system/components/Button';
import { Message } from '../../design-system/components/Message';
import type { Translate } from '../../locales/translate';
import type { Saving } from '../pages/useSaving';

interface Props {
  saving: Saving;
  saved: SavedDocument;
  size(bytes: number): string;
  onPrint(): void;
  onAnother(): void;
  t: Translate;
}

/** Once the file is there. */
export function SavedPanel({ saving, saved, size, onPrint, onAnother, t }: Props) {
  const { failure, isRunning } = saving.browsing;
  const many = saved.files > 1;
  return (
    <div className="run">
      {failure && <Message tone="blocked" text={t(failure.code, failure.parameters)} />}
      <Message
        tone="ok"
        title={t('save.done')}
        text={t(many ? 'save.done.files' : 'save.done.file', { folder: saved.folder, size: size(saved.bytes), files: String(saved.files) })}
      />
      {!saved.fits && <Message title={t('save.tooLarge', { size: size(saved.bytes) })} />}
      <div className="run-actions">
        <Button kind="main" onClick={onAnother}>
          {t('scan.another')}
        </Button>
        <Button disabled={isRunning} onClick={saving.showSaved}>
          {t('save.showFolder')}
        </Button>
        <Button onClick={onPrint}>{t('scan.print')}</Button>
      </div>
    </div>
  );
}
