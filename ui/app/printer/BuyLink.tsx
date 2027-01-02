import type { PrinterCard } from '../../bridge';
import { List, Row } from '../../design-system/components/List';
import { usePreferences } from '../preferences/preferences';

export function BuyLink({ printer, onPress }: { printer: PrinterCard; onPress(): void }) {
  const { t } = usePreferences();
  return (
    <List>
      <Row title={t(printer.hasInk === false ? 'buying.title.toner' : 'buying.title')} note={t('buying.link.note')} onPress={onPress} />
    </List>
  );
}
