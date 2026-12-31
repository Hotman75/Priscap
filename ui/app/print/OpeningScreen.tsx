import { FileUp, Lock, Smartphone } from 'lucide-react';
import { useState } from 'react';
import { Button } from '../../design-system/components/Button';
import { EmptyState } from '../../design-system/components/EmptyState';
import { Message } from '../../design-system/components/Message';
import { TextField } from '../../design-system/components/TextField';
import type { Translate } from '../../locales/translate';
import type { LockedDocument, OpenDocument } from './useDocument';

/** Before a document is open. */
export function OpeningScreen({ file, onPhone, t }: { file: OpenDocument; onPhone(): void; t: Translate }) {
  const { opening, locked } = file;
  const failure = opening.failure && <Message text={t(opening.failure.code, opening.failure.parameters)} />;

  const skipped = file.skipped.length > 0 && <Message text={t('print.skipped', { names: file.skipped.join(', ') })} />;

  return (
    <div className="print-drop">
      {locked ? (
        <EmptyState icon={Lock} title={t('print.locked.title')} text={t('print.locked.text', { name: locked.name })}>
          <PasswordForm key={locked.id} file={file} locked={locked} t={t} />
          {failure}
          {skipped}
        </EmptyState>
      ) : (
        <EmptyState icon={FileUp} title={t('print.empty.title')} text={t('print.empty.text')}>
          <div className="print-ways">
            <Button kind="main" disabled={opening.isRunning} onClick={file.choose}>
              {t(opening.isRunning ? 'print.opening' : 'print.choose')}
            </Button>
            <Button disabled={opening.isRunning} onClick={onPhone}>
              <Smartphone size={18} aria-hidden />
              {t('printer.phone')}
            </Button>
          </div>
          {failure}
          {skipped}
        </EmptyState>
      )}
    </div>
  );
}

function PasswordForm({ file, locked, t }: { file: OpenDocument; locked: LockedDocument; t: Translate }) {
  const [password, setPassword] = useState('');
  return (
    <>
      <TextField label={t('print.password')} isPassword value={password} onChange={setPassword} onSubmit={() => password && file.unlock(password)}>
        <Button kind="main" type="submit" disabled={!password || file.opening.isRunning}>
          {t('print.unlock')}
        </Button>
      </TextField>
      <Button kind="quiet" onClick={file.close}>
        {t(locked.isOneOfMany ? 'print.skipFile' : 'print.changeFile')}
      </Button>
    </>
  );
}
