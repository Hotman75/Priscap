import { createContext, useContext } from 'react';
import type { Bridge, HealthCause, PrinterCard } from '../../bridge';

export interface Printers {
  bridge: Bridge;
  all: readonly PrinterCard[];
  /** The one the app works with. Null when none was added yet. */
  selected: PrinterCard | null;
  /** The selected printer was found again at another address. */
  hasMoved: boolean;
  dismissMoved(): void;
  /** What the user has read about the selected printer. Comes back if it goes away and happens again. */
  isRead(cause: HealthCause): boolean;
  markRead(cause: HealthCause): void;
  /** The warnings about refilled cartridges that the user has read. */
  readRefills: ReadonlySet<string>;
  markRefillsRead(keys: readonly string[]): void;
}

export const PrintersContext = createContext<Printers | null>(null);

export function usePrinters(): Printers {
  const printers = useContext(PrintersContext);
  if (!printers) throw new Error('PrintersProvider is missing.');
  return printers;
}
