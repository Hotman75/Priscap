import { useEffect, useRef, useState } from 'react';
import type { AppInfo } from '../bridge';
import { ConfirmDialog } from '../design-system/components/ConfirmDialog';
import './app.css';
import { CopyScreen } from './copy/CopyScreen';
import type { GuideKind } from './guides/guides';
import { GuideScreen } from './guides/GuideScreen';
import { homeSection, type Section, sections } from './navigation/sections';
import { useKeptFocus } from './navigation/useKeptFocus';
import { usePreferences } from './preferences/preferences';
import { PreferencesDialog } from './preferences/PreferencesDialog';
import { PrintScreen } from './print/PrintScreen';
import { useDrop } from './print/useDrop';
import { usePrintDesk } from './print/usePrintDesk';
import { PhoneScreen } from './phone/PhoneScreen';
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
  /** Shown over the section, which is found again as it was. No printer: it cannot say whether the moves were enough. */
  const [guide, setGuide] = useState<{ kind: GuideKind; printerId: string | null } | null>(null);
  /** Over the section too: files come from a phone. */
  const [phoneOpen, setPhoneOpen] = useState(false);
  /** The printer that went on printing at the end of a guide: its page says so. */
  const [goingAgain, setGoingAgain] = useState<string | null>(null);
  const [preferencesOpen, setPreferencesOpen] = useState(false);
  const [updateOpen, setUpdateOpen] = useState(false);
  const { bridge, all, selected } = usePrinters();
  const { t, settings } = usePreferences();
  const desk = usePrintDesk(bridge, selected?.id ?? null, settings.inkSaving);
  const paper = usePaperDesks(bridge, selected?.id ?? null, desk.run, section);
  const updates = useUpdates(bridge);
  const main = useRef<HTMLElement>(null);

  // On the page of a printer, the guide was about that one.
  if (guide && section === 'printer' && guide.printerId !== selected?.id) setGuide(null);

  useKeptFocus(main);
  useEffect(() => {
    main.current?.scrollTo(0, 0);
  }, [section, printerPage, selected?.id, guide, phoneOpen]);

  // Always from its first page, even from one of its own pages.
  const navigate = (next: Section) => {
    setSection(next);
    setPrinterPage('home');
    setGuide(null);
    setPhoneOpen(false);
    setGoingAgain(null);
  };
  const openPrinterPage = (page: PrinterPage) => {
    setSection('printer');
    setPrinterPage(page);
    setGuide(null);
    setPhoneOpen(false);
    setGoingAgain(null);
  };

  const openGuide = (kind: GuideKind, printerId: string | null) => {
    setGuide({ kind, printerId });
    setGoingAgain(null);
  };

  /** What was received stays with the phone for as long as the user has not agreed to replace what is open. */
  const prepareReceived = () =>
    desk.receive(async (most) => {
      const taken = await bridge.call('phone.take', { most });
      navigate('print');
      return taken;
    });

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

  const backText = t(section === 'printer' ? 'common.back' : `nav.${section}`);
  const guided = guide && all.find(({ id }) => id === guide.printerId);
  const endGuide = () => {
    if (guided?.health.state === 'busy') setGoingAgain(guided.id);
    setGuide(null);
  };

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
        {guide ? (
          <GuideScreen
            kind={guide.kind}
            printer={guided ?? undefined}
            backText={backText}
            onBack={() => setGuide(null)}
            onSettled={endGuide}
            onHelp={() => openPrinterPage('troubleshooting')}
          />
        ) : phoneOpen ? (
          <PhoneScreen bridge={bridge} backText={backText} onBack={() => setPhoneOpen(false)} onPrepare={prepareReceived} onChooseFile={openFile} />
        ) : section === 'printer' ? (
          <PrinterSection
            app={info}
            page={printerPage}
            goingAgain={goingAgain}
            onOpen={openPrinterPage}
            onNavigate={navigate}
            onPhone={() => setPhoneOpen(true)}
            onGuide={openGuide}
          />
        ) : section === 'print' ? (
          <PrintScreen
            desk={desk}
            onAddPrinter={() => openPrinterPage('add')}
            onPhone={() => setPhoneOpen(true)}
            onHelp={() => openPrinterPage('troubleshooting')}
            onGuide={openGuide}
          />
        ) : section === 'scan' ? (
          <ScanScreen {...paper.scan} onPrint={printScan} onAddPrinter={() => openPrinterPage('add')} onOpenFile={openFile} onGuide={openGuide} />
        ) : section === 'copy' ? (
          <CopyScreen
            desk={paper.copy}
            onAddPrinter={() => openPrinterPage('add')}
            onOpenFile={openFile}
            onHelp={() => openPrinterPage('troubleshooting')}
            onGuide={openGuide}
          />
        ) : (
          <PlaceholderScreen {...sections.find(({ id }) => id === section)!} />
        )}
      </main>
      <ConfirmDialog
        isOpen={desk.unprinted.asking !== null}
        title={t('correct.discard.title')}
        text={t(desk.unprinted.asking === 'printing' ? 'correct.discard.printing' : 'correct.discard.text')}
        confirm={t('correct.discard.confirm')}
        cancel={t('correct.discard.cancel')}
        onConfirm={desk.unprinted.agree}
        onCancel={desk.unprinted.keep}
      />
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
