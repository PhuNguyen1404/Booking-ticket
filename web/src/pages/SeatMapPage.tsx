import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useRef, useState } from 'react';
import { Link, useNavigate, useParams } from 'react-router';
import { ApiError, apiFetch, isNotFound } from '../api/client';
import type { BookingDto, SeatDto, SeatMapDto } from '../api/types';
import { useAuth } from '../auth/AuthContext';
import { ErrorState, Loading } from '../components/QueryState';
import { SeatGrid } from '../components/SeatGrid';
import { errorMessage, messageForCode } from '../lib/errorMessages';
import { formatDateTime, formatVnd } from '../lib/format';
import { parseId } from '../lib/routeParams';
import { keepAvailable, toggle, total, type Selection } from '../lib/seatSelection';
import { NotFoundPage } from './NotFoundPage';
import styles from './SeatMapPage.module.css';

const SEAT_MAP_REFRESH_MS = 15_000;

export function SeatMapPage() {
  const showtimeId = parseId(useParams().showtimeId);
  if (showtimeId === null) return <NotFoundPage />;
  // The key drops the selection and errors when the route moves to another showtime.
  return <SeatMap key={showtimeId} showtimeId={showtimeId} />;
}

function unavailableSeatIds(error: ApiError): number[] {
  const ids = error.extensions.unavailableSeatIds;
  return Array.isArray(ids) ? ids.filter((id): id is number => typeof id === 'number') : [];
}

function SeatMap({ showtimeId }: { showtimeId: number }) {
  const { status } = useAuth();
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const [selected, setSelected] = useState<Selection>([]);
  const [limitError, setLimitError] = useState<string | null>(null);
  // A chosen seat that a refresh shows as taken is dropped; the user has to be told, or they hold fewer seats than chosen.
  const [seatsTaken, setSeatsTaken] = useState(false);
  // isPending only updates after a re-render, so a fast double click would send the hold twice.
  const holdInFlight = useRef(false);

  const seatMap = useQuery({
    queryKey: ['seats', showtimeId],
    queryFn: ({ signal }) => apiFetch<SeatMapDto>(`/api/showtimes/${showtimeId}/seats`, { signal }),
    // Polling a showtime that does not exist would only repeat the 404.
    refetchInterval: (query) => (isNotFound(query.state.error) ? false : SEAT_MAP_REFRESH_MS),
  });

  const hold = useMutation({
    mutationFn: (seatIds: number[]) =>
      apiFetch<BookingDto>('/api/bookings', { method: 'POST', body: { showtimeId, seatIds } }),
    // Success or failure, the seats on screen may no longer be true.
    onSettled: () => queryClient.invalidateQueries({ queryKey: ['seats', showtimeId] }),
  });

  // Each new seat map (poll, invalidation, retry) removes the chosen seats it shows as taken.
  const latestSeats = seatMap.data?.seats;
  const [checkedSeats, setCheckedSeats] = useState(latestSeats);
  if (latestSeats !== checkedSeats) {
    setCheckedSeats(latestSeats);
    if (latestSeats) {
      const kept = keepAvailable(selected, latestSeats);
      if (kept.length !== selected.length) {
        setSelected(kept);
        setSeatsTaken(true);
      }
    }
  }

  if (seatMap.isPending) return <Loading />;
  if (!seatMap.data) return <ErrorState error={seatMap.error} onRetry={() => void seatMap.refetch()} />;

  const { movieTitle, auditoriumName, startsAt, seats } = seatMap.data;

  const loginPath = `/login?returnTo=${encodeURIComponent(`/showtimes/${showtimeId}`)}`;

  function toggleSeat(seat: SeatDto) {
    const result = toggle(selected, seat);
    setSelected(result.selection);
    setLimitError(result.error);
    setSeatsTaken(false);
    // Resetting a request in flight would unlock the button.
    if (hold.isError) hold.reset();
  }

  function holdSeats() {
    if (status === 'anonymous') {
      navigate(loginPath);
      return;
    }

    if (holdInFlight.current) return;
    holdInFlight.current = true;

    setLimitError(null);
    setSeatsTaken(false);
    // Passed to mutate, not to useMutation, so a user who already left the page is not pulled back.
    hold.mutate(selected, {
      onSettled: () => {
        holdInFlight.current = false;
      },
      onSuccess: (booking) => navigate(`/bookings/${booking.id}`),
      onError: (error) => {
        if (!(error instanceof ApiError)) return;

        if (error.status === 401) {
          navigate(loginPath);
        } else if (error.code === 'SEAT_UNAVAILABLE') {
          const taken = unavailableSeatIds(error);
          setSelected((current) => current.filter((id) => !taken.includes(id)));
        }
      },
    });
  }

  return (
    <>
      <Link to="/" className={styles.back}>
        ← Tất cả phim
      </Link>
      <header className={styles.heading}>
        <h1 className={styles.title}>{movieTitle}</h1>
        <p className={styles.info}>
          <span className="badge">{auditoriumName}</span>
          <span>{formatDateTime(startsAt)}</span>
        </p>
      </header>
      <div className={styles.layout}>
        <section className={`card ${styles.map}`} aria-label="Sơ đồ ghế">
          {seats.length === 0 ? (
            <p>Suất chiếu chưa có ghế</p>
          ) : (
            <SeatGrid seats={seats} selected={selected} onToggle={toggleSeat} />
          )}
        </section>
        <aside className={`card ${styles.summary}`} aria-label="Ghế đã chọn">
          <h2 className={styles.summaryTitle}>Ghế đã chọn</h2>
          <p className={styles.chosen}>
            {selected.length === 0
              ? 'Chưa chọn ghế nào'
              : seats
                  .filter((seat) => selected.includes(seat.seatId))
                  .map((seat) => `${seat.row}${seat.number}`)
                  .join(', ')}
          </p>
          <p aria-live="polite" className={styles.total}>
            Đã chọn {selected.length} ghế · Tổng {formatVnd(total(selected, seats))}
          </p>
          {limitError && (
            <p role="alert" className="notice notice-warning">
              {limitError}
            </p>
          )}
          {hold.isError && (
            <p role="alert" className="notice notice-error">
              {errorMessage(hold.error)}
            </p>
          )}
          {seatsTaken && !hold.isError && (
            <p role="alert" className="notice notice-warning">
              {messageForCode('SEAT_UNAVAILABLE')}
            </p>
          )}
          <button
            type="button"
            className={styles.hold}
            disabled={selected.length === 0 || hold.isPending}
            onClick={holdSeats}
          >
            Giữ ghế
          </button>
          <p className={styles.hint}>Ghế được giữ 10 phút để bạn thanh toán.</p>
        </aside>
      </div>
    </>
  );
}
