import { useId } from 'react';
import type { PrinterCard } from '../../bridge';
import { Button } from '../../design-system/components/Button';
import { List } from '../../design-system/components/List';
import { Message } from '../../design-system/components/Message';
import { Page, PageGroup } from '../../design-system/components/Page';
import { usePreferences } from '../preferences/preferences';
import { useFormats } from '../preferences/useFormats';
import { usePrinters } from '../printers/printers';
import './cartridge-log-screen.css';
import { CartridgeStayRow } from './CartridgeStayRow';
import { cartridgeTitle, numbered } from './costWording';
import { useCosts } from './useCosts';

/** The cartridges that followed one another, each with its pages and its price. */
export function CartridgeLogScreen({ printer, onBack }: { printer: PrinterCard; onBack(): void }) {
  const { t } = usePreferences();
  const { dayOfYear } = useFormats();
  const { bridge } = usePrinters();
  const { data: log, failure, retry, write } = useCosts('printers.cartridgeLog', printer);
  const setPrice = (cartridge: string, since: number, amount: number | null) =>
    write(() => bridge.call('printers.setStayPrice', { id: printer.id, cartridge, since, amount }));

  const titlesId = useId();
  const titles = numbered(log?.cartridges.map((cartridge) => cartridgeTitle(cartridge, t)) ?? []);
  const isEmpty = log?.cartridges.length === 0;
  const isStarting = !isEmpty && log?.cartridges.every(({ stays }) => stays.every(({ isFirst }) => isFirst));

  return (
    <Page title={t('cartridges.log')} back={{ text: t('printer.maintenance'), onPress: onBack }}>
      {!log && failure && (
        <Message title={t('cartridges.failed')}>
          <Button onClick={retry}>{t('print.retry')}</Button>
        </Message>
      )}
      {isEmpty && <Message tone="info" title={t('cartridges.none')} text={t('cartridges.none.text')} />}
      {log?.cartridges.map(({ cartridge, stays }, index) => (
        <PageGroup key={cartridge} title={titles[index]!} titleId={`${titlesId}${index}`}>
          <List label={titles[index]}>
            {stays.map((stay) => (
              <CartridgeStayRow
                key={stay.since}
                stay={stay}
                titleId={`${titlesId}${index}`}
                currency={log.currency}
                onPrice={(amount) => setPrice(cartridge, stay.since, amount)}
              />
            ))}
          </List>
        </PageGroup>
      ))}
      {isStarting && <Message tone="info" title={t('cartridges.filling')} text={t(log?.countsPages ? 'cartridges.filling.text' : 'cartridges.filling.dates')} />}
      {!isStarting && !isEmpty && log?.since && <p className="page-note">{t('cartridges.how', { day: dayOfYear(new Date(log.since)) })}</p>}
      {log && !isEmpty && !log.countsPages && <p className="page-note">{t('cartridges.uncounted')}</p>}
    </Page>
  );
}
