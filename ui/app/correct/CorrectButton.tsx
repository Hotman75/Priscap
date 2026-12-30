import { TextCursorInput } from 'lucide-react';
import { Button } from '../../design-system/components/Button';
import type { Translate } from '../../locales/translate';

interface Props {
  disabled?: boolean;
  onClick(): void;
  t: Translate;
}

/** The way to the words of the pages, the same from every screen. */
export function CorrectButton({ disabled, onClick, t }: Props) {
  return (
    <Button className="print-more correct-way" disabled={disabled} onClick={onClick}>
      <TextCursorInput size={18} aria-hidden />
      {t('correct.title')}
    </Button>
  );
}
