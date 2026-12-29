import { act, renderHook } from '@testing-library/react';
import { expect, test, vi } from 'vitest';
import { useUpdates } from '../../app/updates/useUpdates';
import type { Bridge, UpdateState } from '../../bridge';

const state = (stage: UpdateState['stage']): UpdateState => ({
  source: 'releases',
  stage,
  lastCheck: null,
  offer: null,
  received: 0,
  problem: null,
  isAnnounced: false,
  isJustInstalled: false,
});

test('what is announced while the state is read is newer than what was read', async () => {
  let announce: (next: UpdateState) => void = () => {};
  let answer: (read: UpdateState) => void = () => {};
  const bridge = {
    on: (_: string, listener: typeof announce) => {
      announce = listener;
      return () => {};
    },
    call: () => new Promise<UpdateState>((resolve) => (answer = resolve)),
  } as unknown as Bridge;

  const { result } = renderHook(() => useUpdates(bridge));
  expect(result.current.state).toBeNull();
  act(() => announce(state('checking')));
  await act(async () => answer(state('idle')));
  expect(result.current.state?.stage).toBe('checking');
});

test('an order that fails breaks nothing', async () => {
  const call = vi.fn(() => Promise.reject(new Error('closing')));
  const bridge = { on: () => () => {}, call } as unknown as Bridge;
  const { result } = renderHook(() => useUpdates(bridge));
  await act(async () => result.current.install());
  expect(call).toHaveBeenLastCalledWith('updates.install', {});
  expect(result.current.state).toBeNull();
});
