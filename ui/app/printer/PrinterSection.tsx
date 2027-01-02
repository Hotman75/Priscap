import { useState } from 'react';
import type { GuideKind } from '../guides/guides';
import type { Section } from '../navigation/sections';
import { usePreferences } from '../preferences/preferences';
import { usePrinters } from '../printers/printers';
import { TroubleScreen } from '../trouble/TroubleScreen';
import { AddScreen } from './AddScreen';
import { CartridgeChoiceScreen } from './CartridgeChoiceScreen';
import { CartridgeLogScreen } from './CartridgeLogScreen';
import { CompareCostsScreen } from './CompareCostsScreen';
import { DevicePageScreen } from './DevicePageScreen';
import { HomeScreen } from './HomeScreen';
import { InkPrintsScreen } from './InkPrintsScreen';
import { MaintenanceScreen } from './MaintenanceScreen';
import type { PrinterPage } from './pages';
import { SentScreen } from './SentScreen';
import { SettingsScreen } from './SettingsScreen';
import { SuppliesToBuyScreen } from './SuppliesToBuyScreen';
import { UnknownMessageScreen } from './UnknownMessageScreen';

interface Props {
  app: { name: string; version: string };
  page: PrinterPage;
  onOpen(page: PrinterPage): void;
  onNavigate(section: Section): void;
  onPhone(): void;
  /** The printer that has just gone on printing, at the end of a guide. */
  goingAgain: string | null;
  onGuide(kind: GuideKind, printerId: string | null): void;
}

export function PrinterSection({ app, page, goingAgain, onOpen, onNavigate, onPhone, onGuide }: Props) {
  const { t } = usePreferences();
  const { selected } = usePrinters();
  /** Two screens lead to the choice of cartridges: it goes back to the right one. */
  const [isBuying, setBuying] = useState(false);
  const openChoice = (isFromBuying: boolean) => {
    setBuying(isFromBuying);
    onOpen('cartridge-choice');
  };
  const goHome = () => onOpen('home');
  // The same element in both cases: a search under way goes on.
  if (!selected || page === 'add') return <AddScreen onAdded={goHome} onBack={selected ? goHome : undefined} />;
  switch (page) {
    case 'home':
      return <HomeScreen key={selected.id} printer={selected} isGoingAgain={goingAgain === selected.id} onNavigate={onNavigate} onOpen={onOpen} onPhone={onPhone} onGuide={onGuide} />;
    case 'settings':
      return <SettingsScreen key={selected.id} printer={selected} onBack={goHome} onOpen={(next) => (next === 'cartridge-choice' ? openChoice(false) : onOpen(next))} />;
    case 'device-page':
      return <DevicePageScreen key={selected.id} app={app} printer={selected} onBack={() => onOpen('settings')} />;
    case 'cartridge-choice':
      return <CartridgeChoiceScreen key={selected.id} app={app} printer={selected} backText={t(isBuying ? 'common.back' : 'devicePage.back')} onBack={() => onOpen(isBuying ? 'supplies-to-buy' : 'settings')} onOpenPage={() => onOpen('updates-page')} />;
    case 'updates-page':
      return <DevicePageScreen key={selected.id} app={app} printer={selected} backText={t('common.back')} onBack={() => onOpen('cartridge-choice')} />;
    case 'maintenance':
      return <MaintenanceScreen key={selected.id} printer={selected} onBack={goHome} onOpen={onOpen} />;
    case 'supplies-to-buy':
      return <SuppliesToBuyScreen key={selected.id} app={app} printer={selected} onBack={() => onOpen('maintenance')} onOtherBrand={() => openChoice(true)} />;
    case 'ink-prints':
      return <InkPrintsScreen key={selected.id} printerId={selected.id} onBack={() => onOpen('maintenance')} />;
    case 'cartridge-log':
      return <CartridgeLogScreen key={selected.id} printer={selected} onBack={() => onOpen('maintenance')} />;
    case 'compare-costs':
      return <CompareCostsScreen key={selected.id} printer={selected} onBack={() => onOpen('maintenance')} />;
    case 'sent':
      return <SentScreen key={selected.id} printer={selected} onBack={goHome} />;
    case 'message':
      return <UnknownMessageScreen key={selected.id} printer={selected} onBack={goHome} />;
    case 'troubleshooting':
      return <TroubleScreen key={selected.id} app={app} printer={selected} onBack={goHome} onGuide={onGuide} />;
  }
}
