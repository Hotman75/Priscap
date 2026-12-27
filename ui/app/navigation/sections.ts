import { Copy, Files, type LucideIcon, Printer, PrinterCheck, ScanLine } from 'lucide-react';
import type { TextKey } from '../../locales/translate';

export type Section = 'print' | 'scan' | 'copy' | 'documents' | 'printer';

export const homeSection: Section = 'printer';

export const sections: readonly { id: Section; label: TextKey; icon: LucideIcon }[] = [
  { id: 'print', label: 'nav.print', icon: Printer },
  { id: 'scan', label: 'nav.scan', icon: ScanLine },
  { id: 'copy', label: 'nav.copy', icon: Copy },
  { id: 'documents', label: 'nav.documents', icon: Files },
  { id: 'printer', label: 'nav.printer', icon: PrinterCheck },
];
