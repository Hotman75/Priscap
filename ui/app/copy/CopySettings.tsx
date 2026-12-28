import { SlidersHorizontal } from 'lucide-react';
import { useState } from 'react';
import type { PrintChoices, PrintOffer } from '../../bridge';
import { Button } from '../../design-system/components/Button';
import type { Translate } from '../../locales/translate';
import { offeredSettings, SettingField, type SettingId } from '../print/settings';

const usual: readonly SettingId[] = ['copies', 'color', 'sides', 'tray'];
const others: readonly SettingId[] = ['paper', 'paperType', 'quality', 'inkSaving', 'scaling'];

interface Props {
  offer: PrintOffer;
  choices: PrintChoices;
  pageCount: number;
  onChange(part: Partial<PrintChoices>): void;
  t: Translate;
}

/** What a copier offers, and the rest folded away. */
export function CopySettings({ offer, choices, pageCount, onChange, t }: Props) {
  const [isMoreOpen, setMoreOpen] = useState(false);
  const offered = offeredSettings(offer);
  const shown = (isMoreOpen ? [...usual, ...others] : usual).filter((id) => offered.includes(id));

  return (
    <>
      <div className="print-rows">
        {shown.map((id) => (
          <SettingField key={id} id={id} offer={offer} choices={choices} pageCount={pageCount} pagesFailure={null} colorProof={undefined} t={t} onChange={onChange} />
        ))}
      </div>
      <Button kind="quiet" className="print-more" aria-expanded={isMoreOpen} onClick={() => setMoreOpen(!isMoreOpen)}>
        <SlidersHorizontal size={18} aria-hidden />
        {t('print.moreSettings')}
      </Button>
    </>
  );
}
