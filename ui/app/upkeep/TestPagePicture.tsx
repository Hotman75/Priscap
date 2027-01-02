import type { Translate } from '../../locales/translate';

export type TestPageLook = 'whole' | 'missing' | 'shifted';

const inks = ['#1a1a1a', '#0090c0', '#c2187a', '#d8a800'];
const left = 28;
const width = 112;

/** The pieces of one line: where each starts, its length, and how much lower it is. */
function pieces(look: TestPageLook, damaged: boolean, ink: number, line: number): [start: number, length: number, drop: number][] {
  if (look === 'shifted') return [[left, width / 2, 0], [left + width / 2, width / 2, 2.8]];
  if (look === 'missing' && damaged && (line === 1 || line === 2)) return [[left, 18, 0], [104, 36, 0]];
  if (look === 'missing' && ink === 3 && line === 2) return [[left, 60, 0]];
  return [[left, width, 0]];
}

/** What the test page may look like. Each ink has its letter: the defect shows by its shape, never by its color alone. */
export function TestPagePicture({ look, hasColor, t }: { look: TestPageLook; hasColor: boolean; t: Translate }) {
  const drawn = hasColor ? inks : inks.slice(0, 1);
  // The black is damaged only where there is nothing else to damage.
  const damaged = hasColor ? 1 : 0;
  return (
    <svg className="test-page" viewBox="0 0 150 116" aria-hidden>
      <rect x=".5" y=".5" width="149" height="115" rx="2" fill="#fff" stroke="#777" />
      {drawn.map((color, ink) => {
        const top = 11 + ink * 26;
        return (
          <g key={color}>
            <text x="9" y={top + 13} fontSize="12" fontWeight="700" fill="#1a1a1a">
              {t('testPage.letters')[ink]}
            </text>
            {[0, 1, 2, 3].flatMap((line) =>
              pieces(look, ink === damaged, ink, line).map(([start, length, drop]) => (
                <path key={`${line} ${start}`} d={`M${start} ${top + line * 5.5 + drop}h${length}`} stroke={color} strokeWidth="2.2" />
              )),
            )}
          </g>
        );
      })}
      {!hasColor && <path d={`M${left} 48h${width}`} stroke="#bfbfbf" strokeWidth="14" />}
    </svg>
  );
}
