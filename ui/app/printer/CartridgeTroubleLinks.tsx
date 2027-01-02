import type { PrinterCard } from '../../bridge';
import { List, Row } from '../../design-system/components/List';
import { PageGroup } from '../../design-system/components/Page';
import { usePreferences } from '../preferences/preferences';
import { cartridgeToTakeOut, hasEndingToner } from './cartridgeTrouble';
import type { PrinterPage } from './pages';

/** To what helps when a cartridge is not taken, not read or at its end. */
export function CartridgeTroubleLinks({ printer, onOpen }: { printer: PrinterCard; onOpen(page: PrinterPage): void }) {
  const { t } = usePreferences();
  const { health } = printer;
  return (
    <PageGroup title={t('cartridgeTrouble.title')}>
      <List label={t('cartridgeTrouble.title')}>
        <Row title={t('flagged.title')} note={t('flagged.link')} onPress={() => onOpen('cartridge-flagged')} />
        <Row title={t('refused.title')} note={t('refused.link')} onPress={() => onOpen('cartridge-refused')} />
        <Row title={t('refills.title')} note={t('refills.link')} onPress={() => onOpen('cartridge-refilled')} />
        {cartridgeToTakeOut(health) && <Row title={t('oneCartridge.title')} note={t('oneCartridge.link')} onPress={() => onOpen('one-cartridge')} />}
        {hasEndingToner(health) && <Row title={t('tonerLeft.title')} note={t('tonerLeft.link')} onPress={() => onOpen('toner-continue')} />}
      </List>
    </PageGroup>
  );
}
