import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useCallback, useRef, useState } from 'react';
import { Link, useParams } from 'react-router';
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

  const statusTone = {
    Pending: styles.statusPending,
    Paid: styles.statusPaid,
    Expired: styles.statusExpired,
    Cancelled: styles.statusCancelled,
  }[booking.status];

  return (
    <div className={styles.page}>
      <Link to="/me/bookings" className={styles.back}>
        ← Vé của tôi
      </Link>
      {/* A failed refetch keeps the last known booking on screen. */}
      {query.isError && <ErrorState error={query.error} onRetry={() => void query.refetch()} />}
      <article className={styles.ticket}>
        <header className={styles.ticketHead}>
          <p className={styles.eyebrow}>Vé xem phim</p>
          <h1 className={styles.title}>{booking.movieTitle}</h1>
          <span className={`${styles.status} ${statusTone}`}>
            <span className="visually-hidden">Trạng thái: </span>
            {bookingStatusLabel(booking.status)}
          </span>
        </header>
        <dl className={styles.details}>
          <div>
            <dt>Phòng</dt>
            <dd>{booking.auditoriumName}</dd>
          </div>
          <div>
            <dt>Giờ chiếu</dt>
            <dd>{formatDateTime(booking.startsAt)}</dd>
          </div>
          <div>
            <dt>Ghế</dt>
            <dd className={styles.seats}>{booking.seats.map((seat) => `${seat.row}${seat.number}`).join(', ')}</dd>
          </div>
          <div>
            <dt>Tổng tiền</dt>
            <dd className={styles.amount}>{formatVnd(booking.totalVnd)}</dd>
          </div>
          {booking.refundStatus && (
            <div>
              <dt>Hoàn tiền</dt>
              <dd>{refundStatusLabel(booking.refundStatus)}</dd>
            </div>
          )}
          {isPending && (
            <div className={styles.timer}>
              <dt>Thời gian giữ ghế</dt>
              <dd>
                <Countdown expiresAt={booking.expiresAt} onExpired={handleExpired} />
              </dd>
            </div>
          )}
        </dl>

        <div className={styles.footer}>
          {holdOver && !expiredErrorShown && (
            <p role="status" className="notice notice-warning">
              Đã hết thời gian giữ ghế
            </p>
          )}
          {pay.isSuccess && booking.status === 'Paid' && (
            <p role="status" className="notice notice-success">
              Thanh toán thành công
            </p>
          )}

          {(payable || pay.isError) && (
            <div className={styles.actions}>
              {payable && (
                <>
                  <label className={styles.simulate}>
                    <input
                      type="checkbox"
                      checked={declined}
                      disabled={busy || holdOver}
                      onChange={(event) => setDeclined(event.target.checked)}
                    />{' '}
                    Mô phỏng thẻ bị từ chối
                  </label>
                  <button type="button" className={styles.pay} disabled={busy || holdOver} onClick={submitPayment}>
                    Thanh toán
                  </button>
                </>
              )}
              {pay.isError && (
                <p role="alert" className="notice notice-error">
                  {errorMessage(pay.error)}
                </p>
              )}
            </div>
          )}

          {(cancellable || cancel.isError) && (
            <div className={styles.actions}>
              {cancellable && (
                <button type="button" className="btn-danger" disabled={busy} onClick={submitCancel}>
                  Hủy vé
                </button>
              )}
              {cancel.isError && (
                <p role="alert" className="notice notice-error">
                  {errorMessage(cancel.error)}
                </p>
              )}
            </div>
          )}
        </div>
      </article>
    </div>
  );
}
