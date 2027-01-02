import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Link, useSearchParams } from 'react-router';
import { ADMIN_MOVIES_PAGE_SIZE, adminMoviesQuery } from '../api/adminQueries';
import { apiFetch } from '../api/client';
import type { AdminMovieListItemDto } from '../api/types';
import { AdminNav } from '../components/AdminNav';
import { ErrorState, Loading } from '../components/QueryState';
import { errorMessage } from '../lib/errorMessages';
import { parsePage } from '../lib/paging';
import styles from './AdminMoviesPage.module.css';

interface MovieAction {
  kind: 'visibility' | 'delete';
  movie: AdminMovieListItemDto;
}

export function AdminMoviesPage() {
  const queryClient = useQueryClient();
  const [searchParams] = useSearchParams();
  const page = parsePage(searchParams.get('page'));
  const query = useQuery({ ...adminMoviesQuery(page), placeholderData: keepPreviousData });

  const action = useMutation({
    mutationFn: ({ kind, movie }: MovieAction) =>
      kind === 'delete'
        ? apiFetch<void>(`/api/admin/movies/${movie.id}`, { method: 'DELETE' })
        : apiFetch<void>(`/api/admin/movies/${movie.id}/visibility`, {
            method: 'PUT',
            body: { isActive: !movie.isActive },
          }),
    // After a failure too: a 404 or 409 means the row on screen is out of date.
    onSettled: (_data, _error, { movie }) => {
      void queryClient.invalidateQueries({ queryKey: ['admin-movie', movie.id] });
      void queryClient.invalidateQueries({ queryKey: ['movies'] });
      void queryClient.invalidateQueries({ queryKey: ['movie', movie.id] });
      void queryClient.invalidateQueries({ queryKey: ['movie-showtimes', movie.id] });
      // The showtime list shows the movie's title and whether it is hidden.
      void queryClient.invalidateQueries({ queryKey: ['admin-showtimes'] });
      // Returned so that the buttons stay locked until the rows are current again.
      return queryClient.invalidateQueries({ queryKey: ['admin-movies'] });
    },
  });

  function remove(movie: AdminMovieListItemDto) {
    if (!window.confirm(`Xóa phim "${movie.title}"?`)) return;
    action.mutate({ kind: 'delete', movie });
  }

  function content() {
    if (query.isPending) return <Loading />;
    if (!query.data) return <ErrorState error={query.error} onRetry={() => void query.refetch()} />;

    const { items, totalCount } = query.data;
    const pageCount = Math.max(1, Math.ceil(totalCount / ADMIN_MOVIES_PAGE_SIZE));

    return (
      <>
        {query.isError && <ErrorState error={query.error} onRetry={() => void query.refetch()} />}
        <div className={`card ${styles.tableCard}`}>
          <table className={styles.table}>
            <thead>
              <tr>
                <th scope="col">Tên phim</th>
                <th scope="col">Thể loại</th>
                <th scope="col">Thời lượng</th>
                <th scope="col">Suất</th>
                <th scope="col">Booking</th>
                <th scope="col">Trạng thái</th>
                <th scope="col">Thao tác</th>
              </tr>
            </thead>
            <tbody>
              {items.length === 0 && (
                <tr>
                  <td colSpan={7}>Chưa có phim nào</td>
                </tr>
              )}
              {items.map((movie) => (
                <tr key={movie.id}>
                  <td className={styles.title}>{movie.title}</td>
                  <td>{movie.genre}</td>
                  <td>{movie.durationMinutes} phút</td>
                  <td>{movie.showtimeCount}</td>
                  <td>{movie.bookingCount}</td>
                  <td>{movie.isActive ? 'Đang hiển thị' : 'Đang ẩn'}</td>
                  <td>
                    <div className={styles.actions}>
                      <Link to={`/admin/movies/${movie.id}/edit`}>Sửa</Link>
                      <button
                        type="button"
                        className="btn-secondary"
                        disabled={action.isPending}
                        onClick={() => action.mutate({ kind: 'visibility', movie })}
                      >
                        {movie.isActive ? 'Ẩn' : 'Hiện'}
                      </button>
                      <button
                        type="button"
                        className="btn-danger"
                        disabled={action.isPending}
                        onClick={() => remove(movie)}
                      >
                        Xóa
                      </button>
                    </div>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
        <nav aria-label="Phân trang" className={styles.pager}>
          {/* From a page past the end, "previous" goes straight to the last page that exists. */}
          {page > 1 && <Link to={`?page=${Math.min(page - 1, pageCount)}`}>Trang trước</Link>}
          <span>
            Trang {page} / {pageCount}
          </span>
          {page < pageCount && <Link to={`?page=${page + 1}`}>Trang sau</Link>}
        </nav>
      </>
    );
  }

  return (
    <>
      <AdminNav />
      <div className={styles.heading}>
        <h1>Quản lý phim</h1>
        <Link to="/admin/movies/new" className={styles.add}>
          + Thêm phim
        </Link>
      </div>
      {action.isError && (
        <p role="alert" className="notice notice-error">
          {errorMessage(action.error)}
        </p>
      )}
      {content()}
    </>
  );
}
