import { useEffect, useState } from 'react';
import type { PrinterCard, RefillableCartridge } from '../../bridge';
import { Button } from '../../design-system/components/Button';
import { Message } from '../../design-system/components/Message';
import { usePreferences } from '../preferences/preferences';
import { usePrinters } from '../printers/printers';
import { supplyNames } from '../printers/wording';

/** Warns on the home screen before a refilled cartridge runs out. */
export function EndingRefills({ printer, onOpen }: { printer: PrinterCard; onOpen(): void }) {
  const { t } = usePreferences();
  const { bridge, readRefills, markRefillsRead } = usePrinters();
  const [ending, setEnding] = useState<readonly RefillableCartridge[]>([]);
  const { id, health } = printer;

  useEffect(() => {
    const asked = new AbortController();
    // The screen of the estimate tells a failure: here it would only worry.
    bridge.call('printers.endingRefills', { id }, asked.signal).then(
      ({ cartridges }) => !asked.signal.aborted && setEnding(cartridges),
      () => {},
    );
    return () => asked.abort();
    // Once it has finished printing, there is less left.
  }, [bridge, id, health.state]);

  // Refilled again, it is another warning.
  const keyOf = ({ key, estimate }: RefillableCartridge) => `${id} ${key} ${estimate?.at}`;
  const unread = ending.filter((cartridge) => !readRefills.has(keyOf(cartridge)));
  if (unread.length === 0) return null;
  return (
    <Message isBanner title={t('refills.ending', { names: supplyNames(unread.map(({ supply }) => supply), t) })} text={t('refills.ending.text')}>
      <Button onClick={onOpen}>{t('refills.ending.open')}</Button>
      <Button onClick={() => markRefillsRead(unread.map(keyOf))}>{t('common.gotIt')}</Button>
    </Message>
  );
}
