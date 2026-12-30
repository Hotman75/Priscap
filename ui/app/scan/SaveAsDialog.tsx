import { useId, useState } from 'react';
import { Dialog, Heading, Modal, ModalOverlay } from 'react-aria-components';
import type { SaveFormat } from '../../bridge/contract.generated';
import { Button } from '../../design-system/components/Button';
import { Select } from '../../design-system/components/Select';
import { SettingRow } from '../../design-system/components/SettingRow';
import '../../design-system/components/confirm-dialog.css';
import type { Translate } from '../../locales/translate';
import { isTextOnly } from '../pages/textFormat';
import { useTextLanguages } from '../pages/useTextLanguages';
import { usePrinters } from '../printers/printers';
import { allKinds, type FileKind, fileKinds, formatFor, kindOf } from './fileKinds';
import { FormatNotes } from './FormatNotes';
import './save-as-dialog.css';

interface Props {
  isOpen: boolean;
  /** The format picked so far. */
  format: SaveFormat;
  pageCount: number;
  onSave(format: SaveFormat): void;
  onCancel(): void;
  t: Translate;
}

/** Asks for the kind of file, right when saving. */
export function SaveAsDialog({ isOpen, onCancel, ...props }: Props) {
  return (
    <ModalOverlay className="confirm-overlay" isOpen={isOpen} onOpenChange={onCancel} isDismissable>
      <Modal className="confirm save-as">
        <Dialog>
          <Kinds onCancel={onCancel} {...props} />
        </Dialog>
      </Modal>
    </ModalOverlay>
  );
}

function Kinds({ format, pageCount, onSave, onCancel, t }: Omit<Props, 'isOpen'>) {
  const id = useId();
  const { bridge } = usePrinters();
  const [kind, setKind] = useState<FileKind>(kindOf(format));
  /** By kind, so that passing by another kind loses nothing. */
  const [picked, setPicked] = useState<Partial<Record<FileKind, SaveFormat>>>({});
  const chosen = picked[kind] ?? formatFor(kind, format);
  const text = useTextLanguages(bridge, chosen === 'searchablePdf' || isTextOnly(chosen));
  const formats: readonly SaveFormat[] = fileKinds[kind];

  return (
    <form
      className="confirm-content"
      onSubmit={(event) => {
        event.preventDefault();
        onSave(chosen);
      }}
    >
      <Heading slot="title">{t('save.as.title')}</Heading>
      <div className="save-as-kinds" role="radiogroup" aria-label={t('save.as.title')}>
        {allKinds.map((each) => (
          <label key={each}>
            <input type="radio" name={id} value={each} checked={each === kind} autoFocus={each === kind} onChange={() => setKind(each)} />
            <span>
              <b>{t(`save.as.${each}`)}</b>
              <small>{t(`save.as.${each}.note`)}</small>
            </span>
          </label>
        ))}
      </div>
      {formats.length > 1 && (
        <SettingRow label={t('save.format')} fieldId={`${id}format`}>
          <Select<SaveFormat> id={`${id}format`} value={chosen} options={formats.map((value) => ({ value, text: t(`save.format.${value}`) }))} onChange={(value) => setPicked((all) => ({ ...all, [kind]: value }))} />
        </SettingRow>
      )}
      <div className="save-as-notes" aria-live="polite">
        <FormatNotes format={chosen} text={text} pageCount={pageCount} t={t} />
      </div>
      <div className="confirm-actions">
        <Button kind="quiet" onClick={onCancel}>
          {t('save.as.cancel')}
        </Button>
        <Button kind="main" type="submit">
          {t('save.as.start')}
        </Button>
      </div>
    </form>
  );
}
