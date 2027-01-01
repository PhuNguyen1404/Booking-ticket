import { useQuery } from '@tanstack/react-query';
import { Link, useSearchParams } from 'react-router';
import { apiFetch } from '../api/client';
import type { MovieDto, Paged } from '../api/types';
import { ErrorState, Loading } from '../components/QueryState';
import { formatImdbRating } from '../lib/format';
import { parsePage } from '../lib/paging';
import styles from './MoviesPage.module.css';

const PAGE_SIZE = 12;
// Poster backgrounds cycle through the palette so neighbouring cards differ.
const POSTER_TONES = [styles.toneA, styles.toneB, styles.toneC, styles.toneD];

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
      <section className={styles.hero} aria-labelledby="movies-heading">
        <p className={styles.eyebrow}>Lịch chiếu 14 ngày tới</p>
        <h1 id="movies-heading" className={styles.heroTitle}>
          Phim đang chiếu
        </h1>
        <p className={styles.heroText}>Chọn phim, chọn ghế trên sơ đồ phòng và giữ chỗ trong 10 phút để thanh toán.</p>
      </section>

      {items.length === 0 ? (
        <p className="card">Chưa có phim</p>
      ) : (
        <ul className={styles.list}>
          {items.map((movie, index) => (
            <li key={movie.id} className={styles.card}>
              <div className={`${styles.poster} ${POSTER_TONES[index % POSTER_TONES.length]}`} aria-hidden="true">
                <span className={styles.initial}>{movie.title.trim().charAt(0)}</span>
                <span className={styles.genreTag}>{movie.genre}</span>
              </div>
              <div className={styles.body}>
                <h2 className={styles.title}>
                  {/* The whole card is clickable through this link's stretched hit area. */}
                  <Link to={`/movies/${movie.id}`} className={styles.link}>
                    {movie.title}
                  </Link>
                </h2>
                {movie.description?.tagline && <p className={styles.tagline}>{movie.description.tagline}</p>}
                <p className={styles.meta}>
                  <span className="badge">{movie.ageRating}</span>
                  {movie.imdbRating !== null && <span className="badge">IMDb {formatImdbRating(movie.imdbRating)}</span>}
                  {movie.releaseYear !== null && (
                    <>
                      <span>{movie.releaseYear}</span>
                      <span aria-hidden="true">·</span>
                    </>
                  )}
                  <span>{movie.durationMinutes} phút</span>
                  <span aria-hidden="true">·</span>
                  <span>{movie.genre}</span>
                </p>
                <span className={styles.more} aria-hidden="true">
                  Xem chi tiết →
                </span>
              </div>
            </li>
          ))}
        </ul>
      )}

      {pageCount > 1 && (
        <nav className={styles.pager} aria-label="Phân trang">
          <button
            type="button"
            className="btn-secondary"
            disabled={page <= 1}
            onClick={() => setSearchParams({ page: String(page - 1) })}
          >
            Trang trước
          </button>
          <span>
            Trang {page} / {pageCount}
          </span>
          <button
            type="button"
            className="btn-secondary"
            disabled={page >= pageCount}
            onClick={() => setSearchParams({ page: String(page + 1) })}
          >
            Trang sau
          </button>
        </nav>
      )}
    </>
  );
}
