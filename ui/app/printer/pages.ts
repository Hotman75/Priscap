import { type LucideIcon, Smartphone, Wrench } from 'lucide-react';
import type { TextKey } from '../../locales/translate';

/** The pages of the printer section. */
export type PrinterPage = 'home' | 'add' | 'settings' | 'maintenance' | 'ink-prints' | 'cartridge-log' | 'compare-costs' | 'sent' | 'message' | ComingPage;

type ComingPage = 'troubleshooting' | 'phone';

/** The pages that are not built yet. */
export const comingPages: Readonly<Record<ComingPage, { label: TextKey; icon: LucideIcon }>> = {
  troubleshooting: { label: 'printer.troubleshooting', icon: Wrench },
  phone: { label: 'printer.phone', icon: Smartphone },
};
