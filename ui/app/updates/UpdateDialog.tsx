import { Dialog, Heading, Modal, ModalOverlay, useLocale } from 'react-aria-components';
import type { UpdateOffer } from '../../bridge';
import { Button } from '../../design-system/components/Button';
import '../../design-system/components/confirm-dialog.css';
import { usePreferences } from '../preferences/preferences';
import { useFormats } from '../preferences/useFormats';
import './update-dialog.css';

interface Props {
  name: string;
  /** Null once there is nothing to install any more. */
  offer: UpdateOffer | null;
  isOpen: boolean;
  onInstall(): void;
  onPostpone(): void;
  onClose(): void;
}

/** What is new, and what will happen, before anything is downloaded. */
export function UpdateDialog({ name, offer, isOpen, onInstall, onPostpone, onClose }: Props) {
  return (
    <ModalOverlay className="confirm-overlay" isOpen={isOpen && offer !== null} onOpenChange={onClose} isDismissable>
      <Modal className="confirm update-dialog scroll-hint">
        {offer && <Offer name={name} offer={offer} onInstall={onInstall} onPostpone={onPostpone} />}
      </Modal>
    </ModalOverlay>
  );
}

function Offer({ name, offer, onInstall, onPostpone }: Pick<Props, 'name' | 'onInstall' | 'onPostpone'> & { offer: UpdateOffer }) {
  const { t } = usePreferences();
  const { locale } = useLocale();
  const { size } = useFormats();
  const news = locale.startsWith('fr') ? offer.french : offer.english;

  return (
    <Dialog className="confirm-content">
      <Heading slot="title">{t('updates.ready', { name, version: offer.version })}</Heading>
      {news.length > 0 && (
        <ul className="update-news">
          {news.map((line, index) => (
            <li key={index}>{line}</li>
          ))}
        </ul>
      )}
      <p className="update-note">{t('updates.ready.text', { name, size: size(offer.size) })}</p>
      <div className="confirm-actions">
        <Button autoFocus onClick={onPostpone}>
          {t('updates.later')}
        </Button>
        <Button kind="main" onClick={onInstall}>
          {t('updates.install')}
        </Button>
      </div>
    </Dialog>
  );
}
