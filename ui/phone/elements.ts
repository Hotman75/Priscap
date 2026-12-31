import { icons } from 'virtual:phone-content';

type Child = Node | string;

/** Text is always set as text: the name of a file never becomes a part of the page. */
export function element<K extends keyof HTMLElementTagNameMap>(
  tag: K, properties: Partial<HTMLElementTagNameMap[K]> = {}, ...children: Child[]
): HTMLElementTagNameMap[K] {
  const made = Object.assign(document.createElement(tag), properties);
  made.append(...children);
  return made;
}

export function icon(name: string): SVGElement {
  const space = 'http://www.w3.org/2000/svg';
  const drawing = document.createElementNS(space, 'svg');
  drawing.setAttribute('viewBox', '0 0 24 24');
  drawing.setAttribute('class', 'icon');
  drawing.setAttribute('aria-hidden', 'true');
  for (const [tag, attributes] of icons[name] ?? []) {
    const part = document.createElementNS(space, tag);
    for (const [key, value] of Object.entries(attributes)) part.setAttribute(key, value);
    drawing.append(part);
  }

  return drawing;
}

export function action(name: string, title: string, note: string, onPress: () => void, isMain = false): HTMLButtonElement {
  return element('button', { type: 'button', className: isMain ? 'action main' : 'action', onclick: onPress },
    icon(name), element('span', {}, title, element('small', {}, note)));
}

/** A file to keep on the phone. */
export function download(name: string, title: string, note: string, address: string, isMain = false): HTMLAnchorElement {
  return element('a', { className: isMain ? 'action main' : 'action', href: address, download: '' },
    icon(name), element('span', {}, title, element('small', {}, note)));
}

export function link(title: string, onPress: () => void, name?: string): HTMLButtonElement {
  return element('button', { type: 'button', className: 'link', onclick: onPress }, ...(name ? [icon(name)] : []), title);
}
