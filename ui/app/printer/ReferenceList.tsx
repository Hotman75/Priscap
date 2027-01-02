import { Copy } from 'lucide-react';
import { useState } from 'react';
import type { SupplyChoice } from '../../bridge';
import { Button } from '../../design-system/components/Button';
import { List, Row } from '../../design-system/components/List';
import { useClipboard } from '../clipboard/useClipboard';
import { usePreferences } from '../preferences/preferences';
import { isToReplace } from '../printers/wording';

interface Props {
  label: string;
  choices: readonly SupplyChoice[];
  /** By key. */
  titles: ReadonlyMap<string, string>;
}

/** What to ask for, one cartridge a row: each reference is copied by itself, to be pasted in a shop. */
export function ReferenceList({ label, choices, titles }: Props) {
  const { t } = usePreferences();
  const { state, put } = useClipboard();
  const [copied, setCopied] = useState<string>();

  const noteOf = ({ supply, isSubscribed }: SupplyChoice) => {
    if (isSubscribed) return t('buying.subscribed');
    if (supply.kind === 'drum') return t(supply.state === 'low' || supply.state === 'empty' ? 'buying.soon' : 'buying.drum.note');
    if (supply.percent === null) return isToReplace(supply) ? t('buying.soon') : undefined;
    return t(isToReplace(supply) ? 'buying.left.soon' : 'buying.left', { percent: String(supply.percent) });
  };

  return (
    <>
      <List label={label}>
        {choices.map((choice) => {
          const { key, reference } = choice;
          const name = titles.get(key)!;
          return (
            <Row key={key} title={reference ? <>{t('buying.name', { name })} <b>{reference}</b></> : name} note={noteOf(choice)}>
              {reference && (
                <Button
                  aria-label={t('buying.copy', { reference })}
                  onClick={() => {
                    setCopied(key);
                    void put(reference);
                  }}
                >
                  <Copy size={18} aria-hidden />
                  {t(state === 'done' && copied === key ? 'common.copied' : 'buying.copy.short')}
                </Button>
              )}
            </Row>
          );
        })}
      </List>
      <p className={state === 'failed' ? 'page-note' : 'for-screen-readers'} role="status">
        {state === 'done' ? t('common.copied') : state === 'failed' ? t('common.copyFailed') : ''}
      </p>
    </>
  );
}
