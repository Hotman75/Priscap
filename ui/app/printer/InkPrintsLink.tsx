import { useEffect, useState } from 'react';
import { List, Row } from '../../design-system/components/List';
import { usePreferences } from '../preferences/preferences';
import { usePrinters } from '../printers/printers';

/** Shown once the ink of the printer was counted, even while it is off: the measures are kept on this computer. */
export function InkPrintsLink({ printerId, onPress }: { printerId: string; onPress(): void }) {
  const { t } = usePreferences();
  const { bridge } = usePrinters();
  const [isCounted, setIsCounted] = useState(false);

  useEffect(() => {
    let isShown = true;
    bridge.call('printers.inkOfPrints', { id: printerId }).then(
      ({ countsInk }) => isShown && setIsCounted(countsInk),
      // The rest of the page does not need it.
      () => {},
    );
    return () => void (isShown = false);
  }, [bridge, printerId]);

  if (!isCounted) return null;
  return (
    <List>
      <Row title={t('ink.prints')} onPress={onPress} />
    </List>
  );
}
