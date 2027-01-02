import type { MakerSite } from '../../bridge';
import { List, Row } from '../../design-system/components/List';
import { Message } from '../../design-system/components/Message';
import { PageGroup } from '../../design-system/components/Page';
import { useClipboard } from '../clipboard/useClipboard';
import { usePreferences } from '../preferences/preferences';
import { usePrinters } from '../printers/printers';
import { useAction } from '../printers/useAction';

/** The last resort: the maker knows what goes in its printers. The address says nothing of this one, so the model is ready to be pasted. */
export function MakerSiteLink({ printerId, site }: { printerId: string; site: MakerSite }) {
  const { t } = usePreferences();
  const { bridge } = usePrinters();
  const { isRunning, failure, run } = useAction();
  const { state, put } = useClipboard();

  const open = () =>
    void run(async () => {
      await put(site.model);
      await bridge.call('printers.openMakerSite', { id: printerId });
    });

  return (
    <PageGroup title={t('buying.site')}>
      <List label={t('buying.site')}>
        <Row title={t('buying.site.open', { maker: site.maker })} note={t('buying.site.note', { model: site.model })} isDisabled={isRunning} onPress={open} />
      </List>
      {failure && <Message text={t(failure.code, failure.parameters)} />}
      <p className={state === 'failed' ? 'page-note' : 'for-screen-readers'} role="status">
        {state === 'done' ? t('common.copied') : state === 'failed' ? t('buying.site.uncopied') : ''}
      </p>
    </PageGroup>
  );
}
