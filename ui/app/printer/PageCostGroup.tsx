import type { PrinterCard } from '../../bridge';
import { Message } from '../../design-system/components/Message';
import { PageGroup } from '../../design-system/components/Page';
import { usePreferences } from '../preferences/preferences';
import { usePrinters } from '../printers/printers';
import { supplyName } from '../printers/wording';
import { CartridgePriceRow } from './CartridgePriceRow';
import { numbered } from './costWording';
import { useCosts } from './useCosts';

/** What a page costs, from the price of the cartridges and the pages they really print. */
export function PageCostGroup({ printer }: { printer: PrinterCard }) {
  const { t } = usePreferences();
  const { bridge } = usePrinters();
  const { data: costs, failure, write } = useCosts('printers.pageCosts', printer);

  if (failure && !costs) return <PageGroup title={t('ink.cost')}><Message title={t(failure.code)} /></PageGroup>;
  if (!costs || costs.cartridges.length === 0) return null;

  const setPrice = (cartridge: string, amount: number | null) => write(() => bridge.call('printers.setCartridgePrice', { id: printer.id, cartridge, amount }));
  const names = numbered(costs.cartridges.map((cost) => supplyName(cost, t)));
  return (
    <PageGroup title={t('ink.cost')}>
      <ul className="ink-costs">
        {costs.cartridges.map((cost, index) => (
          <CartridgePriceRow key={cost.cartridge} cost={cost} name={names[index]!} countsPages={costs.countsPages} currency={costs.currency} onPrice={(amount) => setPrice(cost.cartridge, amount)} />
        ))}
      </ul>
      <p className="page-note">{t('ink.cost.how')}</p>
    </PageGroup>
  );
}
