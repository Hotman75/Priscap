import { BellRing, Check, Droplets, Globe, Trash2 } from 'lucide-react';
import { useState } from 'react';
import type { PrinterCard } from '../../bridge';
import { Button } from '../../design-system/components/Button';
import { List, Row } from '../../design-system/components/List';
import { Message } from '../../design-system/components/Message';
import { Page, PageGroup } from '../../design-system/components/Page';
import { TextField } from '../../design-system/components/TextField';
import type { TextKey } from '../../locales/translate';
import { usePreferences } from '../preferences/preferences';
import { DeviceSettings } from './DeviceSettings';
import type { PrinterPage } from './pages';
import { usePrinters } from '../printers/printers';
import { useAction } from '../printers/useAction';

export function SettingsScreen({ printer, onBack, onOpen }: { printer: PrinterCard; onBack(): void; onOpen(page: PrinterPage): void }) {
  const { t } = usePreferences();
  const { bridge } = usePrinters();
  const [name, setName] = useState(printer.name);
  const [done, setDone] = useState<TextKey | null>(null);
  const [isLeaving, setLeaving] = useState(false);
  const [hasStayed, setStayed] = useState(false);
  const [isExamining, setExamining] = useState(false);
  const { isRunning, failure, run } = useAction();
  const { id, abilities } = printer;
  const wanted = name.trim();
  const canRename = wanted !== '' && wanted !== printer.name && !isRunning;

  const act = async (work: () => Promise<unknown>, success: TextKey | null = null) => {
    setDone(null);
    if (await run(work)) setDone(success);
  };
  const examine = async () => {
    setExamining(true);
    await act(() => bridge.call('printers.examine', { id }), 'settings.examined');
    setExamining(false);
  };
  // Another printer takes its place: its settings are not what was asked for.
  const remove = async () => {
    if (await run(() => bridge.call('printers.remove', { id }))) onBack();
  };
  const stay = () => {
    setLeaving(false);
    setStayed(true);
  };

  return (
    <Page title={printer.name} back={{ text: t('common.back'), onPress: onBack }}>
      {failure && <Message text={t(failure.code, failure.parameters)} />}
      {done && <Message tone="ok" text={t(done)} />}
      <TextField
        label={t('settings.name')}
        value={name}
        onChange={setName}
        onSubmit={() => canRename && act(() => bridge.call('printers.rename', { id, name: wanted }))}
        maxLength={80}
      >
        <Button type="submit" disabled={!canRename}>
          {t('settings.name.save')}
        </Button>
      </TextField>
      <PageGroup title={t('settings.about')}>
        <List label={t('settings.about')}>
          <Row title={t('settings.model')}>
            <span className="row-value">{printer.model ?? t('settings.unknown')}</span>
          </Row>
          <Row title={t('settings.address')}>
            <span className="row-value">{printer.address ?? t('settings.unknown')}</span>
          </Row>
          {abilities.includes('identify') && (
            <Row icon={BellRing} title={t('settings.identify')} note={t('settings.identify.note')}>
              <Button
                disabled={isRunning}
                onClick={() => act(() => bridge.call('printers.identify', { id }), 'settings.identified')}
              >
                {t('settings.identify')}
              </Button>
            </Row>
          )}
        </List>
      </PageGroup>
      <PageGroup title={t('settings.abilities')}>
        {abilities.length > 0 ? (
          <List label={t('settings.abilities')}>
            {abilities.map((ability) => (
              <Row key={ability} icon={Check} title={t(`ability.${ability}`)} />
            ))}
          </List>
        ) : (
          <p>{t('settings.abilities.none')}</p>
        )}
        <div className="page-line">
          <p className="page-note">{t('settings.abilities.note')}</p>
          <Button disabled={isRunning} onClick={examine}>
            {t(isExamining ? 'printer.checking' : 'printer.checkAgain')}
          </Button>
        </div>
      </PageGroup>
      <DeviceSettings key={id} printerId={id} onUpdates={() => onOpen('cartridge-choice')} />
      <List label={t('settings.other')}>
        <Row icon={Droplets} title={t('cartridgeChoice.title')} note={t('cartridgeChoice.link.note')} onPress={() => onOpen('cartridge-choice')} />
        <Row icon={Globe} title={t('settings.other')} note={t('settings.other.note')} onPress={() => onOpen('device-page')} />
      </List>
      {isLeaving ? (
        <Message title={t('settings.remove.ask', { name: printer.name })} text={t('settings.remove.text')}>
          <Button disabled={isRunning} onClick={remove}>
            {t('settings.remove.yes')}
          </Button>
          <Button autoFocus onClick={stay}>
            {t('settings.remove.no')}
          </Button>
        </Message>
      ) : (
        <Button className="page-start" autoFocus={hasStayed} onClick={() => setLeaving(true)}>
          <Trash2 size={18} aria-hidden />
          {t('settings.remove')}
        </Button>
      )}
    </Page>
  );
}
