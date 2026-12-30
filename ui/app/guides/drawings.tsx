import type { ReactNode } from 'react';

/** The moves, on a printer of no brand seen from the front. One thing moves in each drawing: the lighter one, shown by the arrow. */
function Drawing({ children }: { children: ReactNode }) {
  return (
    <svg viewBox="0 0 240 170" aria-hidden>
      {children}
    </svg>
  );
}

function Arrow({ path }: { path: string }) {
  return (
    <g fill="none" strokeLinecap="round" strokeLinejoin="round">
      <path d={path} stroke="var(--drawing-dark)" strokeWidth="13" />
      <path d={path} stroke="var(--drawing-arrow)" strokeWidth="7" />
    </g>
  );
}

const up = (x: number, y: number, length = 30) => `M${x} ${y}v-${length}m-11 11 11-11 11 11`;
const down = (x: number, y: number, length = 30) => `M${x} ${y}v${length}m-11-11 11 11 11-11`;

const Paper = ({ path }: { path: string }) => (
  <path d={path} fill="var(--drawing-paper)" stroke="var(--drawing-outline)" strokeWidth="1.5" strokeLinejoin="round" />
);

const Body = () => (
  <>
    <ellipse cx="120" cy="158" rx="96" ry="6" fill="var(--drawing-shadow)" />
    <rect x="36" y="66" width="168" height="88" rx="8" fill="var(--drawing-body)" />
    <path d="M58 92h124v14H58z" fill="var(--drawing-slot)" />
    <circle cx="188" cy="79" r="3" fill="var(--drawing-warning)" />
  </>
);

const ClosedCover = () => <rect x="32" y="48" width="176" height="24" rx="7" fill="var(--drawing-top)" />;

const OpenCover = () => (
  <>
    <path d="M42 64 54 12q1-4 5-4h122q4 0 5 4l12 52z" fill="var(--drawing-moving)" />
    <path d="M58 56l8-36h108l8 36z" fill="var(--drawing-top)" />
    <path d="M42 62h156v12H42z" fill="var(--drawing-slot)" />
  </>
);

const ClosingCover = () => (
  <>
    <path d="M42 64 49 42q1-4 5-4h132q4 0 5 4l7 22z" fill="var(--drawing-moving)" />
    <path d="M42 62h156v12H42z" fill="var(--drawing-slot)" />
  </>
);

const TrayIn = () => (
  <>
    <path d="M50 122h140v24H50z" fill="var(--drawing-dark)" />
    <rect x="100" y="130" width="40" height="7" rx="3.5" fill="var(--drawing-slot)" />
  </>
);

const TrayOut = ({ children }: { children: ReactNode }) => (
  <>
    <path d="M50 116h140v14H50z" fill="var(--drawing-slot)" />
    <path d="M52 122h136l14 34H38z" fill="var(--drawing-moving)" />
    {children}
    <path d="M38 156h164v5H38z" fill="var(--drawing-dark)" />
  </>
);

const Feeder = ({ cover, children }: { cover: string; children?: ReactNode }) => (
  <>
    <rect x="32" y="56" width="176" height="16" rx="6" fill="var(--drawing-top)" />
    <path d="M112 54 204 34v14l-88 10z" fill="var(--drawing-dark)" />
    {children}
    <path d="M46 56h62v8H46z" fill="var(--drawing-slot)" />
    <path d={cover} fill="var(--drawing-moving)" />
  </>
);
const openFeederCover = 'M44 58 30 14q-1-4 3-4h12q3 0 4 3l14 45z';
const closingFeederCover = 'M44 60 66 22q2-4 6-2l10 6q3 2 1 5L62 62z';

export const PullTray = () => (
  <Drawing>
    <Body />
    <ClosedCover />
    <TrayOut>
      <path d="M66 124h108l9 22H57z" fill="var(--drawing-dark)" />
    </TrayOut>
    <Arrow path={down(120, 100)} />
  </Drawing>
);

/** The stack seen from above, between its two guides. */
export const StraightenStack = () => (
  <Drawing>
    <path d="M30 30h180l8 118H22z" fill="var(--drawing-top)" />
    <path d="M22 148h196v8H22z" fill="var(--drawing-dark)" />
    <path d="M69 120h102v18H69z" fill="var(--drawing-text)" stroke="var(--drawing-outline)" strokeWidth="1.5" />
    <path d="M69 126h102M69 132h102" stroke="var(--drawing-outline)" strokeWidth="1" />
    <Paper path="M74 22h92l5 98H69z" />
    <path d="M52 58h12v84H52zM176 58h12v84h-12z" fill="var(--drawing-moving)" />
    <Arrow path="M12 98h34m-11-11 11 11-11 11" />
    <Arrow path="M228 98h-34m11-11-11 11 11 11" />
  </Drawing>
);

export const PushTray = () => (
  <Drawing>
    <Body />
    <ClosedCover />
    <TrayOut>
      <Paper path="M66 124h108l9 22H57z" />
      <path d="M57 146h126v5H57z" fill="var(--drawing-text)" />
    </TrayOut>
    <Arrow path={up(120, 138)} />
  </Drawing>
);

export const OpenTheCover = () => (
  <Drawing>
    <Body />
    <OpenCover />
    <TrayIn />
    <Arrow path={up(120, 54)} />
  </Drawing>
);

export const PullSheet = () => (
  <Drawing>
    <Body />
    <OpenCover />
    <Paper path="M78 70q3-18-2-38l12 4 14-6 14 6 16-6 14 6 16-4q-5 22-2 38z" />
    <path d="M92 66q2-14-1-24M146 66q-3-12 1-24" stroke="var(--drawing-text)" strokeWidth="2.5" fill="none" />
    <TrayIn />
    <Arrow path={up(119, 60, 36)} />
  </Drawing>
);

export const CloseTheCover = () => (
  <Drawing>
    <Body />
    <ClosingCover />
    <TrayIn />
    <Arrow path={down(120, 10, 32)} />
  </Drawing>
);

export const OpenFeeder = () => (
  <Drawing>
    <Body />
    <TrayIn />
    <Feeder cover={openFeederCover} />
    <Arrow path="M92 52Q88 24 66 18m16-6-16 6 8 14" />
  </Drawing>
);

export const EmptyFeeder = () => (
  <Drawing>
    <Body />
    <TrayIn />
    <Feeder cover={openFeederCover}>
      <Paper path="M62 60 74 44q26 4 50-2l72-16 6 8-74 18q-28 8-52 4z" />
    </Feeder>
    <Arrow path="M128 46l42-10m-13-7 13 7-8 13" />
  </Drawing>
);

export const CloseFeeder = () => (
  <Drawing>
    <Body />
    <TrayIn />
    <Feeder cover={closingFeederCover} />
    <Arrow path="M88 12Q108 20 110 44m-11-10 11 10 9-12" />
  </Drawing>
);
