import type { SeatDto, SeatStatus, SeatType } from '../api/types';
import { formatVnd } from '../lib/format';
import styles from './SeatGrid.module.css';

const STATUS_LABELS: Record<SeatStatus, string> = { Available: 'còn trống', Held: 'đang giữ', Booked: 'đã bán' };
const TYPE_LABELS: Record<SeatType, string> = { Standard: 'Thường', Vip: 'Vip' };
const STATUS_SYMBOLS: Record<SeatStatus, string> = { Available: '□', Held: '◐', Booked: '✕' };
const SELECTED_SYMBOL = '■';

function groupByRow(seats: SeatDto[]): [string, SeatDto[]][] {
  const rows = new Map<string, SeatDto[]>();
  for (const seat of seats) {
    const row = rows.get(seat.row);
    if (row) row.push(seat);
    else rows.set(seat.row, [seat]);
  }

  return [...rows]
    .sort(([a], [b]) => a.localeCompare(b))
    .map(([row, rowSeats]) => [row, rowSeats.sort((a, b) => a.number - b.number)]);
}

interface SeatGridProps {
  seats: SeatDto[];
  selected: number[];
  onToggle: (seat: SeatDto) => void;
}

export function SeatGrid({ seats, selected, onToggle }: SeatGridProps) {
  return (
    <div>
      <ul className={styles.legend} aria-label="Chú thích">
        <li>{STATUS_SYMBOLS.Available} Còn trống</li>
        <li>{SELECTED_SYMBOL} Đang chọn</li>
        <li>{STATUS_SYMBOLS.Held} Đang giữ</li>
        <li>{STATUS_SYMBOLS.Booked} Đã bán</li>
        <li>
          <span className={`${styles.swatch} ${styles.vip}`}>VIP</span> Ghế VIP (viền màu)
        </li>
      </ul>
      <div className={styles.grid}>
        {groupByRow(seats).map(([row, rowSeats]) => (
          <div key={row} className={styles.row} role="group" aria-label={`Hàng ${row}`}>
            <span className={styles.rowName} aria-hidden="true">
              {row}
            </span>
            {rowSeats.map((seat) => {
              const isSelected = selected.includes(seat.seatId);
              const label = `Ghế ${seat.row}${seat.number}, ${TYPE_LABELS[seat.type]}, ${formatVnd(seat.priceVnd)}, ${STATUS_LABELS[seat.status]}`;
              const className = [styles.seat, seat.type === 'Vip' && styles.vip, isSelected && styles.selected]
                .filter(Boolean)
                .join(' ');

              return (
                <button
                  key={seat.seatId}
                  type="button"
                  className={className}
                  aria-label={label}
                  aria-pressed={isSelected}
                  title={label}
                  disabled={seat.status !== 'Available'}
                  onClick={() => onToggle(seat)}
                >
                  <span aria-hidden="true">{isSelected ? SELECTED_SYMBOL : STATUS_SYMBOLS[seat.status]}</span>
                  <span aria-hidden="true">{seat.number}</span>
                </button>
              );
            })}
          </div>
        ))}
      </div>
    </div>
  );
}
