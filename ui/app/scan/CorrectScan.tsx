import { Save } from 'lucide-react';
import { useState } from 'react';
import type { WorkDocument } from '../../bridge';
import type { Translate } from '../../locales/translate';
import { CorrectScreen } from '../correct/CorrectScreen';
import type { PagesDesk } from '../pages/usePagesDesk';
import type { Saving } from '../pages/useSaving';
import { SaveAsDialog } from './SaveAsDialog';

interface Props {
  pages: PagesDesk;
  document: WorkDocument;
  saving: Saving;
  onClose(): void;
  t: Translate;
}

/** The words of scanned pages, then the kind of file to save them in. */
export function CorrectScan({ pages, document, saving, onClose, t }: Props) {
  const [isChoosing, setChoosing] = useState(false);
  const { choices } = saving;
  const isSaving = saving.saving.isRunning;

  return (
    <>
      <CorrectScreen
        desk={pages}
        document={document}
        title={choices.name.trim() || document.name}
        back={t('correct.back.scan')}
        action={{
          text: t(isSaving ? 'save.running' : 'save.as.start'),
          icon: Save,
          isDisabled: isSaving || choices.name.trim() === '',
          run: () => setChoosing(true),
        }}
        onBack={onClose}
        t={t}
      />
      <SaveAsDialog
        isOpen={isChoosing}
        format={choices.format}
        pageCount={document.pages.length}
        onSave={(format) => {
          onClose();
          saving.saveAs(format);
        }}
        onCancel={() => setChoosing(false)}
        t={t}
      />
    </>
  );
}
