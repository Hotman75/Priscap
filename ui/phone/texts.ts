import { texts } from 'virtual:phone-content';
import type { Language, TextKey } from '../locales/translate';

export type PhoneKey = Extract<TextKey, `phone.page.${string}` | `size.${string}`>;

type Counted = PhoneKey extends infer K ? (K extends `${infer Start}.one` ? Start : never) : never;

export const language: Language = navigator.language.toLowerCase().startsWith('fr') ? 'fr' : 'en';

const mine = texts[language] as Readonly<Record<PhoneKey, string>>;

export function t(key: PhoneKey, parameters: Readonly<Record<string, string>> = {}): string {
  return mine[key].replace(/\{(\w+)\}/g, (whole, name: string) => parameters[name] ?? whole);
}

export function counted(key: Counted, count: number): string {
  return t(`${key}.${count === 1 ? 'one' : 'other'}` as PhoneKey, { count: String(count) });
}

export function megabytes(bytes: number): string {
  return t('size.megabytes', { value: new Intl.NumberFormat(language, { maximumFractionDigits: 0 }).format(bytes / 1_048_576) });
}
