import { act, cleanup, renderHook } from '@testing-library/react';
import type { ReactNode } from 'react';
import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import { type Printers, PrintersContext } from '../../app/printers/printers';
import { usePaperBack } from '../../app/printers/usePaperBack';
import type { PrinterCard } from '../../bridge';
import { BridgeError } from '../../bridge/client';

beforeEach(() => void vi.useFakeTimers());
afterEach(() => (cleanup(), vi.useRealTimers()));

const printer = (state: string, kind?: string) =>
  ({ id: 'one', health: { state, causes: kind ? [{ kind, severity: 'blocking', subjects: [], canContinue: false }] : [] } }) as unknown as PrinterCard;
const outOfPaper = () => printer('stopped', 'paperEmpty');

function setUp() {
  const call = vi.fn(async (): Promise<unknown> => ({}));
  const wrapper = ({ children }: { children: ReactNode }) => <PrintersContext value={{ bridge: { call } } as unknown as Printers}>{children}</PrintersContext>;
  const { result, rerender } = renderHook(({ card, isWatched }: { card: PrinterCard; isWatched: boolean }) => usePaperBack(card, isWatched), {
    wrapper,
    initialProps: { card: outOfPaper(), isWatched: true },
  });
  return {
    call,
    paper: () => result.current,
    become: (card: PrinterCard, isWatched = true) => rerender({ card, isWatched }),
    tell: async (time = 3000) => {
      act(() => void result.current.tell());
      await act(() => vi.advanceTimersByTimeAsync(time));
    },
  };
}

test('the printer is asked a second time before it is said not to see the paper', async () => {
  const { call, paper, tell } = setUp();
  await tell(1000);
  expect(call).toHaveBeenCalledTimes(1);
  expect(paper().isStillMissing).toBe(false);
  await act(() => vi.advanceTimersByTimeAsync(2000));
  expect(call).toHaveBeenCalledTimes(2);
  expect(paper().isStillMissing).toBe(true);
});

test('a printer that goes on is not asked again, and the next stop is another story', async () => {
  const { call, paper, become, tell } = setUp();
  await tell(1000);
  become(printer('busy'));
  expect(paper().isGoingAgain).toBe(true);
  await act(() => vi.advanceTimersByTimeAsync(3000));
  expect(call).toHaveBeenCalledTimes(1);
  become(printer('stopped', 'paperJam'));
  become(printer('busy'));
  expect(paper().isGoingAgain).toBe(false);
  become(outOfPaper());
  expect(paper().isStillMissing).toBe(false);
});

test('what was said is forgotten when the print goes on', async () => {
  const { paper, become, tell } = setUp();
  await tell();
  become(outOfPaper(), false);
  become(outOfPaper());
  expect(paper().isStillMissing).toBe(false);
});

test('a look that failed is told until the printer goes on', async () => {
  const { call, paper, become, tell } = setUp();
  call.mockRejectedValueOnce(new BridgeError('error.unexpected'));
  await tell();
  expect(paper().checking.failure).not.toBeNull();
  expect(paper().isStillMissing).toBe(false);
  become(printer('busy'));
  expect(paper().checking.failure).toBeNull();
  expect(paper().isGoingAgain).toBe(false);
});
