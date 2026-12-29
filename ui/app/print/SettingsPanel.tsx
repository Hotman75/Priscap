import { SlidersHorizontal } from 'lucide-react';
import type { PrintChoices, PrintOffer } from '../../bridge';
import { Button } from '../../design-system/components/Button';
import { Segment } from '../../design-system/components/Segment';
import type { Translate } from '../../locales/translate';
import { type Preset, presetChoices, presetOf } from './choices';
import { offeredSettings, SettingField, settings } from './settings';
import type { PrintDesk } from './usePrintDesk';
import { pagesFailureOf } from './failures';

interface Props {
  desk: PrintDesk;
  offer: PrintOffer;
  choices: PrintChoices;
  isMoreOpen: boolean;
  onToggleMore(): void;
  t: Translate;
}

/** The settings of every day. */
export function SettingsPanel({ desk, offer, choices, isMoreOpen, onToggleMore, t }: Props) {
  const presets = (['everyday', 'draft', 'photo'] as const).filter((preset) => presetChoices(preset, offer) !== null);
  const pick = (preset: Preset) => desk.settings.change(presetChoices(preset, offer) ?? {});

  return (
    <>
      <Segment
        label={t('print.presets')}
        // None is selected once a setting leads away from all of them.
        value={presetOf(choices, offer) as Preset}
        options={presets.map((preset) => ({ value: preset, text: t(`print.preset.${preset}`) }))}
        onChange={pick}
      />
      <div className="print-rows">
        {offeredSettings(offer)
          .filter((id) => settings[id].isUsual)
          .map((id) => (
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
      <Button kind="quiet" className="print-more" aria-expanded={isMoreOpen} onClick={onToggleMore}>
        <SlidersHorizontal size={18} aria-hidden />
        {t('print.moreSettings')}
      </Button>
    </>
  );
}
