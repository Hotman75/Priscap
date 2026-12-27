/** Carries messages between the interface and the core. */
export interface Transport {
  send(message: unknown): void;
  listen(receive: (message: unknown) => void): void;
}

interface WebView {
  postMessage(message: unknown): void;
  addEventListener(type: 'message', listener: (event: { data: unknown }) => void): void;
}

/** The transport of the desktop app, or null in an ordinary browser. */
export function webViewTransport(): Transport | null {
  const webview = (globalThis as { chrome?: { webview?: WebView } }).chrome?.webview;
  if (!webview) return null;
  return {
    send: (message) => webview.postMessage(message),
    listen: (receive) => webview.addEventListener('message', (event) => receive(event.data)),
  };
}
