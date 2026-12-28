import { useState } from 'react';
import type { UnfinishedScan } from '../../bridge';
import { Button } from '../../design-system/components/Button';
import { ConfirmDialog } from '../../design-system/components/ConfirmDialog';
import { Message } from '../../design-system/components/Message';
import type { Translate } from '../../locales/translate';
import { counted } from '../print/wording';
import type { Unfinished } from './useUnfinished';

/** The scans that were never saved, to take up again or to throw away. */
export function UnfinishedScans({ unfinished, t }: { unfinished: Unfinished; t: Translate }) {
  const [thrown, setThrown] = useState<UnfinishedScan | null>(null);
  const { scans, action } = unfinished;

  return (
    <>
      {action.failure && <Message tone="blocked" isBanner text={t(action.failure.code, action.failure.parameters)} />}
      {scans.map((scan) => (
        <Message key={scan.id} tone="info" isBanner title={t('unfinished.title', { name: scan.name })} text={counted('unfinished.text', scan.pageCount, t)}>
          <Button disabled={action.isRunning} onClick={() => unfinished.resume(scan.id)}>
            {t('unfinished.resume')}
          </Button>
          <Button kind="quiet" disabled={action.isRunning} onClick={() => setThrown(scan)}>
            {t('unfinished.discard')}
          </Button>
        </Message>
      ))}
      <ConfirmDialog
        isOpen={thrown !== null}
        title={t('scan.discard.title')}
        text={counted('scan.discard.text', thrown?.pageCount ?? 0, t)}
        confirm={t('scan.discard.confirm')}
        cancel={t('scan.discard.cancel')}
        onConfirm={() => {
          if (thrown) unfinished.discard(thrown.id);
          setThrown(null);
        }}
        onCancel={() => setThrown(null)}
      />
    </>
  );
}
