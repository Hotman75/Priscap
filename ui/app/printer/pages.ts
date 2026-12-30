import { type LucideIcon, Smartphone } from 'lucide-react';
import type { TextKey } from '../../locales/translate';

/** The pages of the printer section. */
export type PrinterPage = 'home' | 'add' | 'settings' | 'maintenance' | 'ink-prints' | 'cartridge-log' | 'compare-costs' | 'sent' | 'message' | 'troubleshooting' | ComingPage;

type ComingPage = 'phone';

/** The pages that are not built yet. */
export const comingPages: Readonly<Record<ComingPage, { label: TextKey; icon: LucideIcon }>> = {
  phone: { label: 'printer.phone', icon: Smartphone },
};
