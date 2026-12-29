import type { AppInfo, UpdateCheckChoice, UpdateState } from '../../bridge';
import { Button } from '../../design-system/components/Button';
import { List, Row } from '../../design-system/components/List';
import { Switch } from '../../design-system/components/Switch';
import type { Translate } from '../../locales/translate';
import { usePreferences } from '../preferences/preferences';
import { useFormats } from '../preferences/useFormats';
import type { Updates } from './useUpdates';
import './update-preferences.css';

interface Props {
  info: AppInfo;
  updates: Updates;
  onChoose(choice: UpdateCheckChoice): void;
  /** Shows what is new. */
  onOpen(): void;
}

/** The version of the app, and whether it looks for a newer one. */
export function UpdatePreferences({ info, updates, onChoose, onOpen }: Props) {
  const { settings, t } = usePreferences();
  const { momentInside } = useFormats();
  const { state } = updates;
  const current = `${info.name} ${info.version}`;

  if (!state || state.source === 'none') {
    return (
      <p className="preferences-version">
        {info.name} · {t('preferences.version', { version: info.version })}
      </p>
    );
  }
  if (state.source === 'store') {
    return (
      <section className="update-preferences">
        <h3>{t('updates.title')}</h3>
        <List>
          <Row title={current} note={t('updates.store')}>
            <span className="row-value">{t('updates.store.automatic')}</span>
          </Row>
        </List>
        <p>{t('updates.store.note', { name: info.name })}</p>
      </section>
    );
  }
  // Without the daily check, a version that was found long ago may not be the latest any more.
  const canCheck = state.stage !== 'available' ? state.stage === 'idle' || state.stage === 'checking' : settings.updateChecks === 'never';
  return (
    <section className="update-preferences">
      <h3>{t('updates.title')}</h3>
      <div aria-live="polite">
        <List>
          <Row title={t('updates.tell')} note={t('updates.tell.note')}>
            <Switch label={t('updates.tell')} isOn={settings.updateChecks === 'daily'} onChange={(isOn) => onChoose(isOn ? 'daily' : 'never')} />
          </Row>
          <Row title={current} note={standing(state, t, momentInside)}>
            {canCheck && (
              <Button disabled={state.stage === 'checking'} onClick={updates.check}>
                {t('updates.check')}
              </Button>
            )}
            {state.stage === 'available' && <Button onClick={onOpen}>{t('updates.see')}</Button>}
          </Row>
        </List>
      </div>
      <p>{t('updates.privacy', { name: info.name })}</p>
    </section>
  );
}

function standing({ stage, offer, problem, lastCheck }: UpdateState, t: Translate, moment: (date: Date) => string): string {
  if (stage === 'checking') return t('updates.checking');
  if (problem === 'checkFailed') return t('updates.checkFailed');
  if (offer) return t(stage === 'available' ? 'updates.newer' : 'updates.underWay', { version: offer.version });
  return lastCheck === null ? t('updates.neverChecked') : t('updates.upToDate', { when: moment(new Date(lastCheck)) });
}
