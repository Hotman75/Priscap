import { type KeyboardEvent, useState } from 'react';
import type { EditableWord } from '../../bridge';
import type { Translate } from '../../locales/translate';
import { placeOf } from './place';

interface Props {
  words: readonly EditableWord[];
  /** The one being written stands on its own. */
  openIndex: number | null;
  onOpen(word: EditableWord): void;
  t: Translate;
}

/** The words of a page, over its picture. One stop for the Tab key: the arrows go from word to word. */
export function WordButtons({ words, openIndex, onOpen, t }: Props) {
  const [current, setCurrent] = useState<number | null>(null);
  const stop = words.some(({ index }) => index === current) ? current : words[0]?.index;

  const press = (event: KeyboardEvent<HTMLElement>) => {
    const place = words.findIndex(({ index }) => index === stop);
    const next = { ArrowRight: place + 1, ArrowDown: place + 1, ArrowLeft: place - 1, ArrowUp: place - 1, Home: 0, End: words.length - 1 }[event.key];
    const word = next === undefined ? undefined : words[next];
    if (!word) return;
    event.preventDefault();
    event.currentTarget.querySelector<HTMLElement>(`[data-word="${word.index}"]`)?.focus();
  };

  return (
    <span role="group" aria-label={t('correct.words')} onKeyDown={press}>
      {words.map((word) =>
        word.index === openIndex ? null : (
          <button
            key={word.index}
            type="button"
            className="word"
            style={placeOf(word)}
            data-word={word.index}
            tabIndex={word.index === stop ? 0 : -1}
            aria-label={word.text}
            onFocus={() => setCurrent(word.index)}
            onClick={() => onOpen(word)}
          />
        ),
      )}
    </span>
  );
}
