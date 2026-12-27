import type { Bridge } from '../../bridge';

export type Report = (error: unknown) => void;

const describe = (error: unknown) => (error instanceof Error ? (error.stack ?? error.message) : String(error));

/** Writes the failures of the interface to the local log of the core. */
export function reportTo(bridge: Bridge): Report {
  // A report that fails is dropped: reporting it would never end.
  const report: Report = (error) => void bridge.call('app.reportFailure', { details: describe(error) }).catch(() => {});
  addEventListener('error', (event) => report(event.error ?? event.message));
  addEventListener('unhandledrejection', (event) => report(event.reason));
  return report;
}
