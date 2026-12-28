import { usePreferences } from '../preferences/preferences';

/** Shares of the ink, as bars with their number. */
export function ShareBars({ shares }: { shares: readonly { name: string; percent: number }[] }) {
  const { t } = usePreferences();
  return (
    <ul className="ink-shares">
      {shares.map(({ name, percent }, place) => (
        <li key={place}>
          <span>{name}</span>
          <span className="ink-shares-bar" aria-hidden>
            <span style={{ width: `${percent}%` }} />
          </span>
          <b>{t('supply.percent', { percent: `${percent}` })}</b>
        </li>
      ))}
    </ul>
  );
}
