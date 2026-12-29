import { useEffect, useState } from 'react';
import type { InkOfPrints, MeasuredPrint } from '../../bridge';
import { Button } from '../../design-system/components/Button';
import { List } from '../../design-system/components/List';
import { Message } from '../../design-system/components/Message';
import { Page } from '../../design-system/components/Page';
import { usePreferences } from '../preferences/preferences';
import { useFormats } from '../preferences/useFormats';
import { counted } from '../print/wording';
import { usePrinters } from '../printers/printers';
import { supplyName } from '../printers/wording';
import './ink-prints-screen.css';
import { ShareBars } from './ShareBars';

/** A print may begin or be measured meanwhile. The printer itself is not asked. */
const readAgainAfter = 30_000;

function MeasuredRow({ print: { at, pages, cartridges } }: { print: MeasuredPrint }) {
  const { t } = usePreferences();
  const { moment, count } = useFormats();
  return (
    <li className="ink-print">
      <p>
        <b>{moment(new Date(at))}</b>
        <small>{counted('print.pageCount', pages, t, count(pages))}</small>
      </p>
      <ShareBars shares={cartridges.map(({ colors, pagePercent }) => ({ name: supplyName({ name: '', kind: 'ink', colors }, t), percent: pagePercent }))} />
    </li>
  );
}

/** For each print of the app, the share of the ink that reached the paper. */
export function InkPrintsScreen({ printerId, onBack }: { printerId: string; onBack(): void }) {
  const { t } = usePreferences();
  const { bridge } = usePrinters();
  const { count } = useFormats();
  const [read, setRead] = useState<InkOfPrints>();
  const [hasFailed, setHasFailed] = useState(false);
  const [attempt, setAttempt] = useState(0);
  const isMeasuring = read?.isMeasuring === true;

  useEffect(() => {
    let isShown = true;
    const ask = () =>
      bridge.call('printers.inkOfPrints', { id: printerId }).then(
        (answer) => isShown && setRead(answer),
        () => isShown && setHasFailed(true),
      );
    void ask();
    const timer = setInterval(() => void ask(), readAgainAfter);
    return () => {
      isShown = false;
      clearInterval(timer);
    };
  }, [bridge, printerId, attempt]);

  const retry = () => (setHasFailed(false), setAttempt(attempt + 1));
  const hasPrints = read !== undefined && read.prints.length > 0;

  return (
    <Page title={t('ink.prints')} back={{ text: t('printer.maintenance'), onPress: onBack }}>
      {!read && hasFailed && (
        <Message title={t('ink.prints.failed')}>
          <Button onClick={retry}>{t('print.retry')}</Button>
        </Message>
      )}
      {read && !read.countsInk && <Message tone="info" title={t('ink.prints.uncounted')} text={t('ink.prints.uncounted.text')} />}
      {hasPrints && <p className="page-note">{t('ink.prints.intro')}</p>}
      {isMeasuring && <Message tone="info" title={t('ink.prints.measuring')} text={t('ink.prints.measuring.text')} />}
      {hasPrints && (
        <>
          <List label={t('ink.prints')}>
            {read.prints.map((print) => (
              <MeasuredRow key={print.at} print={print} />
            ))}
          </List>
          <p className="page-note">{t('ink.prints.source')}</p>
        </>
      )}
      {read?.countsInk && !hasPrints && !isMeasuring && <Message tone="info" title={t('ink.prints.none')} text={t('ink.prints.none.text')} />}
      {read && read.unmeasured > 0 && (
        <Message tone="info" title={counted('ink.prints.unmeasured', read.unmeasured, t, count(read.unmeasured))} text={t('ink.prints.unmeasured.text')} />
      )}
    </Page>
  );
}
