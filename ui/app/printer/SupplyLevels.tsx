import type { PrinterSupply } from '../../bridge';
import { usePreferences } from '../preferences/preferences';
import { hasSupplyLevel, supplyName } from '../printers/wording';
import './supply-levels.css';

const inks: Readonly<Record<string, string>> = {
  '#000000': 'var(--black-ink)',
  '#00FFFF': 'var(--cyan-ink)',
  '#FF00FF': 'var(--magenta-ink)',
  '#FFFF00': 'var(--yellow-ink)',
};

/** One band per color. A color we have no name for is shown as the printer gives it. */
function fillOf(colors: readonly string[]): string {
  const bands = colors.map((color) => inks[color.toUpperCase()] ?? color);
  if (bands.length === 0) return 'var(--line-strong)';
  const width = 100 / bands.length;
  return `linear-gradient(90deg, ${bands.map((band, i) => `${band} ${i * width}% ${(i + 1) * width}%`).join(', ')})`;
}

export function SupplyLevels({ supplies }: { supplies: readonly PrinterSupply[] }) {
  const { t } = usePreferences();
  const shown = supplies.filter(hasSupplyLevel);
  if (shown.length === 0) return null;
  return (
    <ul className={`supplies${shown.length > 2 ? ' supplies-many' : ''}`} aria-label={t('supply.title')}>
      {shown.map((supply, place) => (
        // Printers give no identifier, and two supplies may share a name.
        <li key={place}>
          <span className="supply-tube" aria-hidden>
            {supply.percent !== null && <span style={{ height: `${supply.percent}%`, background: fillOf(supply.colors) }} />}
          </span>
          <span className="supply-text">
            <span>{supplyName(supply, t)}</span>
            {supply.percent !== null && <b>{t('supply.percent', { percent: `${supply.percent}` })}</b>}
            {(supply.state !== 'unknown' || supply.percent === null) && (
              <small className={`supply-${supply.state}`}>{t(`supply.state.${supply.state}`)}</small>
            )}
          </span>
        </li>
      ))}
    </ul>
  );
}
