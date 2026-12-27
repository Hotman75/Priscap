import { cleanup, render, screen } from '@testing-library/react';
import { afterEach, expect, test, vi } from 'vitest';
import { FailureBoundary } from '../../app/failure/FailureBoundary';
import { reportTo } from '../../app/failure/report';
import type { Bridge } from '../../bridge';

afterEach(() => {
  cleanup();
  vi.restoreAllMocks();
});

test('an interface that cannot be drawn is replaced by an explanation', () => {
  vi.spyOn(console, 'error').mockImplementation(() => {});
  document.documentElement.lang = 'fr';
  const Broken = () => {
    throw new Error('broken');
  };
  render(
    <FailureBoundary>
      <Broken />
    </FailureBoundary>,
  );
  expect(screen.getByRole('alert').textContent).toContain('Cet écran ne fonctionne plus');
  expect(screen.getByRole('button', { name: 'Recharger' })).toBeTruthy();
});

test('failures reach the log, and a failed report is dropped', async () => {
  const call = vi.fn().mockRejectedValue(new Error('closed'));
  const report = reportTo({ call } as unknown as Bridge);
  report(new Error('broken'));
  await Promise.resolve();
  expect(call).toHaveBeenCalledExactlyOnceWith('app.reportFailure', { details: expect.stringContaining('broken') });
});
