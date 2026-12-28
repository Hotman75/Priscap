// @vitest-environment jsdom
import { act, renderHook } from '@testing-library/react';
import { expect, test } from 'vitest';
import { type Bridge, BridgeError } from '../../bridge';
import { usePagesDesk } from '../../app/pages/usePagesDesk';

/** A core whose answers come when the test says so. */
function slowCore() {
  let tell: (state: unknown) => void = () => {};
  const answers: { done(document?: unknown): void; fail(): void }[] = [];
  const bridge = {
    on: (_: string, listener: typeof tell) => ((tell = listener), () => {}),
    call: (name: string) =>
      name === 'pages.read'
        ? Promise.resolve({ desk: 'scan', document: null })
        : new Promise<void>((resolve, reject) =>
            answers.push({
              done: (document) => (tell({ desk: 'scan', document }), resolve()),
              fail: () => reject(new BridgeError('error.unexpected')),
            }),
          ),
  } as unknown as Bridge;
  return { bridge, answers };
}

async function twoChanges() {
  const core = slowCore();
  const { result } = renderHook(() => usePagesDesk(core.bridge, 'scan'));
  await act(async () => {
    result.current.edit('pages.undo', {});
    result.current.edit('pages.undo', {});
  });
  return { ...core, desk: result };
}

test('whoever waits gets the pages as they are after the last change', async () => {
  const { answers, desk } = await twoChanges();
  const settled = desk.current.settled();
  await act(async () => answers[0]!.done({ name: 'first' }));
  await act(async () => answers[1]!.done({ name: 'second' }));
  expect(await settled).toEqual({ name: 'second' });
});

test('a change that failed holds back what was waiting, even when the next one worked', async () => {
  const { answers, desk } = await twoChanges();
  const settled = desk.current.settled().catch((error: unknown) => error);
  await act(async () => answers[0]!.fail());
  await act(async () => answers[1]!.done({ name: 'second' }));
  expect(await settled).toBeInstanceOf(BridgeError);
  // It has been told: asking again goes on.
  expect(await desk.current.settled()).toEqual({ name: 'second' });
});
