import { describe, expect, it } from 'vitest';
import type { SeatDto, SeatStatus } from '../api/types';
import { keepAvailable, toggle, total } from './seatSelection';

function seat(seatId: number, status: SeatStatus = 'Available', priceVnd = 90_000): SeatDto {
  return { seatId, row: 'A', number: seatId, type: 'Standard', priceVnd, status };
}

const EIGHT = [1, 2, 3, 4, 5, 6, 7, 8];

describe('toggle', () => {
  it('selects an available seat', () => {
    expect(toggle([1], seat(2))).toEqual({ selection: [1, 2], error: null });
  });

  it('allows the eighth seat', () => {
    expect(toggle(EIGHT.slice(0, 7), seat(8))).toEqual({ selection: EIGHT, error: null });
  });

  it('refuses the ninth seat with a message', () => {
    expect(toggle(EIGHT, seat(9))).toEqual({ selection: EIGHT, error: 'Tối đa 8 ghế mỗi lần đặt' });
  });

  it('deselects a seat even when the limit is reached', () => {
    expect(toggle(EIGHT, seat(8))).toEqual({ selection: EIGHT.slice(0, 7), error: null });
  });

  it.each<SeatStatus>(['Held', 'Booked'])('does not select a %s seat', (status) => {
    expect(toggle([1], seat(2, status))).toEqual({ selection: [1], error: null });
  });
});

describe('total', () => {
  const seats = [seat(1, 'Available', 90_000), seat(2, 'Available', 110_000), seat(3, 'Available', 90_000)];

  it('sums the prices of the selected seats only', () => {
    expect(total([1, 2], seats)).toBe(200_000);
  });

  it('goes down when a seat is deselected', () => {
    const { selection } = toggle([1, 2], seats[1]);

    expect(total(selection, seats)).toBe(90_000);
  });

  it('is zero with nothing selected', () => {
    expect(total([], seats)).toBe(0);
  });
});

describe('keepAvailable', () => {
  it('drops chosen seats that are no longer available or no longer on the map', () => {
    const seats = [seat(1), seat(2, 'Held'), seat(3, 'Booked'), seat(4)];

    expect(keepAvailable([1, 2, 3, 5], seats)).toEqual([1]);
  });

  it('keeps the selection when every chosen seat is still available', () => {
    expect(keepAvailable([1, 4], [seat(1), seat(4)])).toEqual([1, 4]);
  });
});
