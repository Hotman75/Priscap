import { FileWarning } from 'lucide-react';
import type { PrinterCard } from '../../bridge';
import { List, Row } from '../../design-system/components/List';
import { Message } from '../../design-system/components/Message';
import { Page } from '../../design-system/components/Page';
import { usePreferences } from '../preferences/preferences';
import { describePrinter, hasSupplyLevel } from '../printers/wording';
import { BuyLink } from './BuyLink';
import { CartridgeTroubleLinks } from './CartridgeTroubleLinks';
import { FollowLinks } from './FollowLinks';
import { InkAdvice } from './InkAdvice';
import { InkPrintsLink } from './InkPrintsLink';
import { InkUpkeep } from './InkUpkeep';
import './maintenance-screen.css';
import { PageCostGroup } from './PageCostGroup';
import type { PrinterPage } from './pages';
import { PlanCartridge } from './PlanCartridge';
import { SupplyLevels } from './SupplyLevels';

interface Props {
  printer: PrinterCard;
  onBack(): void;
  onOpen(page: PrinterPage): void;
}

export function MaintenanceScreen({ printer, onBack, onOpen }: Props) {
  const { t } = usePreferences();
  const onOpenPrints = () => onOpen('ink-prints');
  const { supplies, state } = printer.health;
  const isAnswering = state !== 'unreachable';
  const absence = describePrinter(printer, t);

  return (
    <Page title={t('printer.maintenance')} back={{ text: t('common.back'), onPress: onBack }}>
      {!isAnswering && <Message title={absence.title} text={absence.text} />}
      {isAnswering && supplies.some(hasSupplyLevel) && (
        <div className="maintenance-levels">
          <SupplyLevels supplies={supplies} />
          <p className="page-note">{t('ink.estimates')}</p>
        </div>
      )}
      {isAnswering && state !== 'checking' && !supplies.some(hasSupplyLevel) && (
        <Message tone="info" title={t('ink.unknownTitle')} text={t('ink.unknown')} />
      )}
      {isAnswering && <PlanCartridge printer={printer} />}
      <BuyLink printer={printer} onPress={() => onOpen('supplies-to-buy')} />
      <List>
        <Row icon={FileWarning} title={t('wrongPages.title')} note={t(printer.hasInk === false ? 'wrongPages.link.toner' : 'wrongPages.link')} onPress={() => onOpen('wrong-pages')} />
      </List>
      <CartridgeTroubleLinks printer={printer} onOpen={onOpen} />
      <FollowLinks printer={printer} onOpen={onOpen} />
      <PageCostGroup printer={printer} />
      {printer.hasInk && (
        <>
          {isAnswering ? <InkUpkeep printerId={printer.id} onOpenPrints={onOpenPrints} /> : <InkPrintsLink printerId={printer.id} onPress={onOpenPrints} />}
          <InkAdvice />
        </>
      )}
      {printer.hasInk === false && <p>{t('ink.toner')}</p>}
    </Page>
  );
}
