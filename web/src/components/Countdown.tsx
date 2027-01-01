import { useEffect, useRef, useState, type CSSProperties } from 'react';
import { remaining } from '../lib/countdown';

const SCREEN_READER_ONLY: CSSProperties = {
  position: 'absolute',
  width: 1,
  height: 1,
  overflow: 'hidden',
  clipPath: 'inset(50%)',
  whiteSpace: 'nowrap',
};

export function Countdown({ expiresAt, onExpired }: { expiresAt: string; onExpired: () => void }) {
  const [nowMs, setNowMs] = useState(() => Date.now());
  // The latest callback, so that a new function identity does not restart the timer.
  const onExpiredRef = useRef(onExpired);
  // The deadline already reported; survives the effect running again for the same one.
  const reportedRef = useRef<string | null>(null);

  useEffect(() => {
    onExpiredRef.current = onExpired;
  }, [onExpired]);

  useEffect(() => {
    function tick() {
      const now = Date.now();
      setNowMs(now);
      if (!remaining(expiresAt, now).expired) return;

      window.clearInterval(timer);
      if (reportedRef.current !== expiresAt) {
        reportedRef.current = expiresAt;
        onExpiredRef.current();
      }
    }

    const timer = window.setInterval(tick, 1000);
    tick();
    return () => window.clearInterval(timer);
  }, [expiresAt]);

  const { text, expired } = remaining(expiresAt, nowMs);
  const minutes = Number(text.split(':')[0]);
  // Changes once a minute, so a screen reader is not interrupted every second.
  const announcement = expired ? '' : minutes > 0 ? `Còn hơn ${minutes} phút` : 'Còn dưới 1 phút';

  return (
    <>
      <span>{text}</span>
      <span aria-live="polite" style={SCREEN_READER_ONLY}>
        {announcement}
      </span>
    </>
  );
}
