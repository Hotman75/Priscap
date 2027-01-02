import { List, Row } from '../../design-system/components/List';
import { Message } from '../../design-system/components/Message';
import { Page, PageGroup } from '../../design-system/components/Page';
import { Steps } from '../../design-system/components/Steps';
import { usePreferences } from '../preferences/preferences';
import type { PrinterPage } from './pages';

/** The printer points out that a cartridge is not its own brand, and prints all the same. */
export function CartridgeFlaggedScreen({ onBack, onOpen }: { onBack(): void; onOpen(page: PrinterPage): void }) {
  const { t } = usePreferences();
  return (
    <Page title={t('flagged.title')} back={{ text: t('printer.maintenance'), onPress: onBack }}>
      <Message tone="info" isQuiet title={t('flagged.goOn')} text={t('flagged.text')} />
      <PageGroup title={t('flagged.do')}>
        <Steps label={t('flagged.do')} steps={[{ title: t('flagged.accept'), note: t('flagged.accept.note') }]} />
      </PageGroup>
      <List>
        <Row title={t('flagged.level')} note={t('flagged.level.note')} onPress={() => onOpen('cartridge-refilled')} />
        <Row title={t('cartridgeChoice.title')} note={t('flagged.choice.note')} onPress={() => onOpen('cartridge-choice')} />
        <Row title={t('flagged.refused')} note={t('flagged.refused.note')} onPress={() => onOpen('cartridge-refused')} />
      </List>
    </Page>
  );
}
