import { StrictMode } from 'react';
import { createRoot } from 'react-dom/client';
import { connect } from '../bridge';
import '../design-system/tokens.css';
import '../design-system/base.css';
import { App } from './App';
import { FailureBoundary } from './failure/FailureBoundary';
import { FailureScreen } from './failure/FailureScreen';
import { type Report, reportTo } from './failure/report';
import { PreferencesProvider } from './preferences/PreferencesProvider';

let report: Report = console.error;
const root = createRoot(document.getElementById('root')!, {
  onCaughtError: (error) => report(error),
  onUncaughtError: (error) => report(error),
});

try {
  const bridge = await connect();
  report = reportTo(bridge);
  // The settings are read first, so that the first render already has the right theme and language.
  const [info, settings] = await Promise.all([bridge.call('app.info', {}), bridge.call('settings.read', {})]);
  document.title = info.name;
  root.render(
    <StrictMode>
      <FailureBoundary>
        <PreferencesProvider bridge={bridge} initial={settings}>
          <App info={info} />
        </PreferencesProvider>
      </FailureBoundary>
    </StrictMode>,
  );
} catch (error) {
  report(error);
  root.render(<FailureScreen />);
}
