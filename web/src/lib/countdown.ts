export interface Remaining {
  text: string;
  expired: boolean;
}

// Time left until expiresAtIso as mm:ss, rounded down to the whole second.
export function remaining(expiresAtIso: string, nowMs: number): Remaining {
  const msLeft = Date.parse(expiresAtIso) - nowMs;
  // Written this way so that an unreadable date (NaN) counts as expired instead of printing "NaN:NaN".
  if (!(msLeft > 0)) return { text: '00:00', expired: true };

  const totalSeconds = Math.floor(msLeft / 1000);
  const minutes = String(Math.floor(totalSeconds / 60)).padStart(2, '0');
  const seconds = String(totalSeconds % 60).padStart(2, '0');
  return { text: `${minutes}:${seconds}`, expired: false };
}
