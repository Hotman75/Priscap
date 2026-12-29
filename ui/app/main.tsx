import { StrictMode } from 'react';
import { createRoot } from 'react-dom/client';
import { connect } from '../bridge';
import '../design-system/tokens.css';
import '../design-system/base.css';
import '../design-system/components/scroll-hint.css';
import { App } from './App';
import { FailureBoundary } from './failure/FailureBoundary';
import { FailureScreen } from './failure/FailureScreen';
import { type Report, reportTo } from './failure/report';
import { PreferencesProvider } from './preferences/PreferencesProvider';
import { PrintersProvider } from './printers/PrintersProvider';

let report: Report = console.error;
const root = createRoot(document.getElementById('root')!, {
  onCaughtError: (error) => report(error),
  onUncaughtError: (error) => report(error),
});

try {
  const bridge = await connect();
  report = reportTo(bridge);
  // Read first, so that the first render already has the right theme, language and printers.
  const [info, settings, printers] = await Promise.all([
    bridge.call('app.info', {}),
    bridge.call('settings.read', {}),
    bridge.call('printers.read', {}),
  ]);
  document.title = info.name;
  root.render(
    <StrictMode>
      <FailureBoundary>
        <PreferencesProvider bridge={bridge} initial={settings}>
          <PrintersProvider bridge={bridge} initial={printers}>
            <App info={info} />
          </PrintersProvider>
        </PreferencesProvider>
      </FailureBoundary>
    </StrictMode>,
  );
} catch (error) {
  report(error);
  root.render(<FailureScreen />);
}
