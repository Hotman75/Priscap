import { useEffect, useState } from 'react';
import type { InkEstimate, InkUse } from '../../bridge';
import { Button } from '../../design-system/components/Button';
import { PageGroup } from '../../design-system/components/Page';
import type { Translate } from '../../locales/translate';
import { usePreferences } from '../preferences/preferences';
import { counted } from '../print/wording';
import { usePrinters } from '../printers/printers';
import { supplyName } from '../printers/wording';
import { InkCauses } from './InkCauses';
import { InkPrintsLink } from './InkPrintsLink';
import { InkTip } from './InkTip';
import { ShareBars } from './ShareBars';

/** The printer does not count the ink of its cleanings: its levels are compared with its pages. */
function estimateNote({ daysLeft, cartridges }: InkEstimate, t: Translate) {
  if (daysLeft > 0) return `${t('ink.estimate.how')} ${counted('ink.watching.left', daysLeft, t)}`;
  return t(cartridges.length > 0 ? 'ink.estimate.source' : 'ink.estimate.early');
}

/** Where the ink that never reached the paper went, when the printer tells it, and what would spare it. */
export function InkUpkeep({ printerId, onOpenPrints }: { printerId: string; onOpenPrints(): void }) {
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
  const cartridges = use?.estimate?.cartridges ?? use?.cartridges ?? [];
  const source = () => {
    if (hasFailed) return t('ink.upkeep.noAnswer');
    if (!use) return t('ink.upkeep.reading');
    if (use.estimate) return estimateNote(use.estimate, t);
    return t(cartridges.length > 0 ? 'ink.upkeep.source' : 'ink.upkeep.unknown');
  };
  const remind = (days: number | null) =>
    bridge
      .call('printers.remindOfPauses', { id: printerId, days })
      .then(() => setUse((shown) => (shown?.watch ? { ...shown, watch: { ...shown.watch, reminderDays: days } } : shown)));

  const total = (
    <PageGroup title={t('ink.upkeep')}>
      <p>{t('ink.upkeep.why')}</p>
      {cartridges.length > 0 && (
        <ShareBars shares={cartridges.map(({ colors, upkeepPercent }) => ({ name: supplyName({ name: '', kind: 'ink', colors }, t), percent: upkeepPercent }))} />
      )}
      <p className="page-note" role="status">
        {source()}
      </p>
      {hasFailed && <Button onClick={retry}>{t('print.retry')}</Button>}
      {/* The first count may be the one that was just read. */}
      <InkPrintsLink key={use ? 'read' : 'reading'} printerId={printerId} onPress={onOpenPrints} />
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
