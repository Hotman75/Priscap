import type { CropFrame } from '../../bridge';

export type Corner = 'topLeft' | 'topRight' | 'bottomLeft' | 'bottomRight';

export const corners: readonly Corner[] = ['topLeft', 'topRight', 'bottomLeft', 'bottomRight'];

export const wholePage: CropFrame = { left: 0, top: 0, width: 1, height: 1 };

/** Below that, there is nothing left to see. */
const smallest = 0.05;

const between = (value: number, least: number, most: number) => Math.min(Math.max(value, least), most);

/** Takes a corner to a place of the page. The opposite one stays. */
export function moveCorner({ left, top, width, height }: CropFrame, corner: Corner, x: number, y: number): CropFrame {
  const [right, bottom] = [left + width, top + height];
  const isLeft = corner === 'topLeft' || corner === 'bottomLeft';
  const isTop = corner === 'topLeft' || corner === 'topRight';
  const nextLeft = isLeft ? between(x, 0, right - smallest) : left;
  const nextRight = isLeft ? right : between(x, left + smallest, 1);
  const nextTop = isTop ? between(y, 0, bottom - smallest) : top;
  const nextBottom = isTop ? bottom : between(y, top + smallest, 1);
  return { left: nextLeft, top: nextTop, width: nextRight - nextLeft, height: nextBottom - nextTop };
}

export const placeOf = ({ left, top, width, height }: CropFrame, corner: Corner) => ({
  x: corner === 'topLeft' || corner === 'bottomLeft' ? left : left + width,
  y: corner === 'topLeft' || corner === 'topRight' ? top : top + height,
});

/** Slides the whole frame, which stays on the page. */
export const slide = (frame: CropFrame, x: number, y: number): CropFrame => ({
  ...frame,
  left: between(frame.left + x, 0, 1 - frame.width),
  top: between(frame.top + y, 0, 1 - frame.height),
});

export const isWhole = ({ left, top, width, height }: CropFrame) => left < 0.001 && top < 0.001 && width > 0.998 && height > 0.998;
