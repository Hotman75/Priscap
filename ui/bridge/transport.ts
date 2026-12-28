/** Carries messages between the interface and the core. */
export interface Transport {
  send(message: unknown): void;
  /** Hands over files dropped on the page. Only the core learns where they are. */
  sendFiles(token: string, files: readonly File[]): void;
  listen(receive: (message: unknown) => void): void;
}

interface WebView {
  postMessage(message: unknown): void;
  postMessageWithAdditionalObjects(message: unknown, objects: readonly unknown[]): void;
  addEventListener(type: 'message', listener: (event: { data: unknown }) => void): void;
}

/** The transport of the desktop app, or null in an ordinary browser. */
export function webViewTransport(): Transport | null {
  const webview = (globalThis as { chrome?: { webview?: WebView } }).chrome?.webview;
  if (!webview) return null;
  return {
    send: (message) => webview.postMessage(message),
    sendFiles: (token, files) => webview.postMessageWithAdditionalObjects({ kind: 'files', token }, files),
    listen: (receive) => webview.addEventListener('message', (event) => receive(event.data)),
  };
}
