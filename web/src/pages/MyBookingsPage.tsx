import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { Link, useSearchParams } from 'react-router';
import { apiFetch } from '../api/client';
import type { BookingStatus, BookingSummaryDto, Paged } from '../api/types';
import { ErrorState, Loading } from '../components/QueryState';
import { bookingStatusLabel, formatDateTime, formatVnd } from '../lib/format';
import { parsePage } from '../lib/paging';
import styles from './MyBookingsPage.module.css';

const STATUS_TONES: Record<BookingStatus, string> = {
  Pending: styles.statusPending,
  Paid: styles.statusPaid,
  Expired: styles.statusExpired,
  Cancelled: styles.statusCancelled,
};

const PAGE_SIZE = 10;

export function MyBookingsPage() {
  const [searchParams] = useSearchParams();
  const page = parsePage(searchParams.get('page'));
  const query = useQuery({
    queryKey: ['my-bookings', page],
    queryFn: ({ signal }) =>
      apiFetch<Paged<BookingSummaryDto>>(`/api/bookings/mine?page=${page}&pageSize=${PAGE_SIZE}`, { signal }),
    placeholderData: keepPreviousData,
  });

  return (
    <>
      <h1>Vé của tôi</h1>
      <p className="muted">Vé đã giữ, đã thanh toán và đã hủy của bạn, mới nhất trước.</p>
      {query.isError && <ErrorState error={query.error} onRetry={() => void query.refetch()} />}
      {query.isPending && <Loading />}
      {query.data && <BookingList data={query.data} page={page} />}
    </>
  );
}

function BookingList({ data, page }: { data: Paged<BookingSummaryDto>; page: number }) {
  if (data.totalCount === 0) {
    return (
      <div className={`card ${styles.empty}`}>
        <p className={styles.emptyTitle}>Bạn chưa có vé nào</p>
        <Link to="/" className={styles.emptyLink}>
          Chọn phim
        </Link>
      </div>
    );
  }

  const pageCount = Math.ceil(data.totalCount / PAGE_SIZE);

  return (
    <>
      {data.items.length > 0 && (
        <div className={`card ${styles.tableCard}`}>
        <table className={styles.table}>
          <thead>
            <tr>
              <th scope="col">Phim</th>
              <th scope="col">Giờ chiếu</th>
              <th scope="col">Số ghế</th>
              <th scope="col">Tổng tiền</th>
              <th scope="col">Trạng thái</th>
              <th scope="col">Chi tiết</th>
            </tr>
          </thead>
          <tbody>
            {data.items.map((booking) => (
              <tr key={booking.id}>
                <td className={styles.movie}>{booking.movieTitle}</td>
                <td>{formatDateTime(booking.startsAt)}</td>
                <td>{booking.seatCount}</td>
                <td className={styles.amount}>{formatVnd(booking.totalVnd)}</td>
                <td>
                  <span className={`${styles.status} ${STATUS_TONES[booking.status]}`}>
                    {bookingStatusLabel(booking.status)}
                  </span>
                </td>
                <td>
                  <Link to={`/bookings/${booking.id}`}>Xem</Link>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
        </div>
      )}
      <nav aria-label="Phân trang" className={styles.pager}>
        {/* From a page past the end, "previous" goes straight to the last page that exists. */}
        {page > 1 && <Link to={`?page=${Math.min(page - 1, pageCount)}`}>Trang trước</Link>}{' '}
        <span>
          Trang {page} / {pageCount}
        </span>{' '}
        {page < pageCount && <Link to={`?page=${page + 1}`}>Trang sau</Link>}
      </nav>
    </>
  );
}
