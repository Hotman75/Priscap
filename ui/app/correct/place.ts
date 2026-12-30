import type { CSSProperties } from 'react';
import type { EditableWord } from '../../bridge';

/** Where a word stands on its page, for the style sheet. */
export const placeOf = ({ left, top, width, height }: EditableWord) => ({ '--left': left, '--top': top, '--width': width, '--height': height }) as CSSProperties;
