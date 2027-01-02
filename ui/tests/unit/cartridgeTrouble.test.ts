import { describe, expect, it } from 'vitest';
import { cartridgeToTakeOut, hasEndingToner, pageFor } from '../../app/printer/cartridgeTrouble';
import type { HealthCause, PrinterCard, PrinterHealth, PrinterSupply } from '../../bridge';

type State = PrinterSupply['state'];
const supply = (kind: PrinterSupply['kind'], colors: string[], state: State): PrinterSupply => ({ name: '', kind, colors, percent: null, state });
const black = (state: State) => supply('ink', ['#000000'], state);
const color = (state: State) => supply('ink', ['#00FFFF', '#FF00FF', '#FFFF00'], state);
const empty = (...subjects: number[]): HealthCause => ({ kind: 'supplyEmpty', severity: 'blocking', isCertain: true, subjects, canContinue: false, message: null });
const health = (supplies: PrinterSupply[], causes: HealthCause[] = []) => ({ state: 'ready', supplies, causes }) as unknown as PrinterHealth;
const page = (cause: HealthCause, supplies: PrinterSupply[]) => pageFor(cause, { health: health(supplies, [cause]) } as PrinterCard);

describe('the cartridge to take out', () => {
  it.each<[State, State, 'black' | 'color' | undefined]>([
    ['empty', 'good', 'black'],
    ['good', 'low', 'color'],
    ['empty', 'low', 'black'],
    ['low', 'low', undefined],
    ['empty', 'empty', undefined],
    ['good', 'unknown', undefined],
  ])('black %s, color %s: %s', (first, second, expected) => {
    const supplies = [black(first), color(second)];
    expect(cartridgeToTakeOut(health(supplies))).toBe(expected && supplies[expected === 'black' ? 0 : 1]);
  });
});

describe('the page that helps', () => {
  it('follows a toner that is empty, even without its level', () => {
    expect(page(empty(), [supply('toner', ['#000000'], 'unknown')])).toBe('toner-continue');
    expect(hasEndingToner(health([supply('toner', ['#000000'], 'unknown')]))).toBe(false);
  });

  it('does not take a drum for a toner', () => {
    const supplies = [supply('toner', ['#000000'], 'low'), supply('drum', [], 'empty')];
    expect(page(empty(1), supplies)).toBeUndefined();
    expect(page(empty(0), supplies)).toBe('toner-continue');
  });

  it('offers nothing when both inks are at their end', () => {
    expect(page(empty(0, 1), [black('empty'), color('empty')])).toBeUndefined();
  });
});
