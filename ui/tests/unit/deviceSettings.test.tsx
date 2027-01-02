import { act, cleanup, renderHook } from '@testing-library/react';
import type { ReactNode } from 'react';
import { afterEach, expect, test, vi } from 'vitest';
import { useDeviceSettings } from '../../app/printer/useDeviceSettings';
import { type Printers, PrintersContext } from '../../app/printers/printers';

afterEach(cleanup);

const read = (minutes: number, sound: string) => ({ isComplete: true, items: [{ kind: 'sleep', minutes }, { kind: 'keySound', sound }] });

/** Each reading is answered when the test says so. */
async function setUp() {
  const answers: ((list: unknown) => void)[] = [];
  const call = vi.fn(() => new Promise<unknown>((resolve) => answers.push(resolve)));
  const wrapper = ({ children }: { children: ReactNode }) => <PrintersContext value={{ bridge: { call } } as unknown as Printers}>{children}</PrintersContext>;
  const { result } = renderHook(() => useDeviceSettings('one'), { wrapper });
  const answer = (index: number, list: unknown) => act(async () => answers[index]!(list));
  await answer(0, read(5, 'soft'));
  return { call, answer, hook: () => result.current };
}

test('a change made during a reading does not lose what the reading was for', async () => {
  const { call, answer, hook } = await setUp();
  act(() => hook().refresh());
  act(() => hook().correct('keySound', { sound: 'loud' }));
  expect(call).toHaveBeenCalledTimes(3);
  // Read before the change: not shown.
  await answer(1, read(10, 'soft'));
  expect(hook().settings).toMatchObject(read(5, 'loud'));
  await answer(2, read(10, 'loud'));
  expect(hook().settings).toMatchObject(read(10, 'loud'));
});

test('a change asks for no reading when none was on its way', async () => {
  const { call, answer, hook } = await setUp();
  act(() => hook().refresh());
  await answer(1, read(5, 'soft'));
  act(() => hook().correct('keySound', { sound: 'loud' }));
  expect(call).toHaveBeenCalledTimes(2);
  expect(hook().settings).toMatchObject(read(5, 'loud'));
});
