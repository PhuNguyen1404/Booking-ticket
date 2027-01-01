import { useQuery } from '@tanstack/react-query';
import { Link, useSearchParams } from 'react-router';
import { apiFetch } from '../api/client';
import type { MovieDto, Paged } from '../api/types';
import { ErrorState, Loading } from '../components/QueryState';
import { parsePage } from '../lib/paging';
import styles from './MoviesPage.module.css';

const PAGE_SIZE = 12;

export function MoviesPage() {
  const [searchParams, setSearchParams] = useSearchParams();
  const page = parsePage(searchParams.get('page'));
  const movies = useQuery({
    queryKey: ['movies', page],
    queryFn: ({ signal }) => apiFetch<Paged<MovieDto>>(`/api/movies?page=${page}&pageSize=${PAGE_SIZE}`, { signal }),
  });

  if (movies.isPending) return <Loading />;
  // A failed background refetch keeps showing what is already there.
  if (!movies.data) return <ErrorState error={movies.error} onRetry={() => void movies.refetch()} />;

  const { items, totalCount } = movies.data;
  const pageCount = Math.max(1, Math.ceil(totalCount / PAGE_SIZE));

  return (
    <>
      <h1>Phim</h1>
      {items.length === 0 ? (
        <p>Chưa có phim</p>
      ) : (
        <ul className={styles.list}>
          {items.map((movie) => (
            <li key={movie.id} className={styles.card}>
              <h2 className={styles.title}>
                <Link to={`/movies/${movie.id}`}>{movie.title}</Link>
              </h2>
              <p className={styles.meta}>
                {movie.genre} · {movie.durationMinutes} phút · {movie.ageRating}
              </p>
            </li>
          ))}
        </ul>
      )}
      <nav className={styles.pager} aria-label="Phân trang">
        <button type="button" disabled={page <= 1} onClick={() => setSearchParams({ page: String(page - 1) })}>
          Trang trước
        </button>
        <span>
          Trang {page} / {pageCount}
        </span>
        <button type="button" disabled={page >= pageCount} onClick={() => setSearchParams({ page: String(page + 1) })}>
          Trang sau
        </button>
      </nav>
    </>
  );
}
