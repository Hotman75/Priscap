import { useEffect, useRef, useState } from 'react';
import type { AppInfo } from '../bridge';
import './app.css';
import { CopyScreen } from './copy/CopyScreen';
import { homeSection, type Section, sections } from './navigation/sections';
import { useKeptFocus } from './navigation/useKeptFocus';
import { usePreferences } from './preferences/preferences';
import { PreferencesDialog } from './preferences/PreferencesDialog';
import { PrintScreen } from './print/PrintScreen';
import { useDrop } from './print/useDrop';
import { usePrintDesk } from './print/usePrintDesk';
import type { PrinterPage } from './printer/pages';
import { PrinterSection } from './printer/PrinterSection';
import { usePrinters } from './printers/printers';
import { ScanScreen } from './scan/ScanScreen';
import { usePaperDesks } from './scan/usePaperDesks';
import { PlaceholderScreen } from './screens/PlaceholderScreen';
import { TopBar } from './shell/TopBar';
import { UpdateBanner } from './updates/UpdateBanner';
import { UpdateDialog } from './updates/UpdateDialog';
import { useUpdates } from './updates/useUpdates';

export function App({ info }: { info: AppInfo }) {
  const [section, setSection] = useState(homeSection);
  const [printerPage, setPrinterPage] = useState<PrinterPage>('home');
  const [preferencesOpen, setPreferencesOpen] = useState(false);
  const [updateOpen, setUpdateOpen] = useState(false);
  const { bridge, selected } = usePrinters();
  const { settings } = usePreferences();
  const desk = usePrintDesk(bridge, selected?.id ?? null, settings.inkSaving);
  const paper = usePaperDesks(bridge, selected?.id ?? null, desk.run, section);
  const updates = useUpdates(bridge);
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

  const openFile = () => {
    navigate('print');
    desk.file.choose();
  };
  const printScan = () => {
    navigate('print');
    desk.file.take(async () => {
      await paper.scan.pages.settled();
      return bridge.call('pages.toPrint', { desk: 'scan' });
    });
  };

  const isDropping = useDrop((files) => {
    navigate('print');
    desk.drop(files);
  });

  return (
    <div className="app" data-dropping={isDropping || undefined}>
      <TopBar
        name={info.name}
        iconUrl={info.iconUrl}
        current={section}
        onNavigate={navigate}
        onAddPrinter={() => openPrinterPage('add')}
        onOpenPreferences={() => setPreferencesOpen(true)}
      />
      <UpdateBanner updates={updates} name={info.name} version={info.version} onOpen={() => setUpdateOpen(true)} />
      <main ref={main} tabIndex={-1}>
        {section === 'printer' ? (
          <PrinterSection page={printerPage} onOpen={openPrinterPage} onNavigate={navigate} />
        ) : section === 'print' ? (
          <PrintScreen desk={desk} onAddPrinter={() => openPrinterPage('add')} onHelp={() => openPrinterPage('troubleshooting')} />
        ) : section === 'scan' ? (
          <ScanScreen {...paper.scan} onPrint={printScan} onAddPrinter={() => openPrinterPage('add')} onOpenFile={openFile} />
        ) : section === 'copy' ? (
          <CopyScreen
            desk={paper.copy}
            onAddPrinter={() => openPrinterPage('add')}
            onOpenFile={openFile}
            onHelp={() => openPrinterPage('troubleshooting')}
          />
        ) : (
          <PlaceholderScreen {...sections.find(({ id }) => id === section)!} />
        )}
      </main>
      <PreferencesDialog
        info={info}
        updates={updates}
        isOpen={preferencesOpen}
        onOpenUpdate={() => {
          setPreferencesOpen(false);
          setUpdateOpen(true);
        }}
        onClose={() => setPreferencesOpen(false)}
      />
      <UpdateDialog
        name={info.name}
        offer={updates.state?.offer ?? null}
        isOpen={updateOpen}
        onInstall={() => {
          setUpdateOpen(false);
          updates.install();
        }}
        onPostpone={() => {
          setUpdateOpen(false);
          updates.postpone();
        }}
        onClose={() => setUpdateOpen(false)}
      />
    </div>
  );
}
