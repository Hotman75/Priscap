import type { PrinterCard } from '../../bridge';
import type { ScanSettings } from './useScanChoices';

/** Whether this printer is known to have no scanner. One that has not told yet gets the benefit of the doubt. */
export const lacksScanner = ({ abilities }: PrinterCard, { failure }: ScanSettings) =>
  failure?.code === 'error.noScanner' || (abilities.length > 0 && !abilities.includes('scan'));
