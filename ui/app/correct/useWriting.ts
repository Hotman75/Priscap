import { useState } from 'react';
import type { EditableWord, WorkPage } from '../../bridge';
import type { PagesDesk } from '../pages/usePagesDesk';

export interface Writing {
  word: EditableWord | null;
  text: string;
  font: string;
  isBusy: boolean;
  /** The last correction is wider than the room it had. */
  isTight: boolean;
  setText(text: string): void;
  setFont(font: string): void;
  open(word: EditableWord): void;
  cancel(): void;
  /** Lays the new text on the page. Without any, the word goes away. @returns whether nothing is left to look at. */
  apply(): Promise<boolean>;
  forget(): void;
}

/** The word being written again, if any. */
export function useWriting(desk: PagesDesk, page: WorkPage | undefined): Writing {
  const [word, setWord] = useState<EditableWord | null>(null);
  const [text, setText] = useState('');
  const [font, setFont] = useState('');
  const [isBusy, setBusy] = useState(false);
  const [isTight, setTight] = useState(false);

  const open = (next: EditableWord) => {
    setWord(next);
    setText(next.text);
    setFont('');
  };

  const apply = async () => {
    if (!word || !page) return true;
    const next = text.trim();
    if (next === word.text && font === '') {
      setWord(null);
      return true;
    }
    setBusy(true);
    setTight(false);
    const changed = await desk.correct({ page: page.id, index: word.index, was: word.text, text: next, font: font || null });
    setBusy(false);
    // What was typed stays there after a failure.
    if (!changed) return false;
    setWord(null);
    setTight(!changed.fits);
    return changed.fits;
  };

  return { word, text, font, isBusy, isTight, setText, setFont, open, cancel: () => setWord(null), apply, forget: () => setTight(false) };
}
