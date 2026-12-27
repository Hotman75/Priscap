import { type Bridge, createBridge } from './client';
import { webViewTransport } from './transport';

/** Connects to the core, or to its stand-in during development. */
export async function connect(): Promise<Bridge> {
  const transport = webViewTransport();
  if (transport) return createBridge(transport);
  if (import.meta.env.DEV) {
    const { fakeCore } = await import('./fakeCore');
    return createBridge(fakeCore());
  }
  throw new Error('The interface only runs inside the app.');
}

export { type Bridge, BridgeError } from './client';
export type * from './contract.generated';
