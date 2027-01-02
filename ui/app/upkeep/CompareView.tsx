import type { Translate } from '../../locales/translate';
import { TestPagePicture } from './TestPagePicture';

interface Props {
  hasColor: boolean;
  onWhole(): void;
  onMissing(): void;
  onShifted(): void;
  t: Translate;
}

/** Three drawings: the user picks the one that looks like the sheet in hand. */
export function CompareView({ hasColor, onWhole, onMissing, onShifted, t }: Props) {
  const looks = [['whole', onWhole], ['missing', onMissing], ['shifted', onShifted]] as const;
  return (
    <>
      <ul className="test-choices" aria-label={t('compare.question')}>
        {looks.map(([look, choose]) => (
          <li key={look}>
            <button type="button" className="test-choice" onClick={choose}>
              <TestPagePicture look={look} hasColor={hasColor} t={t} />
              <span>
                <b>{t(`compare.${look}`)}</b>
                <small>{t(`compare.${look}.note`)}</small>
              </span>
            </button>
          </li>
        ))}
      </ul>
      {hasColor && <p className="page-note">{t('compare.letters')}</p>}
    </>
  );
}
