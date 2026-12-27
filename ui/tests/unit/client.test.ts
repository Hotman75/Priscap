import { expect, test, vi } from 'vitest';
import { BridgeError, createBridge } from '../../bridge/client';

function setUp() {
  let receive: (message: unknown) => void = () => {};
  const send = vi.fn();
  const bridge = createBridge({ send, listen: (next) => void (receive = next) }, 1);
  return { bridge, send, receive: (message: unknown) => receive(message) };
}

const settings = { theme: 'dark', language: 'french' } as const;

test('answers reach the command that asked, in any order', async () => {
  const { bridge, receive } = setUp();
  const first = bridge.call('settings.read', {});
  const second = bridge.call('settings.save', settings);
  receive({ kind: 'response', id: 2, ok: true, data: 'second' });
  receive({ kind: 'response', id: 1, ok: true, data: 'first' });
  expect(await first).toBe('first');
  expect(await second).toBe('second');
});

test('a failure carries its code and parameters', async () => {
  const { bridge, receive } = setUp();
  const call = bridge.call('settings.read', {});
  receive({ kind: 'response', id: 1, ok: false, error: { code: 'error.storageFailed', parameters: { a: 'b' } } });
  const error = await call.catch((reason: unknown) => reason);
  expect(error).toBeInstanceOf(BridgeError);
  expect(error).toMatchObject({ code: 'error.storageFailed', parameters: { a: 'b' } });
});

test('canceling tells the core, once and only while the command runs', async () => {
  const { bridge, send, receive } = setUp();
  const running = new AbortController();
  const call = bridge.call('settings.read', {}, running.signal);
  running.abort();
  expect(send).toHaveBeenLastCalledWith({ kind: 'cancel', id: 1 });
  receive({ kind: 'response', id: 1, ok: false, error: { code: 'error.canceled', parameters: {} } });
  await expect(call).rejects.toMatchObject({ code: 'error.canceled' });

  const finished = new AbortController();
  const done = bridge.call('settings.read', {}, finished.signal);
  receive({ kind: 'response', id: 2, ok: true, data: settings });
  await done;
  send.mockClear();
  finished.abort();
  expect(send).not.toHaveBeenCalled();
});

test('events reach their listeners until they stop listening', () => {
  const { bridge, receive } = setUp();
  const listener = vi.fn();
  const stop = bridge.on('settings.changed', listener);
  receive({ kind: 'event', name: 'settings.changed', data: settings });
  stop();
  receive({ kind: 'event', name: 'settings.changed', data: settings });
  expect(listener).toHaveBeenCalledExactlyOnceWith(settings);
});
