import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Link, useSearchParams } from 'react-router';
import { adminMoviesQuery } from '../api/adminQueries';
import { apiFetch } from '../api/client';
import type { AdminShowtimeListItemDto, Paged } from '../api/types';
import { AdminNav } from '../components/AdminNav';
import { ErrorState, Loading } from '../components/QueryState';
import { errorMessage } from '../lib/errorMessages';
import { formatDateTime, formatVnd } from '../lib/format';
import { parsePage } from '../lib/paging';
import { parseId } from '../lib/routeParams';
import styles from './AdminShowtimesPage.module.css';

const PAGE_SIZE = 50;

interface ShowtimeAction {
  kind: 'visibility' | 'delete';
  showtime: AdminShowtimeListItemDto;
}

// The filter and the page live in the URL; leaving `page` out means the first one.
function listSearch(movieId: number | null, page?: number): string {
  const params = new URLSearchParams();
  if (movieId !== null) params.set('movieId', String(movieId));
  if (page !== undefined) params.set('page', String(page));
  return `?${params}`;
}

export function AdminShowtimesPage() {
  const queryClient = useQueryClient();
  const [searchParams, setSearchParams] = useSearchParams();
  const movieId = parseId(searchParams.get('movieId') ?? undefined);
  const page = parsePage(searchParams.get('page'));

  const movies = useQuery(adminMoviesQuery(1));

  const query = useQuery({
    queryKey: ['admin-showtimes', movieId, page],
    queryFn: ({ signal }) => {
      const filter = movieId === null ? '' : `movieId=${movieId}&`;
      return apiFetch<Paged<AdminShowtimeListItemDto>>(
        `/api/admin/showtimes?${filter}page=${page}&pageSize=${PAGE_SIZE}`,
        { signal },
      );
    },
    // Rows stay while turning pages, but another movie's rows must not show under this filter.
    placeholderData: (previous, previousQuery) => (previousQuery?.queryKey[1] === movieId ? previous : undefined),
  });

  const action = useMutation({
    mutationFn: ({ kind, showtime }: ShowtimeAction) =>
      kind === 'delete'
        ? apiFetch<void>(`/api/admin/showtimes/${showtime.id}`, { method: 'DELETE' })
        : apiFetch<void>(`/api/admin/showtimes/${showtime.id}/visibility`, {
            method: 'PUT',
            body: { isActive: !showtime.isActive },
          }),
    // After a failure too: a 404 or 409 means the row on screen is out of date.
    onSettled: () => {
      void queryClient.invalidateQueries({ queryKey: ['movie-showtimes'] });
      // Returned so that the buttons stay locked until the rows are current again.
      return queryClient.invalidateQueries({ queryKey: ['admin-showtimes'] });
    },
  });

  function remove(showtime: AdminShowtimeListItemDto) {
    const label = `"${showtime.movieTitle}" lúc ${formatDateTime(showtime.startsAt)}`;
    if (!window.confirm(`Xóa suất chiếu ${label}?`)) return;
    action.mutate({ kind: 'delete', showtime });
  }

  function content() {
    if (query.isPending) return <Loading />;
    if (!query.data) return <ErrorState error={query.error} onRetry={() => void query.refetch()} />;

    const { items, totalCount } = query.data;
    const pageCount = Math.max(1, Math.ceil(totalCount / PAGE_SIZE));

    return (
      <>
        {query.isError && <ErrorState error={query.error} onRetry={() => void query.refetch()} />}
        <div className={`card ${styles.tableCard}`}>
          <table className={styles.table}>
            <thead>
              <tr>
                <th scope="col">Phim</th>
                <th scope="col">Phòng</th>
                <th scope="col">Bắt đầu</th>
                <th scope="col">Giá gốc</th>
                <th scope="col">Đã bán</th>
                <th scope="col">Trạng thái</th>
                <th scope="col">Thao tác</th>
              </tr>
            </thead>
            <tbody>
              {items.length === 0 && (
                <tr>
                  <td colSpan={7}>Chưa có suất chiếu nào</td>
                </tr>
              )}
              {items.map((showtime) => {
                const booked = showtime.bookingCount > 0;
                return (
                  <tr key={showtime.id}>
                    <td className={styles.title}>{showtime.movieTitle}</td>
                    <td>{showtime.auditoriumName}</td>
                    <td>{formatDateTime(showtime.startsAt)}</td>
                    <td>{formatVnd(showtime.basePriceVnd)}</td>
                    <td>{showtime.soldSeatCount}</td>
                    <td>{showtime.isActive && showtime.movieIsActive ? 'Đang hiển thị' : 'Đang ẩn'}</td>
                    <td>
                      <div className={styles.actions}>
                        {booked ? (
                          // A link cannot be disabled, so a booked showtime gets a button instead.
                          <button type="button" className="btn-secondary" disabled>
                            Sửa
                          </button>
                        ) : (
                          <Link to={`/admin/showtimes/${showtime.id}/edit`}>Sửa</Link>
                        )}
                        <button
                          type="button"
                          className="btn-secondary"
                          disabled={action.isPending}
                          onClick={() => action.mutate({ kind: 'visibility', showtime })}
                        >
                          {showtime.isActive ? 'Ẩn' : 'Hiện'}
                        </button>
                        <button
                          type="button"
                          className="btn-danger"
                          disabled={booked || action.isPending}
                          onClick={() => remove(showtime)}
                        >
                          Xóa
                        </button>
                        {booked && <span className={styles.booked}>Đã có vé</span>}
                      </div>
                    </td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        </div>
        <nav aria-label="Phân trang" className={styles.pager}>
          {/* From a page past the end, "previous" goes straight to the last page that exists. */}
          {page > 1 && <Link to={listSearch(movieId, Math.min(page - 1, pageCount))}>Trang trước</Link>}
          <span>
            Trang {page} / {pageCount}
          </span>
          {page < pageCount && <Link to={listSearch(movieId, page + 1)}>Trang sau</Link>}
        </nav>
      </>
    );
  }

  return (
    <>
      <AdminNav />
      <div className={styles.heading}>
        <h1>Quản lý suất chiếu</h1>
        <Link to="/admin/showtimes/new" className={styles.add}>
          + Tạo suất chiếu
        </Link>
      </div>
      <div className={styles.filter}>
        <label htmlFor="movieFilter">Phim</label>
        <select
          id="movieFilter"
          value={movieId ?? ''}
          onChange={(event) => setSearchParams(listSearch(parseId(event.target.value)))}
        >
          <option value="">Tất cả</option>
          {movies.data?.items.map((movie) => (
            <option key={movie.id} value={movie.id}>
              {movie.title}
            </option>
          ))}
        </select>
      </div>
      {movies.isError && (
        <p role="alert" className="notice notice-error">
          {`Không tải được danh sách phim: ${errorMessage(movies.error)} `}
          <button type="button" onClick={() => void movies.refetch()}>
            Thử lại
          </button>
        </p>
      )}
      {action.isError && (
        <p role="alert" className="notice notice-error">
          {errorMessage(action.error)}
        </p>
      )}
      {content()}
    </>
  );
}
