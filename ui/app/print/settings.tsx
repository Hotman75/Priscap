import { useId } from 'react';
import type { BridgeError, PrintChoices, PrintOffer, PrintPreview } from '../../bridge';
import { NumberField } from '../../design-system/components/NumberField';
import { Select } from '../../design-system/components/Select';
import { SettingRow } from '../../design-system/components/SettingRow';
import type { TextKey, Translate } from '../../locales/translate';
import { keepsAllInk } from './choices';
import type { InkGain } from './useInkGain';
import { paperName, paperTypeName, trayName } from './wording';

export type SettingId = Exclude<keyof PrintChoices, 'scalePercent'>;

export type SettingGroup = 'print.layout' | 'print.paper' | 'print.color';

interface Setting {
  label: TextKey;
  group: SettingGroup;
  /** Always in sight, on the left. The others wait behind "More settings". */
  isUsual?: boolean;
  /** Whether this printer leaves a choice. */
  isOffered(offer: PrintOffer): boolean;
}

export const settings: Readonly<Record<SettingId, Setting>> = {
  copies: { label: 'print.copies', group: 'print.layout', isUsual: true, isOffered: ({ mostCopies }) => mostCopies > 1 },
  pages: { label: 'print.pages', group: 'print.layout', isUsual: true, isOffered: () => true },
  color: { label: 'print.color', group: 'print.color', isUsual: true, isOffered: ({ colors }) => colors.length > 1 },
  sides: { label: 'print.sides', group: 'print.layout', isUsual: true, isOffered: ({ sides }) => sides.length > 1 },
  paper: { label: 'print.paper', group: 'print.paper', isUsual: true, isOffered: () => true },
  quality: { label: 'print.quality', group: 'print.color', isUsual: true, isOffered: ({ qualities }) => qualities.length > 1 },
  inkSaving: { label: 'print.ink', group: 'print.color', isUsual: true, isOffered: () => true },
  pagesPerSheet: { label: 'print.pagesPerSheet', group: 'print.layout', isOffered: ({ pagesPerSheet }) => pagesPerSheet.length > 1 },
  orientation: { label: 'print.orientation', group: 'print.layout', isOffered: () => true },
  scaling: { label: 'print.scaling', group: 'print.layout', isOffered: () => true },
  isCollated: { label: 'print.collated', group: 'print.layout', isOffered: ({ mostCopies }) => mostCopies > 1 },
  paperType: { label: 'print.paperType', group: 'print.paper', isOffered: ({ paperTypes }) => paperTypes.length > 1 },
  tray: { label: 'print.tray', group: 'print.paper', isOffered: ({ trays }) => trays.length > 1 },
  isBorderless: { label: 'print.borderless', group: 'print.paper', isOffered: ({ canPrintBorderless }) => canPrintBorderless },
};

export const inkSavings = ['none', 'balanced', 'strong'] as const;

export const offeredSettings = (offer: PrintOffer) => (Object.keys(settings) as SettingId[]).filter((id) => settings[id].isOffered(offer));

interface Props {
  id: SettingId;
  offer: PrintOffer;
  choices: PrintChoices;
  /** Of the document, when known. */
  pageCount: number;
  /** What is wrong with the pages asked for. */
  pagesFailure: BridgeError | null;
  /** How sure the ink is with all the settings together, once known. */
  colorProof: PrintPreview['colorProof'] | undefined;
  /** On the sheet in sight, when there is one. */
  inkGain?: InkGain;
  t: Translate;
  onChange(part: Partial<PrintChoices>): void;
}

const inkGainText = (gain: Exclude<InkGain, null>, t: Translate) => {
  if (gain === 'measuring') return t('print.ink.measuring');
  return gain < 1 ? t('print.ink.noGain') : t('print.ink.gain', { percent: String(gain) });
};

const automaticTray = '';
const smallestScale = 10;
const largestScale = 400;

