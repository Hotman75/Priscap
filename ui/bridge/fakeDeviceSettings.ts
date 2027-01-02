import { BridgeError } from './client';
import type { PrinterSetting, PrinterSettingClass, PrinterSettingKind, PrinterSettingList, SettingChange } from './contract.generated';

const setting = (kind: PrinterSettingKind, group: PrinterSettingClass, value: Partial<PrinterSetting>): PrinterSetting => ({
  kind, class: group, source: 'maker', minutes: null, choices: [], isOn: null, sound: null, text: null, paper: null, ...value,
});

const standard: readonly PrinterSetting[] = [
  setting('defaultPaper', 'comfort', { source: 'standard', paper: { id: 'iso_a4_210x297mm', width: 210, height: 297 } }),
  setting('softwareVersion', 'control', { source: 'standard', text: 'NPM5CN2022AR' }),
];

const maker: readonly PrinterSetting[] = [
  setting('sleep', 'comfort', { minutes: 5, choices: [5, 10, 15] }),
  setting('autoOff', 'comfort', { minutes: 120 }),
  setting('keySound', 'comfort', { sound: 'soft' }),
  setting('screenLanguage', 'comfort', { text: 'fr' }),
  setting('adminPassword', 'pageOnly', { isOn: false }),
  setting('updateCheck', 'control', { isOn: true }),
  setting('automaticUpdates', 'control', { isOn: true }),
  setting('onlineServices', 'control', { isOn: true }),
];

/** The settings of the stand-in printer, which takes another delay before sleep. */
export function fakeDeviceSettings(scenario: string | null) {
  let sleep = 5;
  return {
    read(hasMakerPages: boolean): PrinterSettingList {
      const { items, ...list } = settingsOf(scenario, hasMakerPages);
      return { ...list, items: items.map((item) => (item.kind === 'sleep' ? { ...item, minutes: sleep } : item)) };
    },
    setSleep(minutes: number): SettingChange {
      if (scenario === 'sleepSilent') throw new BridgeError('error.noAnswer');
      if (scenario === 'sleepNotTaken') return { result: 'notTaken', before: sleep, now: sleep };
      if (scenario === 'sleepNotOffered') return { result: 'notOffered', before: sleep, now: sleep };
      if (scenario === 'sleepUnverified') return { result: 'unverified', before: sleep, now: null };
      const before = sleep;
      sleep = minutes;
      return { result: scenario === 'sleepOthers' ? 'changedWithOthers' : 'changed', before, now: minutes };
    },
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
