import { SlidersHorizontal } from 'lucide-react';
import { useId, useState } from 'react';
import type { ScanChoices, ScanOffer, ScanSourceChoice } from '../../bridge';
import { Button } from '../../design-system/components/Button';
import { Segment } from '../../design-system/components/Segment';
import { Select } from '../../design-system/components/Select';
import { SettingRow } from '../../design-system/components/SettingRow';
import type { TextKey, Translate } from '../../locales/translate';
import { colorsOf, resolutionsOf } from './choices';

const automatic = 'automatic';

const resolutionNames: Readonly<Record<number, TextKey>> = { 150: 'scan.quality.light', 300: 'scan.quality.normal', 600: 'scan.quality.fine' };

function resolutionName(resolution: number, t: Translate): string {
  const dpi = t('scan.dpi', { count: String(resolution) });
  const name = resolutionNames[resolution];
  return name ? t(name, { dpi }) : dpi;
}

interface Props {
  offer: ScanOffer;
  choices: ScanChoices;
  /** Where the pages would come from now. */
  source: ScanSourceChoice;
  onChange(part: Partial<ScanChoices>): void;
  t: Translate;
}

/** The three choices of every day, and the others folded away. */
export function ScanSettings({ offer, choices, source, onChange, t }: Props) {
  const id = useId();
  const [isMoreOpen, setMoreOpen] = useState(false);
  const colors = colorsOf(offer, choices.source);
  const sources = offer.sources.map((each) => each.source);

  return (
    <>
      <Segment
        label={t('scan.content')}
        value={choices.content}
        options={(['document', 'photo'] as const).map((value) => ({ value, text: t(`scan.content.${value}`) }))}
        onChange={(content) => onChange({ content })}
      />
      <div className="print-rows">
        {sources.length > 1 && (
          <SettingRow label={t('scan.source')} fieldId={`${id}source`}>
            <Select
              id={`${id}source`}
              value={choices.source ?? automatic}
              options={[
                { value: automatic, text: t('scan.source.automatic', { source: t(`scan.source.${source}`) }) },
                ...sources.map((value) => ({ value, text: t(`scan.source.${value}`) })),
              ]}
              onChange={(value) => onChange({ source: value === automatic ? null : value })}
            />
          </SettingRow>
        )}
        {colors.length > 1 && (
          <SettingRow label={t('scan.color')} fieldId={`${id}color`}>
            <Select
              id={`${id}color`}
              value={choices.color}
              options={colors.map((value) => ({ value, text: t(`scan.color.${value}`) }))}
              onChange={(color) => onChange({ color })}
            />
          </SettingRow>
        )}
        <SettingRow label={t('scan.quality')} fieldId={`${id}quality`}>
          <Select
            id={`${id}quality`}
            value={String(choices.resolution)}
            options={resolutionsOf(offer, choices.source).map((value) => ({ value: String(value), text: resolutionName(value, t) }))}
            onChange={(resolution) => onChange({ resolution: Number(resolution) })}
          />
        </SettingRow>
        {isMoreOpen && (
          <SettingRow label={t('scan.size')} fieldId={`${id}size`}>
            <Select
              id={`${id}size`}
              value={choices.size}
              options={(['automatic', 'a4', 'letter', 'whole'] as const).map((value) => ({ value, text: t(`scan.size.${value}`) }))}
              onChange={(size) => onChange({ size })}
            />
          </SettingRow>
        )}
      </div>
      <Button kind="quiet" className="print-more" aria-expanded={isMoreOpen} onClick={() => setMoreOpen(!isMoreOpen)}>
        <SlidersHorizontal size={18} aria-hidden />
        {t('print.moreSettings')}
      </Button>
    </>
  );
}
