import type { KeySoundLevel, SentAction, SentResult } from './contract.generated';

const color = ['#00FFFF', '#FF00FF', '#FFFF00'];

const ago = (hours: number, colors: string[], result: SentResult): SentAction => ({ at: Date.now() - hours * 3_600_000, kind: 'continueWithCartridge', colors, minutes: null, sound: null, language: null, result });

/** What the stand-in core sent to its printer. */
export function fakeSentActions(scenario: string | null) {
  let actions: SentAction[] =
    scenario === 'sentActions'
      ? [ago(1, color, 'accepted'), ago(29, color, 'notResumed'), ago(53, ['#000000'], 'unknown'), ago(77, ['#00FFFF'], 'acceptedWithOtherChanges')]
      : [];
  return {
    read: () => ({ actions }),
    add: (result: SentResult) => void (actions = [ago(0, color, result), ...actions]),
    addSleep: (minutes: number, result: SentResult) => void (actions = [{ ...ago(0, [], result), kind: 'sleep', minutes }, ...actions]),
    addKeySound: (sound: KeySoundLevel, result: SentResult) => void (actions = [{ ...ago(0, [], result), kind: 'keySound', sound }, ...actions]),
    addLanguage: (language: string, result: SentResult) => void (actions = [{ ...ago(0, [], result), kind: 'screenLanguage', language }, ...actions]),
  };
}
