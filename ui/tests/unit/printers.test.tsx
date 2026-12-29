import { act, cleanup, render } from '@testing-library/react';
import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import { type Printers, usePrinters } from '../../app/printers/printers';
import { PrintersProvider } from '../../app/printers/PrintersProvider';
import type { Bridge, HealthCauseKind, HealthState, PrinterList } from '../../bridge';

beforeEach(() => void vi.useFakeTimers());
afterEach(() => (cleanup(), vi.useRealTimers(), vi.restoreAllMocks()));

const list = (state: HealthState, selectedId = 'one', ...kinds: HealthCauseKind[]): PrinterList => ({
  printers: ['one', 'two'].map((id) => ({
    id, name: id, model: null, address: null, abilities: [], pictureUrl: null, hasInk: null, pause: null, 
    health: { state, causes: kinds.map((kind) => ({ kind, severity: 'information', isCertain: true, canContinue: false, message: null, subjects: [] })), trays: [], supplies: [], acceptsJobs: true },
  })),
  selectedId,
});

let printers: Printers;
function Probe() {
  printers = usePrinters();
  return null;
}

function setUp(initial: PrinterList) {
  const listeners = new Map<string, (data: unknown) => void>();
  const call = vi.fn((_: string, _request: unknown) => Promise.resolve({}));
  const bridge = { call, on: (name: string, listener: (data: unknown) => void) => (listeners.set(name, listener), () => {}) } as unknown as Bridge;
  render(<PrintersProvider bridge={bridge} initial={initial}><Probe /></PrintersProvider>);
  return { call, send: (name: string, data: unknown) => act(() => listeners.get(name)!(data)) };
}

test('the selected printer is asked at once, then regularly', () => {
  const { call } = setUp(list('ready', 'two'));
  expect(call.mock.calls).toEqual([['printers.refresh', { id: 'two' }]]);
  act(() => void vi.advanceTimersByTime(60_000));
  expect(call).toHaveBeenCalledTimes(3);
});

test('a printer that does not answer is asked less often', () => {
  const { call } = setUp(list('unreachable'));
  act(() => void vi.advanceTimersByTime(110_000));
  expect(call).toHaveBeenCalledTimes(1);
  act(() => void vi.advanceTimersByTime(20_000));
  expect(call).toHaveBeenCalledTimes(2);
});

test('nothing is asked while the window is hidden, and it is as soon as it shows', () => {
  const visibility = vi.spyOn(document, 'visibilityState', 'get').mockReturnValue('hidden');
  const { call } = setUp(list('ready'));
  act(() => void vi.advanceTimersByTime(90_000));
  expect(call).not.toHaveBeenCalled();
  visibility.mockReturnValue('visible');
  act(() => void document.dispatchEvent(new Event('visibilitychange')));
  expect(call).toHaveBeenCalledTimes(1);
});

test('a printer found again is announced until it is dismissed, on its own screen only', () => {
  const { send } = setUp(list('ready'));
  send('printers.foundAgain', { id: 'two' });
  expect(printers.hasMoved).toBe(false);
  send('printers.changed', list('ready', 'two'));
  expect(printers.hasMoved).toBe(true);
  act(() => printers.dismissMoved());
  expect(printers.hasMoved).toBe(false);
});

const cause = (kind: HealthCauseKind, ...subjects: number[]) => ({ kind, severity: 'information', isCertain: true, canContinue: false, message: null, subjects }) as const;

test('what was read stays read until it is over', () => {
  const { send } = setUp(list('ready', 'one', 'coverOpen'));
  const isRead = () => printers.isRead(cause('coverOpen'));
  act(() => printers.markRead(cause('coverOpen')));
  expect(isRead()).toBe(true);
  send('printers.changed', list('ready', 'two', 'coverOpen'));
  expect(isRead()).toBe(false);
  // A printer that says nothing does not say that it is over.
  send('printers.changed', list('unreachable'));
  expect(isRead()).toBe(true);
  send('printers.changed', list('unknown'));
  expect(isRead()).toBe(true);
  send('printers.changed', list('ready'));
  expect(isRead()).toBe(false);
});

test('a second cartridge that runs low is news', () => {
  setUp(list('ready', 'one', 'supplyLow'));
  act(() => printers.markRead(cause('supplyLow', 0)));
  expect(printers.isRead(cause('supplyLow', 0))).toBe(true);
  expect(printers.isRead(cause('supplyLow', 0, 1))).toBe(false);
});

test('without a printer, nothing is asked', () => {
  const { call } = setUp({ printers: [], selectedId: null });
  act(() => void vi.advanceTimersByTime(300_000));
  expect(printers.selected).toBeNull();
  expect(call).not.toHaveBeenCalled();
});

test('another message of the printer is news again', () => {
  setUp(list('ready'));
  const says = (message: string) => ({ ...cause('other'), message });
  act(() => printers.markRead(says('Odd noise')));
  expect([printers.isRead(says('Odd noise')), printers.isRead(says('Odd smell'))]).toEqual([true, false]);
});

test('a message that was read stays so when one reading comes without it', () => {
  const says = { ...cause('other'), message: 'Odd noise' };
  const { send } = setUp(list('ready'));
  act(() => printers.markRead(says));
  send('printers.changed', list('ready', 'one', 'other'));
  expect(printers.isRead(says)).toBe(true);
  send('printers.changed', list('ready'));
  expect(printers.isRead(says)).toBe(false);
});
