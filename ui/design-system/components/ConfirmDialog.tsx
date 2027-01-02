import { Dialog, Heading, Modal, ModalOverlay } from 'react-aria-components';
import { useId, type ReactNode } from 'react';
import { Button } from './Button';
import './confirm-dialog.css';

interface Props {
  isOpen: boolean;
  title: string;
  text: string;
  /** What is worth knowing besides. */
  children?: ReactNode;
  /** What the button does, in its own words. */
  confirm: string;
  cancel: string;
  onConfirm(): void;
  onCancel(): void;
}

/** Asks before something that cannot be undone. */
export function ConfirmDialog({ isOpen, title, text, children, confirm, cancel, onConfirm, onCancel }: Props) {
  const told = useId();
  return (
    <ModalOverlay className="confirm-overlay" isOpen={isOpen} onOpenChange={onCancel} isDismissable>
      <Modal className="confirm">
        <Dialog className="confirm-content" role="alertdialog" aria-describedby={told}>
          <Heading slot="title">{title}</Heading>
          <div id={told} className="confirm-text">
            <p>{text}</p>
            {children}
          </div>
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
