import { useEffect, useState } from 'react';

/** The phone sends its files one after the other. */
const pause = 1000;

/** Whether files are on their way, the short pause between two of them included. */
export function useArrival(arriving: number): boolean {
  const [isUnderWay, setUnderWay] = useState(arriving > 0);
  if (arriving > 0 && !isUnderWay) setUnderWay(true);
  useEffect(() => {
    if (arriving > 0 || !isUnderWay) return;
    const end = setTimeout(() => setUnderWay(false), pause);
    return () => clearTimeout(end);
  }, [arriving, isUnderWay]);
  return isUnderWay;
}
