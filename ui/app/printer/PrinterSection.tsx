import type { GuideKind } from '../guides/guides';
import type { Section } from '../navigation/sections';
import { usePrinters } from '../printers/printers';
import { PlaceholderScreen } from '../screens/PlaceholderScreen';
import { AddScreen } from './AddScreen';
import { CartridgeLogScreen } from './CartridgeLogScreen';
import { CompareCostsScreen } from './CompareCostsScreen';
import { HomeScreen } from './HomeScreen';
import { InkPrintsScreen } from './InkPrintsScreen';
import { MaintenanceScreen } from './MaintenanceScreen';
import { comingPages, type PrinterPage } from './pages';
import { SentScreen } from './SentScreen';
import { SettingsScreen } from './SettingsScreen';
import { UnknownMessageScreen } from './UnknownMessageScreen';

interface Props {
  page: PrinterPage;
  onOpen(page: PrinterPage): void;
  onNavigate(section: Section): void;
  /** The printer that has just gone on printing, at the end of a guide. */
  goingAgain: string | null;
  onGuide(kind: GuideKind, printerId: string | null): void;
}

export function PrinterSection({ page, goingAgain, onOpen, onNavigate, onGuide }: Props) {
  const { selected } = usePrinters();
  const goHome = () => onOpen('home');
  // The same element in both cases: a search under way goes on.
  if (!selected || page === 'add') return <AddScreen onAdded={goHome} onBack={selected ? goHome : undefined} />;
  switch (page) {
    case 'home':
      return <HomeScreen key={selected.id} printer={selected} isGoingAgain={goingAgain === selected.id} onNavigate={onNavigate} onOpen={onOpen} onGuide={onGuide} />;
    case 'settings':
      return <SettingsScreen key={selected.id} printer={selected} onBack={goHome} />;
    case 'maintenance':
      return <MaintenanceScreen key={selected.id} printer={selected} onBack={goHome} onOpen={onOpen} />;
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
    default:
      return <PlaceholderScreen {...comingPages[page]} onBack={goHome} />;
  }
}
