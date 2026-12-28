import { useEffect, useRef, useState } from 'react';
import type { AppInfo } from '../bridge';
import './app.css';
import { homeSection, type Section, sections } from './navigation/sections';
import { useKeptFocus } from './navigation/useKeptFocus';
import { PreferencesDialog } from './preferences/PreferencesDialog';
import { PrintScreen } from './print/PrintScreen';
import { useDrop } from './print/useDrop';
import { usePrintDesk } from './print/usePrintDesk';
import type { PrinterPage } from './printer/pages';
import { PrinterSection } from './printer/PrinterSection';
import { usePrinters } from './printers/printers';
import { PlaceholderScreen } from './screens/PlaceholderScreen';
import { TopBar } from './shell/TopBar';

export function App({ info }: { info: AppInfo }) {
  const [section, setSection] = useState(homeSection);
  const [printerPage, setPrinterPage] = useState<PrinterPage>('home');
  const [preferencesOpen, setPreferencesOpen] = useState(false);
  const { bridge, selected } = usePrinters();
  const desk = usePrintDesk(bridge, selected?.id ?? null);
  const main = useRef<HTMLElement>(null);

  useKeptFocus(main);
  useEffect(() => {
    main.current?.scrollTo(0, 0);
  }, [section, printerPage, selected?.id]);

  // Always from its first page, even from one of its own pages.
  const navigate = (next: Section) => {
    setSection(next);
    setPrinterPage('home');
  };
  const openPrinterPage = (page: PrinterPage) => {
    setSection('printer');
    setPrinterPage(page);
  };

  const isDropping = useDrop((files) => {
    navigate('print');
    desk.file.drop(files);
  });

  return (
    <div className="app" data-dropping={isDropping || undefined}>
      <TopBar
        iconUrl={info.iconUrl}
        current={section}
        onNavigate={navigate}
        onAddPrinter={() => openPrinterPage('add')}
        onOpenPreferences={() => setPreferencesOpen(true)}
      />
      <main ref={main} tabIndex={-1}>
        {section === 'printer' ? (
          <PrinterSection page={printerPage} onOpen={openPrinterPage} onNavigate={navigate} />
        ) : section === 'print' ? (
          <PrintScreen desk={desk} onAddPrinter={() => openPrinterPage('add')} onHelp={() => openPrinterPage('troubleshooting')} />
        ) : (
          <PlaceholderScreen {...sections.find(({ id }) => id === section)!} />
        )}
      </main>
      <PreferencesDialog info={info} isOpen={preferencesOpen} onClose={() => setPreferencesOpen(false)} />
    </div>
  );
}
