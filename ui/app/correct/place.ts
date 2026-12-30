import type { CSSProperties } from 'react';
import type { EditableWord } from '../../bridge';

/** Where a word stands on its page, for the style sheet. */
export const placeOf = ({ left, top, width, height }: EditableWord) => ({ '--left': left, '--top': top, '--width': width, '--height': height }) as CSSProperties;

const distance = (one: EditableWord, other: EditableWord) =>
  Math.hypot(one.left + one.width / 2 - other.left - other.width / 2, one.top + one.height / 2 - other.top - other.height / 2);

/** The word that stands closest to where another one is, or was. */
export const nearest = (words: readonly EditableWord[], to: EditableWord) =>
  words.reduce<EditableWord | null>((best, word) => (best && distance(best, to) <= distance(word, to) ? best : word), null);
