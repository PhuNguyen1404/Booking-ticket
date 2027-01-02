import { useQuery } from '@tanstack/react-query';
import { useState, type FormEvent } from 'react';
import { ApiError, apiFetch } from '../api/client';
import type { MovieSalesDto, MovieSalesReportDto } from '../api/types';
import { AdminNav } from '../components/AdminNav';
import { ErrorState, Loading } from '../components/QueryState';
import { formatVnd } from '../lib/format';
import styles from './AdminDashboardPage.module.css';

const DEFAULT_RANGE_DAYS = 30;

export type SalesRange = { from: string; to: string } | { error: string };

// Both dates are `yyyy-mm-dd` days in the browser's time zone, and both are included in the range.
// eslint-disable-next-line react-refresh/only-export-components
export function salesRange(fromDate: string, toDate: string): SalesRange {
  // Without a zone, a date with a time is read as local time (a bare date would be read as UTC).
  const from = new Date(`${fromDate}T00:00:00`);
  const to = new Date(`${toDate}T00:00:00`);
  if (Number.isNaN(from.getTime()) || Number.isNaN(to.getTime())) {
    return { error: 'Chọn đủ ngày bắt đầu và ngày kết thúc' };
  }
  if (to < from) return { error: 'Ngày kết thúc phải sau ngày bắt đầu' };

  // The API excludes `to`, so it is the midnight after the last day.
  to.setDate(to.getDate() + 1);
  return { from: from.toISOString(), to: to.toISOString() };
}

// The value of a date input, from the local calendar day.
function inputDate(date: Date): string {
  const month = String(date.getMonth() + 1).padStart(2, '0');
  const day = String(date.getDate()).padStart(2, '0');
  return `${date.getFullYear()}-${month}-${day}`;
}

function initialFilter() {
  const today = new Date();
  const first = new Date(today);
  first.setDate(first.getDate() - (DEFAULT_RANGE_DAYS - 1));
  const fromDate = inputDate(first);
  const toDate = inputDate(today);
  return { fromDate, toDate, range: salesRange(fromDate, toDate) };
}

export function AdminDashboardPage() {
  const [initial] = useState(initialFilter);
  const [fromDate, setFromDate] = useState(initial.fromDate);
  const [toDate, setToDate] = useState(initial.toDate);
  // The range the report on screen was asked for; typing in the inputs does not change it.
  const [applied, setApplied] = useState(initial.range);
  const [rangeError, setRangeError] = useState<string>();

  const { from, to } = 'error' in applied ? { from: '', to: '' } : applied;
  const query = useQuery({
    queryKey: ['movie-sales', from, to],
    queryFn: ({ signal }) =>
      apiFetch<MovieSalesReportDto>(`/api/admin/dashboard/movie-sales?${new URLSearchParams({ from, to })}`, {
        signal,
      }),
    enabled: from !== '',
  });

  function submit(event: FormEvent) {
    event.preventDefault();
    const range = salesRange(fromDate, toDate);
    if ('error' in range) {
      setRangeError(range.error);
      return;
    }

    setRangeError(undefined);
    // A new range is a new query; the same one has to be asked for again by hand.
    if (range.from === from && range.to === to) void query.refetch({ cancelRefetch: false });
    else setApplied(range);
  }

  function failure() {
    const fieldErrors = query.error instanceof ApiError ? Object.values(query.error.fieldErrors).flat() : [];

    return (
      <>
        <ErrorState error={query.error} onRetry={() => void query.refetch()} />
        {fieldErrors.length > 0 && (
          <ul role="alert" className="notice notice-error">
            {fieldErrors.map((message) => (
              <li key={message}>{message}</li>
            ))}
          </ul>
        )}
      </>
    );
  }

  function content() {
    if (query.isPending) return <Loading />;
    if (!query.data) return failure();

    const { totals, movies } = query.data;

    return (
      <>
        {query.isError && failure()}
        <dl className={styles.totals}>
          <Total label="Vé đã bán" value={String(totals.tickets)} />
          <Total label="Số booking" value={String(totals.bookings)} />
          <Total label="Doanh thu vé" value={formatVnd(totals.ticketRevenueVnd)} />
          <Total label="Doanh thu combo" value={formatVnd(totals.comboRevenueVnd)} />
        </dl>
        {movies.length === 0 ? (
          <p className="card">Chưa có vé nào được bán trong khoảng này</p>
        ) : (
          <Ranking movies={movies} />
        )}
      </>
    );
  }

  return (
    <>
      <AdminNav />
      <h1>Tổng quan</h1>
      <form className={styles.filter} onSubmit={submit}>
        <div className={styles.field}>
          <label htmlFor="fromDate">Từ ngày</label>
          <input id="fromDate" type="date" value={fromDate} onChange={(event) => setFromDate(event.target.value)} />
        </div>
        <div className={styles.field}>
          <label htmlFor="toDate">Đến ngày</label>
          <input id="toDate" type="date" value={toDate} onChange={(event) => setToDate(event.target.value)} />
        </div>
        <button type="submit">Xem</button>
      </form>
      {rangeError && (
        <p role="alert" className="notice notice-error">
          {rangeError}
        </p>
      )}
      {content()}
    </>
  );
}

function Total({ label, value }: { label: string; value: string }) {
  return (
    <div className={`card ${styles.total}`}>
      <dt>{label}</dt>
      <dd>{value}</dd>
    </div>
  );
}

// The API sends the best seller first.
function Ranking({ movies }: { movies: MovieSalesDto[] }) {
  const maxTickets = Math.max(...movies.map((movie) => movie.tickets));

  return (
    <div className={`card ${styles.tableCard}`}>
      <table className={styles.table}>
        <thead>
          <tr>
            <th scope="col">#</th>
            <th scope="col">Phim</th>
            <th scope="col">Vé</th>
            <th scope="col">Booking</th>
            <th scope="col">Doanh thu vé</th>
            <th scope="col">Doanh thu combo</th>
            <th scope="col" className={styles.ratio}>
              Tỷ lệ
            </th>
          </tr>
        </thead>
        <tbody>
          {movies.map((movie, index) => (
            <tr key={movie.movieId}>
              <td>{index + 1}</td>
              <td>
                <span className={styles.title}>{movie.title}</span>
                {!movie.isActive && <span className={styles.hidden}>Đang ẩn</span>}
              </td>
              <td>{movie.tickets}</td>
              <td>{movie.bookings}</td>
              <td>{formatVnd(movie.ticketRevenueVnd)}</td>
              <td>{formatVnd(movie.comboRevenueVnd)}</td>
              <td>
                <div
                  role="img"
                  aria-label={`${movie.tickets} vé`}
                  className={styles.bar}
                  style={{ width: `${maxTickets > 0 ? (movie.tickets / maxTickets) * 100 : 0}%` }}
                />
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}