export function SettingField({ id, offer, choices, pageCount, pagesFailure, colorProof, inkGain = null, t, onChange }: Props) {
  const fieldId = useId();
  const noteId = useId();
  const label = t(settings[id].label);
  const steps = (name: string) => ({ fewer: t('print.fewer', { name }), more: t('print.more', { name }) });

  const select = <T extends string>(value: T, values: readonly T[], text: (value: T) => string, change: (value: T) => void) => (
    <Select id={fieldId} value={value} options={values.map((each) => ({ value: each, text: text(each) }))} onChange={change} />
  );
  const row = (field: React.ReactNode, note?: React.ReactNode) => (
    <SettingRow label={label} fieldId={fieldId} note={note}>
      {field}
    </SettingRow>
  );
  const check = (value: boolean, change: (value: boolean) => void) =>
    row(<input id={fieldId} type="checkbox" checked={value} onChange={(event) => change(event.target.checked)} />);

  switch (id) {
    case 'copies':
      return (
        <SettingRow label={label}>
          <NumberField label={label} value={choices.copies} min={1} max={offer.mostCopies} {...steps(label)} onChange={(copies) => onChange({ copies })} />
        </SettingRow>
      );
    case 'pages':
      return row(
        <input
          id={fieldId}
          type="text"
          value={choices.pages}
          placeholder={t('print.pages.all', { count: String(pageCount) })}
          autoComplete="off"
          spellCheck={false}
          maxLength={200}
          aria-invalid={pagesFailure !== null}
          aria-describedby={pagesFailure ? noteId : undefined}
          onChange={(event) => onChange({ pages: event.target.value })}
        />,
        pagesFailure && (
          <p id={noteId} role="alert" className="setting-row-note setting-row-error">
            {t(pagesFailure.code, pagesFailure.parameters)}
          </p>
        ),
      );
    case 'color': {
      const proof = colorProof ?? offer.colors.find(({ color }) => color === choices.color)?.proof;
      return row(
        select(choices.color, offer.colors.map(({ color }) => color), (value) => t(`print.color.${value}`), (color) => onChange({ color })),
        // Printing in color promises nothing about the inks.
        proof && choices.color !== 'color' && <p className="setting-row-note">{t(`print.proof.${proof}`)}</p>,
      );
    }
    case 'sides':
      return row(select(choices.sides, offer.sides, (value) => t(`print.sides.${value}`), (sides) => onChange({ sides })));
    case 'paper': {
      const nameOf = (paper: string) => paperName(offer.papers.find((each) => each.id === paper)!, t);
      return row(select(choices.paper, offer.papers.map((paper) => paper.id), nameOf, (paper) => onChange({ paper })));
    }
    case 'quality':
      return row(select(choices.quality, offer.qualities, (value) => t(`print.quality.${value}`), (quality) => onChange({ quality })));
    case 'inkSaving':
      return row(
        select(choices.inkSaving, inkSavings, (value) => t(`ink.saving.${value}`), (inkSaving) => onChange({ inkSaving })),
        choices.inkSaving !== 'none' && (
          <>
            <p className="setting-row-note">{t(keepsAllInk(choices.paperType) ? 'print.ink.photoPaper' : `print.ink.${choices.inkSaving}`)}</p>
            {inkGain !== null && <p className="setting-row-note">{inkGainText(inkGain, t)}</p>}
          </>
        ),
      );
    case 'pagesPerSheet':
      return row(select(String(choices.pagesPerSheet), offer.pagesPerSheet.map(String), (value) => value, (value) => onChange({ pagesPerSheet: Number(value) })));
    case 'orientation':
      return row(
        select(choices.orientation, ['automatic', 'portrait', 'landscape'], (value) => t(`print.orientation.${value}`), (orientation) => onChange({ orientation })),
      );
    case 'scaling': {
      const percent = t('print.percent');
      return (
        <>
          {row(
            select(choices.scaling, ['shrinkToFit', 'fit', 'actualSize', 'fill', 'custom'], (value) => t(`print.scaling.${value}`), (scaling) => onChange({ scaling })),
          )}
          {choices.scaling === 'custom' && (
            <SettingRow label={percent}>
              <NumberField
                label={percent}
                value={choices.scalePercent}
                min={smallestScale}
                max={largestScale}
                {...steps(percent)}
                onChange={(scalePercent) => onChange({ scalePercent })}
              />
            </SettingRow>
          )}
        </>
      );
    }
    case 'paperType':
      return row(select(choices.paperType, offer.paperTypes, (value) => paperTypeName(value, t), (paperType) => onChange({ paperType })));
    case 'tray':
      return row(
        select(
          choices.tray ?? automaticTray,
          [automaticTray, ...offer.trays],
          (value) => (value === automaticTray ? t('print.tray.automatic') : trayName(value, t)),
          (value) => onChange({ tray: value === automaticTray ? null : value }),
        ),
      );
    case 'isBorderless':
      return check(choices.isBorderless, (isBorderless) => onChange({ isBorderless }));
    case 'isCollated':
      return check(choices.isCollated, (isCollated) => onChange({ isCollated }));
  }
}
