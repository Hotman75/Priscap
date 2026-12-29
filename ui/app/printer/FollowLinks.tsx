import type { PrinterCard } from '../../bridge';
import { List, Row } from '../../design-system/components/List';
import { PageGroup } from '../../design-system/components/Page';
import { usePreferences } from '../preferences/preferences';
import { useFormats } from '../preferences/useFormats';
import { cartridgeTitle, numbered } from './costWording';
import type { PrinterPage } from './pages';
import { useCosts } from './useCosts';

/** To the log of the cartridges and to the comparison, for a printer that lets them be followed. */
export function FollowLinks({ printer, onOpen }: { printer: PrinterCard; onOpen(page: PrinterPage): void }) {
  const { t } = usePreferences();
  const { dayOfYear, roundedPrice } = useFormats();
  // The rest of the page does not need them: a failure is told by the screens themselves.
  const { data: log } = useCosts('printers.cartridgeLog', printer);
  const { data: costs } = useCosts('printers.costComparison', printer);

  const hasLog = log !== undefined && log.cartridges.length > 0;
  const hasComparison = costs !== undefined && costs.state !== 'unmeasured';
  if (!hasLog && !hasComparison) return null;

  const titles = numbered(log?.cartridges.map((cartridge) => cartridgeTitle(cartridge, t)) ?? []);
  const newest = log?.cartridges
    .flatMap(({ stays }, index) => stays.filter(({ until, isFirst }) => until === null && !isFirst).map(({ since }) => ({ since, name: titles[index]! })))
    .sort((one, other) => other.since - one.since)[0];
  const spent = costs?.state === 'ready' ? costs.spending?.perMonth : undefined;

  return (
    <PageGroup title={t('follow.title')}>
      <List label={t('follow.title')}>
        {hasLog && (
          <Row title={t('cartridges.log')} note={newest && t('cartridges.log.note', { name: newest.name, day: dayOfYear(new Date(newest.since)) })} onPress={() => onOpen('cartridge-log')} />
        )}
        {hasComparison && (
          <Row title={t('costs.title')} note={spent === undefined ? undefined : t('costs.link.note', { price: roundedPrice(spent, costs.currency) })} onPress={() => onOpen('compare-costs')} />
        )}
      </List>
    </PageGroup>
  );
}
