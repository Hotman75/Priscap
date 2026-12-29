import { Copy } from 'lucide-react';
import { Button } from '../../design-system/components/Button';
import { usePreferences } from '../preferences/preferences';
import { useClipboard } from './useClipboard';

/** Copies a text that is shown next to it. */
export function CopyButton({ label, text }: { label: string; text: string }) {
  const { t } = usePreferences();
  const { state, put } = useClipboard();
  return (
    <>
      <Button onClick={() => void put(text)}>
        <Copy size={18} aria-hidden />
        {state === 'done' ? t('common.copied') : label}
      </Button>
      <p className={state === 'failed' ? 'page-note' : 'for-screen-readers'} role="status">
        {state === 'done' ? t('common.copied') : state === 'failed' ? t('common.copyFailed') : ''}
      </p>
    </>
  );
}
