import { Plus, Settings } from 'lucide-react';
import '../../design-system/components/icon-button.css';
import { type Section, sections } from '../navigation/sections';
import { usePreferences } from '../preferences/preferences';
import { usePrinters } from '../printers/printers';
import { PrinterMenu } from './PrinterMenu';
import './top-bar.css';

interface Props {
  name: string;
  iconUrl: string;
  current: Section;
  onNavigate(section: Section): void;
  onAddPrinter(): void;
  onOpenPreferences(): void;
}

export function TopBar({ name, iconUrl, current, onNavigate, onAddPrinter, onOpenPreferences }: Props) {
  const { t } = usePreferences();
  const { selected } = usePrinters();
  return (
    <header className="top-bar">
      <div className="top-bar-brand">
        <img src={iconUrl} alt="" />
        <span>{name}</span>
      </div>
      <nav aria-label={t('nav.label')}>
        {sections.map(({ id, label, icon: Icon }) => (
          <button
            key={id}
            type="button"
            className="top-bar-tab"
            aria-current={id === current ? 'page' : undefined}
            onClick={() => onNavigate(id)}
          >
            <Icon size={20} strokeWidth={1.75} aria-hidden />
            <span>{t(label)}</span>
          </button>
        ))}
      </nav>
      {selected ? (
        <PrinterMenu selected={selected} onChoose={() => onNavigate('printer')} onAdd={onAddPrinter} />
      ) : (
        <button type="button" className="top-bar-device" onClick={() => onNavigate('printer')}>
          <Plus size={20} strokeWidth={1.75} aria-hidden />
          <span>
            <b>{t('device.none')}</b>
            <small>{t('device.toAdd')}</small>
          </span>
        </button>
      )}
      <button
        type="button"
        className="icon-button"
        aria-label={t('preferences.open')}
        title={t('preferences.open')}
        onClick={onOpenPreferences}
      >
        <Settings size={18} strokeWidth={1.75} aria-hidden />
      </button>
    </header>
  );
}
