import { PageGroup } from '../../design-system/components/Page';
import { usePreferences } from '../preferences/preferences';

const advice = ['standby', 'button', 'often', 'together', 'clean'] as const;

/** What anyone can do to keep an ink printer from cleaning itself so much. */
export function InkAdvice() {
  const { t } = usePreferences();
  return (
    <PageGroup title={t('ink.advice')}>
      <ul className="ink-advice">
        {advice.map((name) => (
          <li key={name}>
            <b>{t(`ink.advice.${name}`)}</b>
            <span>{t(`ink.advice.${name}.text`)}</span>
          </li>
        ))}
      </ul>
    </PageGroup>
  );
}
