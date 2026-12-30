import { act, cleanup, renderHook } from '@testing-library/react';
import type { ReactNode } from 'react';
import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import { guideOf } from '../../app/guides/guides';
import { useGuideCheck } from '../../app/guides/useGuideCheck';
import { type Printers, PrintersContext } from '../../app/printers/printers';
import type { HealthCause, PrinterCard } from '../../bridge';
import { BridgeError } from '../../bridge/client';

beforeEach(() => void vi.useFakeTimers());
afterEach(() => (cleanup(), vi.useRealTimers()));

const cause = (kind: string, severity = 'blocking') => ({ kind, severity, subjects: [] }) as unknown as HealthCause;
const printer = (...causes: HealthCause[]) => inState(causes.length ? 'stopped' : 'ready', ...causes);
const inState = (state: string, ...causes: HealthCause[]) => ({ id: 'one', health: { state, causes } }) as unknown as PrinterCard;

function setUp(card: PrinterCard | undefined, call = vi.fn(async (): Promise<unknown> => ({}))) {
  const onSettled = vi.fn();
  const wrapper = ({ children }: { children: ReactNode }) => <PrintersContext value={{ bridge: { call } } as unknown as Printers}>{children}</PrintersContext>;
  const { result, rerender } = renderHook(({ card }: { card: PrinterCard | undefined }) => useGuideCheck('jam', card, onSettled), { wrapper, initialProps: { card } });
  return {
    call,
    onSettled,
    check: () => result.current,
    become: (card: PrinterCard) => rerender({ card }),
    tell: async (time = 3000) => {
      act(() => result.current.tell());
      await act(() => vi.advanceTimersByTimeAsync(time));
    },
  };
}

test('each stop leads to its own moves', () => {
  expect(guideOf(cause('paperJam'))).toBe('jam');
  expect(guideOf(cause('scanFeederBlocked', 'attention'))).toBe('feeder');
  expect(guideOf(cause('feedFailure'))).toBe('paper');
  expect(guideOf(cause('paperEmpty'))).toBe('paper');
  // Another tray has paper: nothing to do.
  expect(guideOf(cause('paperEmpty', 'information'))).toBeUndefined();
  expect(guideOf(cause('coverOpen'))).toBeUndefined();
});

test('the guide stays as long as the printer complains, after two looks', async () => {
  const { call, onSettled, check, tell } = setUp(printer(cause('paperJam')));
  await tell();
  expect(call).toHaveBeenCalledTimes(2);
  expect(check().left?.kind).toBe('paperJam');
  expect(onSettled).not.toHaveBeenCalled();
});

test('the guide is left once the printer no longer complains, and not before the user says so', async () => {
  const { onSettled, become, tell } = setUp(printer(cause('paperJam')));
  become(printer(cause('coverOpen')));
  expect(onSettled).not.toHaveBeenCalled();
  become(printer(cause('paperJam')));
  await tell(1000);
  become(printer());
  expect(onSettled).not.toHaveBeenCalled();
  await act(() => vi.advanceTimersByTimeAsync(2000));
  expect(onSettled).toHaveBeenCalledTimes(1);
});

test('a cover opened to start again does not close the guide', async () => {
  const { onSettled, check, become, tell } = setUp(printer(cause('paperJam')));
  await tell();
  become(printer(cause('coverOpen')));
  expect(check().left).toBeUndefined();
  expect(onSettled).not.toHaveBeenCalled();
  become(printer());
  expect(onSettled).not.toHaveBeenCalled();
  await tell();
  expect(onSettled).toHaveBeenCalledTimes(1);
});

test('a printer switched off to make the moves is not said to be well', async () => {
  const { call, onSettled, check, become, tell } = setUp(printer(cause('paperJam')));
  become(inState('unreachable'));
  await tell();
  expect(call).toHaveBeenCalledTimes(2);
  expect(check().isUnheard).toBe(true);
  expect(onSettled).not.toHaveBeenCalled();
});

test('a look that failed does not hold the guide once all is well', async () => {
  const call = vi.fn(async (): Promise<unknown> => ({})).mockRejectedValueOnce(new BridgeError('error.unexpected'));
  const { onSettled, check, become, tell } = setUp(printer(cause('paperJam')), call);
  await tell();
  expect(check().checking.failure).not.toBeNull();
  become(printer());
  await tell();
  expect(onSettled).toHaveBeenCalledTimes(1);
});

test('without a printer to ask, the guide is left at once', async () => {
  const { call, onSettled, tell } = setUp(undefined);
  await tell(0);
  expect(call).not.toHaveBeenCalled();
  expect(onSettled).toHaveBeenCalledTimes(1);
});

test('a printer that does not answer is not said to be still jammed', async () => {
  const { onSettled, check, tell } = setUp(printer(cause('paperJam')), vi.fn(async () => Promise.reject(new BridgeError('error.unexpected'))));
  await tell();
  expect(check().checking.failure).not.toBeNull();
  expect(check().left).toBeUndefined();
  expect(onSettled).not.toHaveBeenCalled();
});
