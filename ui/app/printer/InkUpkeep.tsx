import { useEffect, useState } from 'react';
import type { InkUse } from '../../bridge';
import { Button } from '../../design-system/components/Button';
import { PageGroup } from '../../design-system/components/Page';
import { usePreferences } from '../preferences/preferences';
import { usePrinters } from '../printers/printers';
import { supplyName } from '../printers/wording';

/** The share of the ink that never reached the paper, when the printer tells it. */
export function InkUpkeep({ printerId }: { printerId: string }) {
  const { t } = usePreferences();
  const { bridge } = usePrinters();
  const [use, setUse] = useState<InkUse>();
  const [hasFailed, setHasFailed] = useState(false);
  const [attempt, setAttempt] = useState(0);

  useEffect(() => {
    let isShown = true;
    bridge.call('printers.inkUse', { id: printerId }).then(
      (read) => isShown && setUse(read),
      () => isShown && setHasFailed(true),
    );
    return () => void (isShown = false);
  }, [bridge, printerId, attempt]);

  const retry = () => (setHasFailed(false), setAttempt(attempt + 1));

  return (
    <PageGroup title={t('ink.upkeep')}>
      <p>{t('ink.upkeep.why')}</p>
      {use && use.cartridges.length > 0 && (
        <ul className="ink-upkeep">
          {use.cartridges.map(({ colors, upkeepPercent }, place) => (
            <li key={place}>
              <span>{supplyName({ name: '', kind: 'ink', colors }, t)}</span>
              <span className="ink-upkeep-bar" aria-hidden>
                <span style={{ width: `${upkeepPercent}%` }} />
              </span>
              <b>{t('supply.percent', { percent: `${upkeepPercent}` })}</b>
            </li>
          ))}
        </ul>
      )}
      <p className="page-note" role="status">
        {t(hasFailed ? 'ink.upkeep.noAnswer' : !use ? 'ink.upkeep.reading' : use.cartridges.length > 0 ? 'ink.upkeep.source' : 'ink.upkeep.unknown')}
      </p>
      {hasFailed && <Button onClick={retry}>{t('print.retry')}</Button>}
    </PageGroup>
  );
}
