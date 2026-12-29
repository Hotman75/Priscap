import { useEffect, useRef, useState } from 'react';
import { BridgeError, type PageCosts, type PrinterCard } from '../../bridge';
import { Message } from '../../design-system/components/Message';
import { PageGroup } from '../../design-system/components/Page';
import { usePreferences } from '../preferences/preferences';
import { usePrinters } from '../printers/printers';
import { supplyName } from '../printers/wording';
import { CartridgePriceRow } from './CartridgePriceRow';

/** What a page costs, from the price of the cartridges and the pages they really print. */
export function PageCostGroup({ printer: { id, health } }: { printer: PrinterCard }) {
  const { t } = usePreferences();
  const { bridge } = usePrinters();
  const [costs, setCosts] = useState<PageCosts>();
  const [failure, setFailure] = useState<BridgeError | null>(null);
  // The cartridges may become known, or drop, while this is shown.
  const levels = health.supplies.map(({ colors, percent }) => `${colors.join()}:${percent}`).join(' ');

  // Answers may cross: only that of the last request is shown.
  const lastRequest = useRef(0);
  const lastWriting = useRef<Promise<unknown>>(Promise.resolve());

  useEffect(() => {
    const read = () => {
      const request = ++lastRequest.current;
      const isLast = () => request === lastRequest.current;
      bridge.call('printers.pageCosts', { id }).then(
        (costs) => isLast() && (setCosts(costs), setFailure(null)),
        (error: unknown) => isLast() && setFailure(error instanceof BridgeError ? error : new BridgeError('error.unexpected')),
      );
    };
    read();
    const stop = bridge.on('printers.pageCostsChanged', (changed) => changed.id === id && read());
    return () => {
      stop();
      lastRequest.current++;
    };
  }, [bridge, id, levels]);

  if (failure && !costs) return <PageGroup title={t('ink.cost')}><Message title={t(failure.code)} /></PageGroup>;
  if (!costs || costs.cartridges.length === 0) return null;

  const setPrice = (cartridge: string, amount: number | null) => {
    const writing = lastWriting.current.then(async () => {
      const written = await bridge.call('printers.setCartridgePrice', { id, cartridge, amount });
      lastRequest.current++;
      setCosts(written);
    });
    lastWriting.current = writing.catch(() => undefined);
    return writing;
  };
  const names = costs.cartridges.map((cost) => supplyName(cost, t));
  // Two cartridges of the same color are told apart by their number.
  const nameOf = (index: number) => {
    const name = names[index]!;
    return names.filter((other) => other === name).length > 1 ? `${name} ${names.slice(0, index + 1).filter((other) => other === name).length}` : name;
  };
  return (
    <PageGroup title={t('ink.cost')}>
      <ul className="ink-costs">
        {costs.cartridges.map((cost, index) => (
          <CartridgePriceRow key={cost.cartridge} cost={cost} name={nameOf(index)} countsPages={costs.countsPages} currency={costs.currency} onPrice={(amount) => setPrice(cost.cartridge, amount)} />
        ))}
      </ul>
      <p className="page-note">{t('ink.cost.how')}</p>
    </PageGroup>
  );
}
