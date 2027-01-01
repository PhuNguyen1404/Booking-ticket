import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useCallback, useRef, useState } from 'react';
import { useParams } from 'react-router';
import { ApiError, apiFetch, isNotFound } from '../api/client';
import type { BookingDto } from '../api/types';
import { Countdown } from '../components/Countdown';
import { ErrorState, Loading, NotFoundState } from '../components/QueryState';
import { errorMessage } from '../lib/errorMessages';
import { bookingStatusLabel, formatDateTime, formatVnd, refundStatusLabel } from '../lib/format';
import { isGuid } from '../lib/routeParams';
import styles from './BookingPage.module.css';

export function BookingPage() {
  const { bookingId } = useParams();
  // Booking ids are Guids; anything else (e.g. /bookings/mine) would hit another endpoint and get another shape.
  if (!isGuid(bookingId)) return <NotFoundState />;
  // Keyed so that nothing typed or answered for one booking shows up on another.
  return <BookingView key={bookingId} bookingId={bookingId} />;
}

function BookingView({ bookingId }: { bookingId: string }) {
  const queryClient = useQueryClient();
  const path = `/api/bookings/${encodeURIComponent(bookingId)}`;
  const query = useQuery({
    queryKey: ['booking', bookingId],
    queryFn: ({ signal }) => apiFetch<BookingDto>(path, { signal }),
  });
  const [declined, setDeclined] = useState(false);
  // The deadline the countdown has run out for.
  const [elapsedDeadline, setElapsedDeadline] = useState<string | null>(null);

  // Runs after every mutation, failed ones included: the server may have changed the booking anyway.
  function refresh(dto: BookingDto | undefined) {
    if (dto) queryClient.setQueryData(['booking', bookingId], dto);
    const showtimeId = dto?.showtimeId ?? query.data?.showtimeId;
    return Promise.all([
      queryClient.invalidateQueries({ queryKey: ['booking', bookingId] }),
      queryClient.invalidateQueries({ queryKey: ['my-bookings'] }),
      queryClient.invalidateQueries({ queryKey: ['seats', showtimeId] }),
    ]);
  }

  const actionInFlight = useRef(false);
  const pay = useMutation({
    mutationFn: (simulateOutcome: 'Success' | 'Declined') =>
      apiFetch<BookingDto>(`${path}/pay`, { method: 'POST', body: { simulateOutcome } }),
    onSettled: refresh,
  });
  const cancel = useMutation({
    mutationFn: () => apiFetch<BookingDto>(`${path}/cancel`, { method: 'POST' }),
    onSettled: refresh,
  });

  const expiresAt = query.data?.expiresAt;
  const handleExpired = useCallback(() => {
    setElapsedDeadline(expiresAt ?? null);
    void queryClient.invalidateQueries({ queryKey: ['booking', bookingId] });
  }, [queryClient, bookingId, expiresAt]);

  // Someone else's booking answers 404 too; asking again would not change that.
  if (isNotFound(query.error)) return <NotFoundState />;
  const booking = query.data;
  if (!booking) {
    if (query.isError) return <ErrorState error={query.error} onRetry={() => void query.refetch()} />;
    return <Loading />;
  }

  const busy = pay.isPending || cancel.isPending;
  const isPending = booking.status === 'Pending';
  const holdOver = booking.status === 'Expired' || (isPending && elapsedDeadline === booking.expiresAt);
  const payable = isPending || booking.status === 'Expired';
  const cancellable = isPending || booking.status === 'Paid';
  // The BOOKING_EXPIRED alert already says the same sentence.
  const expiredErrorShown = pay.error instanceof ApiError && pay.error.code === 'BOOKING_EXPIRED';

  // busy only updates after a re-render, so a fast double click would charge twice without this.
  function startAction(): boolean {
    if (actionInFlight.current) return false;
    actionInFlight.current = true;
    return true;
  }
  const actionDone = { onSettled: () => void (actionInFlight.current = false) };

  function submitPayment() {
    if (!startAction()) return;
    cancel.reset();
    pay.mutate(declined ? 'Declined' : 'Success', actionDone);
  }

  function submitCancel() {
    if (actionInFlight.current || !window.confirm('Bạn chắc chắn muốn hủy vé này?')) return;
    if (!startAction()) return;
    pay.reset();
    cancel.mutate(undefined, actionDone);
  }

  return (
    <div className={styles.page}>
      <h1>{booking.movieTitle}</h1>
      {/* A failed refetch keeps the last known booking on screen. */}
      {query.isError && <ErrorState error={query.error} onRetry={() => void query.refetch()} />}
      <dl className={styles.details}>
        <dt>Phòng</dt>
        <dd>{booking.auditoriumName}</dd>
        <dt>Giờ chiếu</dt>
        <dd>{formatDateTime(booking.startsAt)}</dd>
        <dt>Ghế</dt>
        <dd>{booking.seats.map((seat) => `${seat.row}${seat.number}`).join(', ')}</dd>
        <dt>Tổng tiền</dt>
        <dd>{formatVnd(booking.totalVnd)}</dd>
        <dt>Trạng thái</dt>
        <dd>{bookingStatusLabel(booking.status)}</dd>
        {booking.refundStatus && (
          <>
            <dt>Hoàn tiền</dt>
            <dd>{refundStatusLabel(booking.refundStatus)}</dd>
          </>
        )}
        {isPending && (
          <>
            <dt>Thời gian giữ ghế</dt>
            <dd>
              <Countdown expiresAt={booking.expiresAt} onExpired={handleExpired} />
            </dd>
          </>
        )}
      </dl>

      {holdOver && !expiredErrorShown && (
        <p role="status" className={styles.error}>
          Đã hết thời gian giữ ghế
        </p>
      )}
      {pay.isSuccess && booking.status === 'Paid' && (
        <p role="status" className={styles.message}>
          Thanh toán thành công
        </p>
      )}

      {(payable || pay.isError) && (
        <div className={styles.actions}>
          {payable && (
            <>
              <label>
                <input
                  type="checkbox"
                  checked={declined}
                  disabled={busy || holdOver}
                  onChange={(event) => setDeclined(event.target.checked)}
                />{' '}
                Mô phỏng thẻ bị từ chối
              </label>
              <button type="button" disabled={busy || holdOver} onClick={submitPayment}>
                Thanh toán
              </button>
            </>
          )}
          {pay.isError && (
            <p role="alert" className={styles.error}>
              {errorMessage(pay.error)}
            </p>
          )}
        </div>
      )}

      {(cancellable || cancel.isError) && (
        <div className={styles.actions}>
          {cancellable && (
            <button type="button" disabled={busy} onClick={submitCancel}>
              Hủy vé
            </button>
          )}
          {cancel.isError && (
            <p role="alert" className={styles.error}>
              {errorMessage(cancel.error)}
            </p>
          )}
        </div>
      )}
    </div>
  );
}
