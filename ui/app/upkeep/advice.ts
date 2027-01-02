import type { TextKey } from '../../locales/translate';

interface Advice {
  title: TextKey;
  steps: readonly { title: TextKey; note?: TextKey }[];
}

/** What to look at for each thing seen on the page, the simplest first. */
export const advices = {
  light: {
    title: 'light.title',
    steps: [
      { title: 'light.saving', note: 'light.saving.note' },
      { title: 'light.levels', note: 'light.levels.note' },
      { title: 'advice.testPage', note: 'light.testPage.note' },
    ],
  },
  smears: {
    title: 'smears.title',
    steps: [
      { title: 'smears.paper', note: 'smears.paper.note' },
      { title: 'smears.type', note: 'smears.type.note' },
      { title: 'smears.menu', note: 'smears.menu.note' },
    ],
  },
  blank: {
    title: 'blank.title',
    steps: [
      { title: 'blank.document', note: 'blank.document.note' },
      { title: 'blank.tape', note: 'blank.tape.note' },
      { title: 'advice.testPage', note: 'blank.testPage.note' },
    ],
  },
  tonerLight: {
    title: 'light.title',
    steps: [
      { title: 'tonerLight.saving', note: 'light.saving.note' },
      { title: 'tonerLight.level', note: 'tonerLight.level.note' },
      { title: 'tonerLight.rock', note: 'tonerLight.rock.note' },
    ],
  },
  marks: {
    title: 'marks.title',
    steps: [
      { title: 'marks.measure', note: 'marks.measure.note' },
      { title: 'marks.clean', note: 'marks.clean.note' },
      { title: 'marks.replace', note: 'marks.replace.note' },
    ],
  },
  powder: {
    title: 'powder.title',
    steps: [
      { title: 'powder.type', note: 'powder.type.note' },
      { title: 'powder.paper' },
      { title: 'powder.fuser', note: 'powder.fuser.note' },
    ],
  },
  tonerBlank: {
    title: 'blank.title',
    steps: [
      { title: 'blank.document', note: 'blank.document.note' },
      { title: 'tonerBlank.tape', note: 'tonerBlank.tape.note' },
      { title: 'tonerBlank.back' },
    ],
  },
} as const satisfies Record<string, Advice>;

export type AdviceKind = keyof typeof advices;
