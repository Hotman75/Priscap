import { CircleCheck, CircleHelp, CircleX, LoaderCircle, type LucideIcon, TriangleAlert, WifiOff } from 'lucide-react';
import type { PrinterHealth } from '../../bridge';
import { blockingCause, situationOf } from './wording';

const icons: Record<ReturnType<typeof situationOf>, LucideIcon> = {
  checking: LoaderCircle,
  ready: CircleCheck,
  busy: LoaderCircle,
  stopped: CircleX,
  refusing: CircleX,
  unreachable: WifiOff,
  unknown: CircleHelp,
};

export function PrinterStatusIcon({ health, size = 20 }: { health: PrinterHealth; size?: number }) {
  const isBlocked = blockingCause(health) !== undefined;
  const situation = situationOf(health);
  const Icon = isBlocked ? TriangleAlert : icons[situation];
  const tones = { ready: 'ok', stopped: 'blocked', refusing: 'blocked' } as const;
  const tone = isBlocked ? 'warning' : situation in tones ? tones[situation as keyof typeof tones] : 'plain';
  return <Icon className={`status-${tone}`} size={size} strokeWidth={1.75} aria-hidden />;
}
