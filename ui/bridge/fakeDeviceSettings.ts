import { BridgeError } from './client';
import type { KeySoundChange, KeySoundLevel, PrinterSetting, PrinterSettingClass, PrinterSettingKind, PrinterSettingList, ScreenLanguageChange, SettingChange, SettingChangeResult } from './contract.generated';

const setting = (kind: PrinterSettingKind, group: PrinterSettingClass, value: Partial<PrinterSetting>): PrinterSetting => ({
  kind, class: group, source: 'maker', minutes: null, choices: [], isOn: null, sound: null, soundChoices: [], languageChoices: [], text: null, paper: null, ...value,
});

const standard: readonly PrinterSetting[] = [
  setting('defaultPaper', 'comfort', { source: 'standard', paper: { id: 'iso_a4_210x297mm', width: 210, height: 297 } }),
  setting('softwareVersion', 'control', { source: 'standard', text: 'NPM5CN2022AR' }),
];

const maker: readonly PrinterSetting[] = [
  setting('sleep', 'comfort', { minutes: 5, choices: [5, 10, 15] }),
  setting('autoOff', 'comfort', { minutes: 120 }),
  setting('keySound', 'comfort', { sound: 'soft', soundChoices: ['off', 'soft', 'medium', 'loud'] }),
  setting('screenLanguage', 'comfort', { text: 'fr', languageChoices: ['en', 'es', 'de', 'fr', 'it', 'pt', 'nl', 'da', 'sv', 'no', 'fi', 'ru', 'ko', 'zh-TW', 'ja'] }),
  setting('adminPassword', 'pageOnly', { isOn: false }),
  setting('updateCheck', 'control', { isOn: true }),
  setting('automaticUpdates', 'control', { isOn: true }),
  setting('onlineServices', 'control', { isOn: true }),
];

/** What comes of a change, by the end of the name of the scenario: "sleepNotTaken", "soundOthers"… */
const outcomes: Record<string, SettingChangeResult> = { NotTaken: 'notTaken', NotOffered: 'notOffered', Unverified: 'unverified', Others: 'changedWithOthers' };

/** One value that the stand-in printer lets change. @param name how its scenarios begin. */
function changeable<T>(name: string, scenario: string | null, first: T) {
  let value = first;
  return {
    get value() {
      return value;
    },
    set(to: T): { result: SettingChangeResult; before: T; now: T | null } {
      if (scenario === `${name}Silent`) throw new BridgeError('error.noAnswer');
      const result = (scenario?.startsWith(name) && outcomes[scenario.slice(name.length)]) || 'changed';
      const before = value;
      if (result === 'changed' || result === 'changedWithOthers') value = to;
      return { result, before, now: result === 'unverified' ? null : value };
    },
  };
}

/** The settings of the stand-in printer, which takes another delay before sleep, another sound of the keys and another language. */
export function fakeDeviceSettings(scenario: string | null) {
  const sleep = changeable('sleep', scenario, 5);
  const keySound = changeable<KeySoundLevel>('sound', scenario, 'soft');
  const language = changeable('language', scenario, 'fr');
  const current = (item: PrinterSetting): PrinterSetting => {
    if (item.kind === 'sleep') return { ...item, minutes: sleep.value };
    if (item.kind === 'screenLanguage') return { ...item, text: language.value };
    return item.kind === 'keySound' ? { ...item, sound: keySound.value } : item;
  };
  return {
    read(hasMakerPages: boolean): PrinterSettingList {
      const { items, ...list } = settingsOf(scenario, hasMakerPages);
      return { ...list, items: items.map(current) };
    },
    setSleep: (minutes: number): SettingChange => sleep.set(minutes),
    setKeySound: (level: KeySoundLevel): KeySoundChange => keySound.set(level),
    setLanguage: (code: string): ScreenLanguageChange => language.set(code),
  };
}

/** @param hasMakerPages Only some makers have pages that the app can read. */
function settingsOf(scenario: string | null, hasMakerPages: boolean): PrinterSettingList {
  if (scenario === 'settingsSilent') throw new BridgeError('error.noAnswer');
  if (scenario === 'settingsUntold') return { isComplete: true, items: [] };
  if (scenario === 'settingsBusy') return { isComplete: false, items: [] };
  if (scenario === 'settingsCut') return { isComplete: false, items: [...standard] };
  if (scenario === 'settingsUpdatesOff') {
    return { isComplete: true, items: [...standard, ...maker.map((item) => (item.kind === 'automaticUpdates' ? { ...item, isOn: false } : item))] };
  }
  return { isComplete: true, items: hasMakerPages ? [...standard, ...maker] : [...standard] };
}
