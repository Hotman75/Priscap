import { useEffect, useState } from 'react';
import { Button } from '../../design-system/components/Button';
import { Message } from '../../design-system/components/Message';
import { usePreferences } from '../preferences/preferences';
import { usePrinters } from '../printers/printers';

/** The day after two cleanings, on the home screen: time to look again. */
export function TestPageReminder({ printerId, onOpen }: { printerId: string; onOpen(): void }) {
  const { t } = usePreferences();
  const { bridge } = usePrinters();
  const [isDue, setDue] = useState(false);

  useEffect(() => {
    const asked = new AbortController();
    let timer: ReturnType<typeof setTimeout> | undefined;
    bridge.call('upkeep.read', { id: printerId }, asked.signal).then(
      ({ remindAt }) => {
        if (asked.signal.aborted || remindAt === null) return;
        timer = setTimeout(() => setDue(true), Math.max(0, remindAt - Date.now()));
      },
      () => {},
    );
    return () => {
      asked.abort();
      clearTimeout(timer);
    };
  }, [bridge, printerId]);

  if (!isDue) return null;
  const forget = () => {
    setDue(false);
    // Not written: it comes back next time, which is better than never.
    bridge.call('upkeep.remind', { id: printerId, isWanted: false }).catch(() => {});
  };
  return (
    <Message isBanner tone="info" title={t('reminder.title')} text={t('reminder.text')}>
      <Button
        onClick={() => {
          forget();
          onOpen();
        }}
      >
        {t('reminder.open')}
      </Button>
      <Button onClick={forget}>{t('common.gotIt')}</Button>
    </Message>
  );
}
