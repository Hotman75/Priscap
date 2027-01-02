import { useState } from 'react';
import type { GuideKind } from '../guides/guides';
import type { Section } from '../navigation/sections';
import { usePreferences } from '../preferences/preferences';
import { usePrinters } from '../printers/printers';
import { TroubleScreen } from '../trouble/TroubleScreen';
import { WrongPagesScreen } from '../upkeep/WrongPagesScreen';
import { AddScreen } from './AddScreen';
import { CartridgeChoiceScreen } from './CartridgeChoiceScreen';
import { CartridgeFlaggedScreen } from './CartridgeFlaggedScreen';
import { CartridgeLogScreen } from './CartridgeLogScreen';
import { CartridgeRefusedScreen } from './CartridgeRefusedScreen';
import { CompareCostsScreen } from './CompareCostsScreen';
import { DevicePageScreen } from './DevicePageScreen';
import { HomeScreen } from './HomeScreen';
import { InkPrintsScreen } from './InkPrintsScreen';
import { MaintenanceScreen } from './MaintenanceScreen';
import { OneCartridgeScreen } from './OneCartridgeScreen';
import type { PrinterPage } from './pages';
import { RefilledScreen } from './RefilledScreen';
import { SentScreen } from './SentScreen';
import { SettingsScreen } from './SettingsScreen';
import { SuppliesToBuyScreen } from './SuppliesToBuyScreen';
import { TonerLeftScreen } from './TonerLeftScreen';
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
  /** Several screens lead to the choice of cartridges, and to what to buy: each goes back to the right one. */
  const [choiceFrom, setChoiceFrom] = useState<PrinterPage>('settings');
  const openChoice = (from: PrinterPage) => {
    setChoiceFrom(from);
    onOpen('cartridge-choice');
  };
  const [buyingFrom, setBuyingFrom] = useState<PrinterPage>('maintenance');
  const openBuying = (from: PrinterPage) => {
    setBuyingFrom(from);
    onOpen('supplies-to-buy');
  };
  const goHome = () => onOpen('home');
  // The same element in both cases: a search under way goes on.
  if (!selected || page === 'add') return <AddScreen onAdded={goHome} onBack={selected ? goHome : undefined} />;
  switch (page) {
    case 'home':
      return <HomeScreen key={selected.id} printer={selected} isGoingAgain={goingAgain === selected.id} onNavigate={onNavigate} onOpen={onOpen} onPhone={onPhone} onGuide={onGuide} />;
    case 'settings':
      return <SettingsScreen key={selected.id} printer={selected} onBack={goHome} onOpen={(next) => (next === 'cartridge-choice' ? openChoice('settings') : onOpen(next))} />;
    case 'device-page':
      return <DevicePageScreen key={selected.id} app={app} printer={selected} onBack={() => onOpen('settings')} />;
    case 'cartridge-choice':
      return <CartridgeChoiceScreen key={selected.id} app={app} printer={selected} backText={t(choiceFrom === 'settings' ? 'devicePage.back' : 'common.back')} onBack={() => onOpen(choiceFrom)} onOpenPage={() => onOpen('updates-page')} />;
    case 'updates-page':
      return <DevicePageScreen key={selected.id} app={app} printer={selected} backText={t('common.back')} onBack={() => onOpen('cartridge-choice')} />;
    case 'maintenance':
      return <MaintenanceScreen key={selected.id} printer={selected} onBack={goHome} onOpen={(next) => (next === 'supplies-to-buy' ? openBuying('maintenance') : onOpen(next))} />;
    case 'supplies-to-buy':
      return <SuppliesToBuyScreen key={selected.id} app={app} printer={selected} backText={t(buyingFrom === 'maintenance' ? 'printer.maintenance' : 'common.back')} onBack={() => onOpen(buyingFrom)} onOtherBrand={() => openChoice('supplies-to-buy')} />;
    case 'cartridge-flagged':
      return <CartridgeFlaggedScreen key={selected.id} onBack={() => onOpen('maintenance')} onOpen={(next) => (next === 'cartridge-choice' ? openChoice('cartridge-flagged') : onOpen(next))} />;
    case 'cartridge-refused':
      return <CartridgeRefusedScreen key={selected.id} app={app} printer={selected} onBack={() => onOpen('maintenance')} onBuy={() => openBuying('cartridge-refused')} />;
    case 'cartridge-refilled':
      return <RefilledScreen key={selected.id} app={app} printer={selected} onBack={() => onOpen('maintenance')} />;
    case 'one-cartridge':
      return <OneCartridgeScreen key={selected.id} printer={selected} onBack={() => onOpen('maintenance')} onBuy={() => openBuying('one-cartridge')} />;
    case 'toner-continue':
      return <TonerLeftScreen key={selected.id} printer={selected} onBack={() => onOpen('maintenance')} onBuy={() => openBuying('toner-continue')} />;
    case 'ink-prints':
      return <InkPrintsScreen key={selected.id} printerId={selected.id} onBack={() => onOpen('maintenance')} />;
    case 'cartridge-log':
      return <CartridgeLogScreen key={selected.id} printer={selected} onBack={() => onOpen('maintenance')} />;
    case 'compare-costs':
      return <CompareCostsScreen key={selected.id} printer={selected} onBack={() => onOpen('maintenance')} />;
    case 'wrong-pages':
      return <WrongPagesScreen key={selected.id} app={app} printer={selected} onBack={() => onOpen('maintenance')} onHelp={() => onOpen('troubleshooting')} onGuide={onGuide} />;
    case 'sent':
      return <SentScreen key={selected.id} printer={selected} onBack={goHome} />;
    case 'message':
      return <UnknownMessageScreen key={selected.id} printer={selected} onBack={goHome} />;
    case 'troubleshooting':
      return <TroubleScreen key={selected.id} app={app} printer={selected} onBack={goHome} onGuide={onGuide} />;
  }
}
