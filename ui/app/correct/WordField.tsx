import { Check, X } from 'lucide-react';
import { type CSSProperties, useEffect, useRef } from 'react';
import type { EditableWord } from '../../bridge';
import '../../design-system/components/icon-button.css';
import { Select } from '../../design-system/components/Select';
import type { Translate } from '../../locales/translate';
import { placeOf } from './place';

interface Props {
  word: EditableWord;
  text: string;
  /** Empty for the nearest one. */
  font: string;
  fonts: readonly string[];
  isBusy: boolean;
  onText(text: string): void;
  onFont(font: string): void;
  onApply(): void;
  onCancel(): void;
  t: Translate;
}

/** The height of the letters, from the one of the word on the page as it is shown. */
const letters = { '--letters': 'calc(var(--height) * var(--fitting) * var(--zoom) * .86)' } as CSSProperties;

/** A word being written again, in its place on the page, with its font and the two ways out. */
export function WordField({ word, text, font, fonts, isBusy, onText, onFont, onApply, onCancel, t }: Props) {
  const field = useRef<HTMLInputElement>(null);

  useEffect(() => field.current?.select(), []);

  return (
    <form
      className="word-field"
      style={{ ...placeOf(word), ...letters }}
      // Near an edge of the page, the tools go to the other side.
      data-side={word.left > 0.5 ? 'end' : undefined}
      data-above={word.top > 0.85 || undefined}
      onSubmit={(event) => {
        event.preventDefault();
        if (!isBusy) onApply();
      }}
      onKeyDown={(event) => {
        if (event.key !== 'Escape' || event.nativeEvent.isComposing) return;
        event.stopPropagation();
        if (!isBusy) onCancel();
      }}
    >
      <input
        ref={field}
        type="text"
        value={text}
        maxLength={200}
        size={Math.max(text.length, 2)}
        autoComplete="off"
        spellCheck={false}
        autoFocus
        readOnly={isBusy}
        aria-label={t('correct.replace', { word: word.text })}
        onChange={(event) => onText(event.target.value)}
      />
      <span className="word-tools" role="group" aria-label={t('correct.tools')}>
        <Select
          label={t('correct.font')}
          value={font}
          options={[{ value: '', text: t('correct.font.same') }, ...fonts.map((name) => ({ value: name, text: name }))]}
          onChange={onFont}
        />
        <button type="submit" className="icon-button" aria-label={t('correct.apply')} title={t('correct.apply')} aria-disabled={isBusy || undefined}>
          <Check size={18} aria-hidden />
        </button>
        <button type="button" className="icon-button" aria-label={t('correct.cancel')} title={t('correct.cancel')} aria-disabled={isBusy || undefined} onClick={isBusy ? undefined : onCancel}>
          <X size={18} aria-hidden />
        </button>
      </span>
    </form>
  );
}
