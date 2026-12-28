import { Dialog, Heading, Modal, ModalOverlay } from 'react-aria-components';
import { Button } from './Button';
import './confirm-dialog.css';

interface Props {
  isOpen: boolean;
  title: string;
  text: string;
  /** What the button does, in its own words. */
  confirm: string;
  cancel: string;
  onConfirm(): void;
  onCancel(): void;
}

/** Asks before something that cannot be undone. */
export function ConfirmDialog({ isOpen, title, text, confirm, cancel, onConfirm, onCancel }: Props) {
  return (
    <ModalOverlay className="confirm-overlay" isOpen={isOpen} onOpenChange={onCancel} isDismissable>
      <Modal className="confirm">
        <Dialog className="confirm-content" role="alertdialog">
          <Heading slot="title">{title}</Heading>
          <p>{text}</p>
          <div className="confirm-actions">
            <Button autoFocus onClick={onCancel}>
              {cancel}
            </Button>
            <Button kind="main" onClick={onConfirm}>
              {confirm}
            </Button>
          </div>
        </Dialog>
      </Modal>
    </ModalOverlay>
  );
}
