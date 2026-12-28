import { Printer, Radar, ScanLine, Wifi } from 'lucide-react';
import { useEffect, useRef, useState } from 'react';
import type { FoundPrinter, SearchProgress } from '../../bridge';
import { Button } from '../../design-system/components/Button';
import { List, Row } from '../../design-system/components/List';
import { Message } from '../../design-system/components/Message';
import { Page } from '../../design-system/components/Page';
import { Progress } from '../../design-system/components/Progress';
import { TextField } from '../../design-system/components/TextField';
import type { TextKey } from '../../locales/translate';
import { usePreferences } from '../preferences/preferences';
import { usePrinters } from '../printers/printers';
import { type Action, useAction } from '../printers/useAction';

interface Props {
  onAdded(): void;
  /** Missing when there is no printer yet: there is nowhere to go back to. */
  onBack?(): void;
}

const searching: SearchProgress = { isRunning: true, isWide: false, found: [] };

/** Finds the printers of the network, and adds the one that is chosen. */
export function AddScreen({ onAdded, onBack }: Props) {
  const { t } = usePreferences();
  const { bridge } = usePrinters();
  const [progress, setProgress] = useState(searching);
  const adding = useAction();
  const search = useAction();
  const startSearch = search.run;
  const isOpen = useRef(false);

  useEffect(() => {
    isOpen.current = true;
    return () => {
      isOpen.current = false;
    };
  }, []);

  useEffect(() => {
    const stopListening = bridge.on('search.changed', setProgress);
    void startSearch(() => bridge.call('search.start', { isWide: false }));
    return () => {
      stopListening();
      bridge.call('search.stop', {}).catch(() => {});
    };
  }, [bridge, startSearch]);

  const look = (isWide: boolean) => {
    adding.forget();
    setProgress({ ...progress, isRunning: true, isWide });
    void startSearch(() => bridge.call('search.start', { isWide }));
  };
  const add = async (work: () => Promise<unknown>) => {
    // The user may have gone elsewhere meanwhile: they stay there.
    if ((await adding.run(work)) && isOpen.current) onAdded();
  };

  const { found, isWide } = progress;
  const isRunning = progress.isRunning && !search.failure;
  const nothing = !isRunning && found.length === 0;
  const failure = adding.failure ?? search.failure;

  return (
    <Page
      title={t(nothing ? 'add.nothing.title' : 'add.title')}
      intro={t(nothing ? 'add.nothing.intro' : isRunning ? 'add.intro' : 'add.choose')}
      back={onBack && { text: t('common.back'), onPress: onBack }}
    >
      <p className="for-screen-readers" role="status">
        {!isRunning && !search.failure && t('add.finished', { count: String(found.length) })}
      </p>
      {failure && <Message text={t(failure.code, failure.parameters)} />}
      {adding.isRunning && <Progress text={t('add.adding')} />}
      {found.length > 0 && (
        <List label={t('add.found')}>
          {found.map((printer) => (
            <FoundRow
              key={printer.id}
              printer={printer}
              isDisabled={adding.isRunning}
              onPress={() => add(() => bridge.call('printers.addFound', { id: printer.id }))}
            />
          ))}
        </List>
      )}
      {isRunning && !adding.isRunning && <Progress text={t(isWide ? 'add.searchingWide' : 'add.searching')} />}
      {!isRunning && (
        <List>
          <Row
            icon={Wifi}
            title={t(nothing ? 'add.nothing.on' : 'add.notListed')}
            note={t(nothing ? 'add.nothing.on.note' : 'add.nothing.on')}
          >
            <Button kind={nothing ? 'main' : 'plain'} onClick={() => look(false)}>
              {t('add.again')}
            </Button>
          </Row>
          <Row icon={Radar} title={t('add.nothing.wide')} note={t('add.nothing.wide.note')}>
            <Button onClick={() => look(true)}>{t('add.widen')}</Button>
          </Row>
        </List>
      )}
      <AddressForm action={adding} onSubmit={(address) => add(() => bridge.call('printers.addAt', { address }))} />
    </Page>
  );
}

function FoundRow({ printer, isDisabled, onPress }: { printer: FoundPrinter; isDisabled: boolean; onPress(): void }) {
  const { t } = usePreferences();
  const { name, canPrint, canScan, isKept } = printer;
  const kind: TextKey = canPrint && canScan ? 'add.printsAndScans' : canScan ? 'add.scans' : 'add.prints';
  const icon = canPrint ? Printer : ScanLine;
  if (!isKept) return <Row icon={icon} title={name} note={t(kind)} isDisabled={isDisabled} onPress={onPress} />;
  return (
    <Row icon={icon} title={name} note={t(kind)}>
      <span className="row-value">{t('add.kept')}</span>
    </Row>
  );
}

function AddressForm({ action, onSubmit }: { action: Action; onSubmit(address: string): void }) {
  const { t } = usePreferences();
  const [address, setAddress] = useState('');
  const submit = () => {
    if (address.trim() && !action.isRunning) onSubmit(address.trim());
  };
  return (
    <details className="disclosure">
      <summary>{t('add.address')}</summary>
      <TextField
        label={t('add.address.label')}
        placeholder={t('add.address.example')}
        value={address}
        onChange={setAddress}
        onSubmit={submit}
        maxLength={253}
      >
        <Button type="submit" disabled={!address.trim() || action.isRunning}>
          {t('add.address.add')}
        </Button>
      </TextField>
    </details>
  );
}
