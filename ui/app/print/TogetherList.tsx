import { FilePlus } from 'lucide-react';
import { Button } from '../../design-system/components/Button';
import { List, Row } from '../../design-system/components/List';
import { Message } from '../../design-system/components/Message';
import type { Translate } from '../../locales/translate';
import { mostTogether, type OpenDocument } from './useDocument';
import { counted } from './wording';

/** @param isInkSpared The printer has ink, unlike toner, and gets everything as one job. */
export function TogetherList({ file, isInkSpared, t }: { file: OpenDocument; isInkSpared: boolean; t: Translate }) {
  const { parts, opening } = file;
  return (
    <>
      <List label={t('print.together', { count: String(parts.length) })}>
        {parts.map(({ id, name, pageCount }) => (
          <Row key={id} title={name} note={counted('print.pageCount', pageCount, t)}>
            <Button kind="quiet" aria-label={t('print.together.remove', { name })} disabled={opening.isRunning} onClick={() => file.remove(id)}>
              {t('print.together.removeShort')}
            </Button>
          </Row>
        ))}
      </List>
      {parts.length < mostTogether && (
        <Button disabled={opening.isRunning} onClick={file.add}>
          <FilePlus size={18} aria-hidden />
          {t('print.add')}
        </Button>
      )}
      {isInkSpared && <Message tone="info" title={t('print.together.oneStart', { count: String(parts.length) })} text={t('print.together.why')} />}
    </>
  );
}
