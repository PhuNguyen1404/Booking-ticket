import type { SeatDto } from '../api/types';

export type Selection = number[];

export function toggle(selection: Selection, seat: SeatDto, max = 8): { selection: Selection; error: string | null } {
  // A held or sold seat has a disabled button; this only guards against other callers.
  if (seat.status !== 'Available') return { selection, error: null };

  if (selection.includes(seat.seatId)) {
    return { selection: selection.filter((id) => id !== seat.seatId), error: null };
  }

  if (selection.length >= max) {
    return { selection, error: `Tối đa ${max} ghế mỗi lần đặt` };
  }

  return { selection: [...selection, seat.seatId], error: null };
}

export function total(selection: Selection, seats: SeatDto[]): number {
  return seats.reduce((sum, seat) => (selection.includes(seat.seatId) ? sum + seat.priceVnd : sum), 0);
}

// Drops chosen seats that a newer seat map no longer shows as available: once taken they leave the
// selection for good, so a seat freed again later does not come back as chosen by itself.
export function keepAvailable(selection: Selection, seats: SeatDto[]): Selection {
  return selection.filter((id) => seats.some((seat) => seat.seatId === id && seat.status === 'Available'));
}
