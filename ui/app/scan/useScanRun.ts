import { useEffect, useState } from 'react';
import type { Bridge, ScanRun } from '../../bridge';

/** For each desk, its scan in progress, or its last one until it is put away. */
export function useScanRuns(bridge: Bridge): readonly ScanRun[] {
  const [runs, setRuns] = useState<readonly ScanRun[]>([]);

  useEffect(() => {
    let isTold = false;
    const stop = bridge.on('scan.changed', (activity) => {
      isTold = true;
      setRuns(activity.runs);
    });
    // After a reload, a scan may be under way. What was told since is newer.
    bridge.call('scan.read', {}).then(
      (activity) => {
        if (!isTold) setRuns(activity.runs);
      },
      () => {},
    );
    return () => {
      isTold = true;
      stop();
    };
  }, [bridge]);

  return runs;
}

export const isScanning = ({ stage }: ScanRun) => stage === 'scanning' || stage === 'stopping';
