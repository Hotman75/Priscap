import { Droplet, type LucideIcon, Smartphone, Wrench } from 'lucide-react';
import type { TextKey } from '../../locales/translate';

/** The pages of the printer section. */
export type PrinterPage = 'home' | 'add' | 'settings' | ComingPage;

type ComingPage = 'maintenance' | 'troubleshooting' | 'phone';

/** The pages that are not built yet. */
export const comingPages: Readonly<Record<ComingPage, { label: TextKey; icon: LucideIcon }>> = {
  maintenance: { label: 'printer.maintenance', icon: Droplet },
  troubleshooting: { label: 'printer.troubleshooting', icon: Wrench },
  phone: { label: 'printer.phone', icon: Smartphone },
};
