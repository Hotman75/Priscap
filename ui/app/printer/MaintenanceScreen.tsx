import type { PrinterCard } from '../../bridge';
import { Message } from '../../design-system/components/Message';
import { Page } from '../../design-system/components/Page';
import { usePreferences } from '../preferences/preferences';
import { describePrinter, hasSupplyLevel } from '../printers/wording';
import { InkAdvice } from './InkAdvice';
import { InkPrintsLink } from './InkPrintsLink';
import { InkUpkeep } from './InkUpkeep';
import './maintenance-screen.css';
import { PageCostGroup } from './PageCostGroup';
import { PlanCartridge } from './PlanCartridge';
import { SupplyLevels } from './SupplyLevels';

interface Props {
  printer: PrinterCard;
  onBack(): void;
  onOpenPrints(): void;
}

export function MaintenanceScreen({ printer, onBack, onOpenPrints }: Props) {
  const { t } = usePreferences();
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
