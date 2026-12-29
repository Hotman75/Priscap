import { Search, X } from 'lucide-react';
import { useEffect, useRef, useState } from 'react';
import type { PrintChoices, PrintOffer } from '../../bridge';
import type { Translate } from '../../locales/translate';
import { offeredSettings, SettingField, type SettingGroup, settings } from './settings';
import type { PrintDesk } from './usePrintDesk';
import { pagesFailureOf } from './failures';
import '../../design-system/components/icon-button.css';
import './more-settings.css';

const groups: readonly SettingGroup[] = ['print.layout', 'print.paper', 'print.color'];

const plain = (text: string) => text.normalize('NFD').replace(/\p{M}/gu, '').toLowerCase();

interface Props {
  desk: PrintDesk;
  offer: PrintOffer;
  choices: PrintChoices;
  onClose(): void;
  t: Translate;
}

/** All the settings, beside the preview that they change. */
export function MoreSettings({ desk, offer, choices, onClose, t }: Props) {
  const [search, setSearch] = useState('');
  const [onlyChanged, setOnlyChanged] = useState(false);
  const field = useRef<HTMLInputElement>(null);
  useEffect(() => field.current?.focus(), []);

  const isShown = (id: ReturnType<typeof offeredSettings>[number]) => {
    if (onlyChanged && choices[id] === offer.defaults[id]) return false;
    if (search.trim()) return plain(t(settings[id].label)).includes(plain(search.trim()));
    // The usual ones are in sight already, on the left.
    return onlyChanged || !settings[id].isUsual;
  };
  const shown = offeredSettings(offer).filter(isShown);

  return (
    <section
      className="more-settings scroll-hint"
      aria-label={t('print.moreSettings')}
      onKeyDown={(event) => event.key === 'Escape' && onClose()}
    >
      <header>
        <h2>{t('print.moreSettings')}</h2>
        <button type="button" className="icon-button" aria-label={t('print.moreSettings.close')} onClick={onClose}>
          <X size={18} aria-hidden />
        </button>
      </header>
      <div className="more-settings-search">
        <Search size={16} aria-hidden />
        <input ref={field} type="search" aria-label={t('print.find')} placeholder={t('print.find')} value={search} onChange={(event) => setSearch(event.target.value)} />
      </div>
      <label className="more-settings-changed">
        <input type="checkbox" checked={onlyChanged} onChange={(event) => setOnlyChanged(event.target.checked)} />
        {t('print.changedOnly')}
      </label>
      {groups.map((group) => {
        const ids = shown.filter((id) => settings[id].group === group);
        if (ids.length === 0) return null;
        return (
          <section key={group}>
            <h3>{t(group)}</h3>
            <div className="print-rows">
              {ids.map((id) => (
                <SettingField
                  key={id}
                  id={id}
                  offer={offer}
                  choices={choices}
                  pageCount={desk.file.document?.pageCount ?? 0}
                  pagesFailure={pagesFailureOf(desk.preview.failure)}
                  inkGain={desk.inkGain}
                  colorProof={desk.preview.isCurrent ? desk.preview.preview?.colorProof : undefined}
                  t={t}
                  onChange={desk.settings.change}
                />
              ))}
            </div>
          </section>
        );
      })}
      {shown.length === 0 && <p className="more-settings-none">{t('print.nothingFound')}</p>}
    </section>
  );
}
