import type { Page } from '@playwright/test';

/** Drops a file of the disk on the window: only a real file has a path the app can read. */
export async function drop(page: Page, path: string) {
  await page.evaluate(() => {
    const input = document.createElement('input');
    input.type = 'file';
    input.id = 'dropped-by-test';
    document.body.append(input);
  });
  // The browser itself takes the path: the test tool would only send the content.
  const session = await page.context().newCDPSession(page);
  const { root } = await session.send('DOM.getDocument');
  const { nodeId } = await session.send('DOM.querySelector', { nodeId: root.nodeId, selector: '#dropped-by-test' });
  await session.send('DOM.setFileInputFiles', { nodeId, files: [path] });
  await session.detach();
  await page.evaluate(() => {
    const input = document.querySelector<HTMLInputElement>('#dropped-by-test')!;
    const dataTransfer = new DataTransfer();
    for (const file of input.files!) dataTransfer.items.add(file);
    input.remove();
    for (const type of ['dragover', 'drop']) document.body.dispatchEvent(new DragEvent(type, { dataTransfer, bubbles: true, cancelable: true }));
  });
}
