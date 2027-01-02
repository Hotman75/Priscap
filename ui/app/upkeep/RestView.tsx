import { Bell } from 'lucide-react';
import { Button } from '../../design-system/components/Button';
import { Message } from '../../design-system/components/Message';
import { PageGroup } from '../../design-system/components/Page';
import { Steps } from '../../design-system/components/Steps';
import type { Translate } from '../../locales/translate';

interface Props {
  isReminded: boolean;
  isRunning: boolean;
  onRemind(isWanted: boolean): void;
  onClean(): void;
  t: Translate;
}

/** After two cleanings, another one mostly wastes ink. */
export function RestView({ isReminded, isRunning, onRemind, onClean, t }: Props) {
  return (
    <>
      <Message isQuiet title={t('rest.enough')} text={t('rest.why')} />
      <PageGroup title={t('rest.do')}>
        <Steps
          label={t('rest.do')}
          steps={[
            { title: t('rest.off'), note: t('rest.off.note') },
            { title: t('rest.wait'), note: t('rest.wait.note') },
            { title: t('rest.again'), note: t('rest.again.note') },
          ]}
        />
      </PageGroup>
      {isReminded && <Message tone="ok" text={t('rest.reminded')} />}
      <div className="upkeep-actions">
        <Button kind={isReminded ? undefined : 'main'} disabled={isRunning} onClick={() => onRemind(!isReminded)}>
          <Bell size={18} aria-hidden />
          {t(isReminded ? 'rest.forget' : 'rest.remind')}
        </Button>
        <Button kind="quiet" disabled={isRunning} onClick={onClean}>
          {t('rest.anyway')}
        </Button>
      </div>
    </>
  );
}
