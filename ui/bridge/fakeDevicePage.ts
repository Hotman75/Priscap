import type { DevicePageState } from './contract.generated';
import type { Handlers } from './fakeCore';

type DevicePageHandlers = Pick<Handlers, Extract<keyof Handlers, `devicePage.${string}`>>;

const address = 'http://printer.example/';

/** Chosen in the address of the page: `?page=unverified`. */
const scenarios: Readonly<Record<string, Partial<DevicePageState>>> = {
  opening: { phase: 'opening', address: null },
  unverified: { phase: 'unverified', address: 'https://printer.example/', certificate: 'a1' },
  newCertificate: { phase: 'unverified', address: 'https://printer.example/', certificate: 'a1', hasNewCertificate: true },
  noAnswer: { phase: 'noAnswer', address: null },
  stopped: { phase: 'stopped' },
  link: { refused: 'link' },
  download: { refused: 'download' },
};

/** A printer whose page opens, or not. The page itself is never there: a window of the system shows it. */
export function fakeDevicePage(scenario: string | null, send: (event: 'devicePage.changed', state: DevicePageState) => void): DevicePageHandlers {
  const shown = (visit: string): DevicePageState => ({ visit, phase: 'shown', address, certificate: null, hasNewCertificate: false, refused: null });
  let opened = 0;
  return {
    'devicePage.open': ({ visit }) => {
      opened += 1;
      // The screens are mounted twice while they are being written.
      const isRetry = opened > 2;
      return isRetry ? shown(visit) : { ...shown(visit), ...scenarios[scenario ?? ''] };
    },
    'devicePage.place': ({ isCovered }) => {
      // Stands for the window of the system, which the tests cannot see here.
      document.documentElement.dataset.devicePage = isCovered ? 'covered' : 'open';
      return {};
    },
    'devicePage.trust': ({ visit, certificate }) => {
      if (certificate === 'a1') send('devicePage.changed', shown(visit));
      return {};
    },
    'devicePage.close': () => ({}),
  };
}
