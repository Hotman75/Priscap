import { X } from 'lucide-react';
import { useState } from 'react';
import { Dialog, Heading, Modal, ModalOverlay } from 'react-aria-components';
import { type AppInfo, type AppSettings, BridgeError } from '../../bridge';
import { Message } from '../../design-system/components/Message';
import { Segment } from '../../design-system/components/Segment';
import '../../design-system/components/icon-button.css';
import { inkSavings } from '../print/settings';
import { UpdatePreferences } from '../updates/UpdatePreferences';
import type { Updates } from '../updates/useUpdates';
import { usePreferences } from './preferences';
import './preferences-dialog.css';

interface Props {
  info: AppInfo;
  updates: Updates;
  isOpen: boolean;
  /** Shows what a newer version of the app brings. */
  onOpenUpdate(): void;
  onClose(): void;
}

export function PreferencesDialog({ isOpen, onClose, ...form }: Props) {
  return (
    <ModalOverlay className="preferences-overlay" isOpen={isOpen} onOpenChange={onClose} isDismissable>
      <Modal className="preferences scroll-hint">
        <PreferencesForm {...form} onClose={onClose} />
      </Modal>
    </ModalOverlay>
  );
}

function PreferencesForm({ info, updates, onOpenUpdate, onClose }: Omit<Props, 'isOpen'>) {
  const { settings, change, t } = usePreferences();
  const [failure, setFailure] = useState<BridgeError | null>(null);

  const choose = async (part: Partial<AppSettings>) => {
    setFailure(null);
    try {
      await change(part);
    } catch (error) {
      setFailure(error instanceof BridgeError ? error : new BridgeError('error.unexpected'));
    }
  };

  return (
    <Dialog className="preferences-content">
      <div className="preferences-header">
        <Heading slot="title">{t('preferences.title')}</Heading>
        <button type="button" className="icon-button" aria-label={t('preferences.close')} onClick={onClose}>
          <X size={18} aria-hidden />
        </button>
      </div>
      {failure && <Message text={t(failure.code, failure.parameters)} />}
      <Segment
        label={t('preferences.language')}
        value={settings.language}
        onChange={(language) => choose({ language })}
        options={[
          { value: 'system', text: t('preferences.language.system') },
          // A language is always written in that language.
          { value: 'french', text: 'Français' },
          { value: 'english', text: 'English' },
        ]}
      />
      <Segment
        label={t('preferences.theme')}
        value={settings.theme}
        onChange={(theme) => choose({ theme })}
        options={[
          { value: 'system', text: t('preferences.theme.system') },
          { value: 'light', text: t('preferences.theme.light') },
          { value: 'dark', text: t('preferences.theme.dark') },
        ]}
      />
      <div className="preferences-ink">
        <Segment
          label={t('preferences.ink')}
          value={settings.inkSaving}
          onChange={(inkSaving) => choose({ inkSaving })}
          options={inkSavings.map((value) => ({ value, text: t(`ink.saving.${value}`) }))}
        />
        <p>{t('preferences.ink.note')}</p>
      </div>
      <UpdatePreferences info={info} updates={updates} onChoose={(updateChecks) => choose({ updateChecks })} onOpen={onOpenUpdate} />
    </Dialog>
  );
}
