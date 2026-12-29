import { Check, ChevronDown, Plus } from 'lucide-react';
import { useRef } from 'react';
import type { PrinterCard } from '../../bridge';
import { usePreferences } from '../preferences/preferences';
import { usePrinters } from '../printers/printers';
import { PrinterStatusIcon } from '../printers/PrinterStatus';
import { shortStatus } from '../printers/wording';
import './printer-menu.css';

interface Props {
  selected: PrinterCard;
  onChoose(): void;
  onAdd(): void;
}

/** The printer in use, at the end of the bar. Opens the list of the others. */
export function PrinterMenu({ selected, onChoose, onAdd }: Props) {
  const { t } = usePreferences();
  const { bridge, all } = usePrinters();
  const menu = useRef<HTMLDivElement>(null);

  const refreshOthers = () => {
    for (const { id } of all) if (id !== selected.id) bridge.call('printers.refresh', { id }).catch(() => {});
  };
  const choose = (id: string) => {
    menu.current?.hidePopover();
    bridge.call('printers.select', { id }).catch(() => {});
    onChoose();
  };

  return (
    <>
      <button type="button" className="top-bar-device" popoverTarget="printer-menu">
        <PrinterStatusIcon health={selected.health} />
        <span>
          <b>{selected.name}</b>
          <small>{shortStatus(selected.health, t)}</small>
        </span>
        <ChevronDown size={16} aria-hidden />
      </button>
      <div
        ref={menu}
        id="printer-menu"
        className="printer-menu scroll-hint"
        role="group"
        aria-label={t('device.choose')}
        popover="auto"
        onToggle={(event) => event.newState === 'open' && refreshOthers()}
      >
        {all.map(({ id, name, health }) => (
          <button key={id} type="button" aria-current={id === selected.id || undefined} onClick={() => choose(id)}>
            <PrinterStatusIcon health={health} />
            <span>
              {name}
              <small>{shortStatus(health, t)}</small>
            </span>
            {id === selected.id && <Check size={18} aria-hidden />}
          </button>
        ))}
        <button
          type="button"
          onClick={() => {
            menu.current?.hidePopover();
            onAdd();
          }}
        >
          <Plus size={20} strokeWidth={1.75} aria-hidden />
          <span>{t('device.add')}</span>
        </button>
      </div>
    </>
  );
}
