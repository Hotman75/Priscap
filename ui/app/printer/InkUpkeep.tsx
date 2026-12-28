import { useEffect, useState } from 'react';
import type { InkUse } from '../../bridge';
import { Button } from '../../design-system/components/Button';
import { PageGroup } from '../../design-system/components/Page';
import { usePreferences } from '../preferences/preferences';
import { usePrinters } from '../printers/printers';
import { supplyName } from '../printers/wording';
import { InkCauses } from './InkCauses';
import { InkTip } from './InkTip';
import { ShareBars } from './ShareBars';

/** Where the ink that never reached the paper went, when the printer tells it, and what would spare it. */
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
  const watch = use?.watch;
  const remind = (days: number | null) =>
    bridge
      .call('printers.remindOfPauses', { id: printerId, days })
      .then(() => setUse((shown) => (shown?.watch ? { ...shown, watch: { ...shown.watch, reminderDays: days } } : shown)));

  const total = (
    <PageGroup title={t('ink.upkeep')}>
      <p>{t('ink.upkeep.why')}</p>
      {use && use.cartridges.length > 0 && (
        <ShareBars shares={use.cartridges.map(({ colors, upkeepPercent }) => ({ name: supplyName({ name: '', kind: 'ink', colors }, t), percent: upkeepPercent }))} />
      )}
      <p className="page-note" role="status">
        {t(hasFailed ? 'ink.upkeep.noAnswer' : !use ? 'ink.upkeep.reading' : use.cartridges.length > 0 ? 'ink.upkeep.source' : 'ink.upkeep.unknown')}
      </p>
      {hasFailed && <Button onClick={retry}>{t('print.retry')}</Button>}
    </PageGroup>
  );

  if (!watch) return total;
  const causes = <InkCauses watch={watch} />;
  return (
    <>
      <InkTip watch={watch} onRemind={remind} />
      {watch.daysLeft > 0 ? <>{total}{causes}</> : <>{causes}{total}</>}
    </>
  );
}
