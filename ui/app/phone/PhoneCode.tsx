import type { PhoneCodeDrawing } from '../../bridge';

/** Phones look for the empty border around the squares. */
const margin = 2;

export function PhoneCode({ code, label }: { code: PhoneCodeDrawing; label: string }) {
  const side = code.size + 2 * margin;
  return (
    <svg className="phone-code" viewBox={`${-margin} ${-margin} ${side} ${side}`} role="img" aria-label={label} shapeRendering="crispEdges">
      <path className="phone-code-paper" d={`M${-margin} ${-margin}h${side}v${side}h${-side}z`} />
      <path className="phone-code-ink" fillRule="evenodd" d={code.outline} />
    </svg>
  );
}
