import { useState } from 'react';
import { BridgeError, type InkWatch } from '../../bridge';
import { Button } from '../../design-system/components/Button';
import { Message } from '../../design-system/components/Message';
import { PageGroup } from '../../design-system/components/Page';
import { usePreferences } from '../preferences/preferences';

interface Props {
  watch: InkWatch;
  onRemind(days: number | null): Promise<void>;
}

/** The one change that would spare the most ink on this printer, and the reminder that helps to keep to it. */
export function InkTip({ watch: { tip, reminderDays }, onRemind }: Props) {
  const { t } = usePreferences();
  const [failure, setFailure] = useState<BridgeError | null>(null);
  if (!tip && reminderDays === null) return null;
  const remind = (days: number | null) => {
    setFailure(null);
    onRemind(days).catch((error: unknown) => setFailure(error instanceof BridgeError ? error : new BridgeError('error.unexpected')));
  };
  const share = tip && t(tip.cause === 'turnedOn' ? 'ink.tip.standby.share' : 'ink.tip.rest.share', { percent: `${tip.percent}` });
  const isRest = tip?.cause === 'printAfterRest' && tip.days !== null;
  return (
    <PageGroup title={t(tip ? 'ink.tip' : 'ink.reminder.title')}>
      {tip && isRest && (
        <Message tone="info" title={t('ink.tip.rest', { days: `${tip.days}` })} text={share!}>
          {reminderDays !== tip.days && (
            <Button kind="main" onClick={() => remind(tip.days)}>
              {t('ink.remind')}
            </Button>
          )}
        </Message>
      )}
      {tip && !isRest && <Message tone="info" title={t('ink.tip.standby')} text={share!} />}
      {reminderDays !== null && (
        <Message tone="ok" title={t('ink.reminder')} text={t('ink.reminder.when', { days: `${reminderDays}` })}>
          <Button onClick={() => remind(null)}>{t('ink.reminder.stop')}</Button>
        </Message>
      )}
      {failure && <Message title={t(failure.code)} />}
    </PageGroup>
  );
}
