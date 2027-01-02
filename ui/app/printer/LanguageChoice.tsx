import { useState, type RefObject } from 'react';
import { useLocale } from 'react-aria-components';
import { Button } from '../../design-system/components/Button';
import { Select } from '../../design-system/components/Select';
import { usePreferences } from '../preferences/preferences';
import { languageName } from './deviceSettingText';
import './language-choice.css';

interface Props {
  /** The code of the one the printer is in. */
  current: string;
  /** The codes of the ones it can be put in. */
  choices: readonly string[];
  isBusy: boolean;
  /** To give the focus back to it. */
  group: RefObject<HTMLDivElement | null>;
  onChoose(code: string): void;
}

/** The languages of a printer. Nothing is sent before the button: the arrows go through a list one language at a time. */
export function LanguageChoice({ current, choices, isBusy, group, onChoose }: Props) {
  const { t } = usePreferences();
  const { locale } = useLocale();
  const [picked, setPicked] = useState<string | null>(null);
  const options = [...new Set([current, ...choices])]
    .map((value) => ({ value, text: languageName(value, locale) }))
    .sort((one, other) => one.text.localeCompare(other.text, locale));
  // Undo can bring the printer to the one that was picked meanwhile.
  const wanted = picked === current ? null : picked;
  const choose = () => {
    if (!wanted) return;
    // The button goes away.
    group.current?.querySelector('select')?.focus();
    setPicked(null);
    onChoose(wanted);
  };

  return (
    <div ref={group} className="language-choice">
      <Select label={t('deviceSettings.screenLanguage')} value={wanted ?? current} options={options} onChange={setPicked} />
      {wanted && (
        <Button onClick={choose} disabled={isBusy}>
          {t('deviceSettings.screenLanguage.apply')}
        </Button>
      )}
    </div>
  );
}
