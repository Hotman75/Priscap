import type { Bridge, PrintRun } from '../../bridge';
import { type CopyDesk, useCopyDesk } from '../copy/useCopyDesk';
import type { Section } from '../navigation/sections';
import { type PagesDesk, usePagesDesk } from '../pages/usePagesDesk';
import { type Saving, useSaving } from '../pages/useSaving';
import { usePreferences } from '../preferences/preferences';
import { type ScanDesk, useScanDesk } from './useScanDesk';
import { isScanning, useScanRuns } from './useScanRun';
import { type Unfinished, useUnfinished } from './useUnfinished';

export interface PaperDesks {
  scan: { scan: ScanDesk; pages: PagesDesk; saving: Saving; unfinished: Unfinished };
  copy: CopyDesk;
}

/** The two desks that start from paper. They share one scanner. */
export function usePaperDesks(bridge: Bridge, printerId: string | null, printRun: PrintRun | null, section: Section): PaperDesks {
  const { settings, t } = usePreferences();
  const runs = useScanRuns(bridge);
  const scan = useScanDesk(bridge, 'scan', printerId, runs, section === 'scan');
  const pages = usePagesDesk(bridge, 'scan');
  const saving = useSaving(bridge, 'scan', pages);
  const isEmpty = !pages.document && !(scan.run && isScanning(scan.run));
  const unfinished = useUnfinished(bridge, section === 'scan' && isEmpty);
  const copy = useCopyDesk(bridge, printerId, runs, printRun, section === 'copy', t('copy.documentName'), settings.inkSaving);
  return { scan: { scan, pages, saving, unfinished }, copy };
}
