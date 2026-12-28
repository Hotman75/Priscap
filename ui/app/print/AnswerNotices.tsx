import type { PrintAnswer } from '../../bridge';
import { Message } from '../../design-system/components/Message';
import type { Translate } from '../../locales/translate';
import { describeObstacle } from '../printers/wording';
import { settingNames } from './wording';

/** What the printer said instead of starting, for the user to decide. */
export function AnswerNotices({ answer, t }: { answer: PrintAnswer; t: Translate }) {
  const { obstacles, ignored } = answer;
  return (
    <>
      {obstacles?.causes.map((cause) => (
        <Message key={cause.kind} tone={cause.severity === 'blocking' ? 'blocked' : 'warning'} isBanner {...describeObstacle(cause, obstacles, t)} />
      ))}
      {obstacles?.causes.length === 0 && <Message tone="blocked" isBanner text={t('printFailure.notAccepting')} />}
      {ignored.length > 0 && <Message isBanner title={t('print.ignored.title')} text={t('print.ignored.text', { settings: settingNames(ignored, t) })} />}
    </>
  );
}
