import type { LanguageChoice } from '../bridge';
import en from './en.json';
import fr from './fr.json';

export type TextKey = keyof typeof en;
export type Language = 'en' | 'fr';
export type Translate = (key: TextKey, parameters?: Readonly<Record<string, string>>) => string;

const texts: Record<Language, Record<TextKey, string>> = { en, fr };

export function resolveLanguage(choice: LanguageChoice, system: string): Language {
  if (choice === 'system') return system.toLowerCase().startsWith('fr') ? 'fr' : 'en';
  return choice === 'french' ? 'fr' : 'en';
}

export function translator(language: Language): Translate {
  return (key, parameters = {}) =>
    texts[language][key].replace(/\{(\w+)\}/g, (whole, name: string) => parameters[name] ?? whole);
}
