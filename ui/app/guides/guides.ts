import type { ComponentType } from 'react';
import type { HealthCause, PrinterHealth } from '../../bridge';
import type { TextKey } from '../../locales/translate';
import { CloseFeeder, CloseTheCover, EmptyFeeder, OpenFeeder, OpenTheCover, PullSheet, PullTray, PushTray, StraightenStack } from './drawings';

export type GuideKind = 'paper' | 'jam' | 'feeder';

interface Guide {
  title: TextKey;
  /** Before touching anything. */
  caution?: { title: TextKey; text: TextKey };
  steps: readonly { Drawing: ComponentType; title: TextKey; text: TextKey }[];
  done: TextKey;
}

/** What to do with one's hands, move after move. The same for every brand. */
export const guides: Readonly<Record<GuideKind, Guide>> = {
  paper: {
    title: 'guide.paper',
    steps: [
      { Drawing: PullTray, title: 'guide.paper.pull', text: 'guide.paper.pull.text' },
      { Drawing: StraightenStack, title: 'guide.paper.straighten', text: 'guide.paper.straighten.text' },
      { Drawing: PushTray, title: 'guide.paper.push', text: 'guide.paper.push.text' },
    ],
    done: 'printer.paperBack',
  },
  jam: {
    title: 'guide.jam',
    caution: { title: 'guide.jam.hot', text: 'guide.jam.hot.text' },
    steps: [
      { Drawing: OpenTheCover, title: 'guide.jam.open', text: 'guide.jam.open.text' },
      { Drawing: PullSheet, title: 'guide.jam.pull', text: 'guide.jam.pull.text' },
      { Drawing: CloseTheCover, title: 'guide.jam.close', text: 'guide.jam.close.text' },
    ],
    done: 'guide.done',
  },
  feeder: {
    title: 'guide.feeder',
    steps: [
      { Drawing: OpenFeeder, title: 'guide.feeder.open', text: 'guide.feeder.open.text' },
      { Drawing: EmptyFeeder, title: 'guide.feeder.empty', text: 'guide.feeder.empty.text' },
      { Drawing: CloseFeeder, title: 'guide.feeder.close', text: 'guide.feeder.close.text' },
    ],
    done: 'guide.done',
  },
};

/** An empty tray that stops nothing needs no guide. */
export function guideOf({ kind, severity }: HealthCause): GuideKind | undefined {
  if (kind === 'paperJam') return 'jam';
  if (kind === 'scanFeederBlocked') return 'feeder';
  return (kind === 'paperEmpty' || kind === 'feedFailure') && severity === 'blocking' ? 'paper' : undefined;
}

/** What the printer still complains of, among what the guide was to settle. */
export const remaining = (kind: GuideKind, { causes }: PrinterHealth): HealthCause | undefined => causes.find((cause) => guideOf(cause) === kind);

/** Why the moves were not enough. */
export function stillThere(kind: GuideKind, cause: HealthCause): { title: TextKey; text: TextKey } {
  if (kind === 'jam') return { title: 'guide.jam.still', text: 'guide.jam.still.do' };
  if (kind === 'feeder') return { title: 'guide.feeder.still', text: 'guide.feeder.still.do' };
  if (cause.kind === 'feedFailure') return { title: 'guide.paper.still', text: 'guide.paper.still.do' };
  return { title: 'printer.paperBack.notYet', text: 'printer.paperBack.notYet.do' };
}
