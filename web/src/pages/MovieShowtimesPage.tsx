import { useQuery } from '@tanstack/react-query';
import { Link, useParams } from 'react-router';
import { apiFetch } from '../api/client';
import type { ShowtimeDto } from '../api/types';
import { ErrorState, Loading } from '../components/QueryState';
import { formatDate, formatTime, formatVnd } from '../lib/format';
import { parseId } from '../lib/routeParams';
import styles from './MovieShowtimesPage.module.css';
import { NotFoundPage } from './NotFoundPage';

// Keeps the order of the response, which is already sorted by start time.
function groupByDay(showtimes: ShowtimeDto[]): [string, ShowtimeDto[]][] {
  const days = new Map<string, ShowtimeDto[]>();
  for (const showtime of showtimes) {
    const day = formatDate(showtime.startsAt);
    const list = days.get(day);
    if (list) list.push(showtime);
    else days.set(day, [showtime]);
  }

  return [...days];
}

export function MovieShowtimesPage() {
  const movieId = parseId(useParams().movieId);
  if (movieId === null) return <NotFoundPage />;
  return <MovieShowtimes movieId={movieId} />;
}

function MovieShowtimes({ movieId }: { movieId: number }) {
  const showtimes = useQuery({
    queryKey: ['movie-showtimes', movieId],
    queryFn: ({ signal }) => apiFetch<ShowtimeDto[]>(`/api/movies/${movieId}/showtimes`, { signal }),
  });

  if (showtimes.isPending) return <Loading />;
  if (!showtimes.data) return <ErrorState error={showtimes.error} onRetry={() => void showtimes.refetch()} />;

  return (
    <>
      <Link to="/" className={styles.back}>
        ← Tất cả phim
      </Link>
      <h1>Suất chiếu</h1>
      <p className="muted">Chọn một suất để xem sơ đồ ghế. Giờ chiếu theo giờ Việt Nam.</p>
      {showtimes.data.length === 0 ? (
        <p className="card">Chưa có suất chiếu</p>
      ) : (
        <div className={styles.days}>
          {groupByDay(showtimes.data).map(([day, list]) => (
            <section key={day} className={`card ${styles.day}`}>
              <h2 className={styles.dayTitle}>{day}</h2>
              <ul className={styles.slots}>
                {list.map((showtime) => (
                  <li key={showtime.id}>
                    <Link to={`/showtimes/${showtime.id}`} className={styles.slot}>
                      <span className={styles.time}>{formatTime(showtime.startsAt)}</span>
                      <span className={styles.room}>{showtime.auditoriumName}</span>
                      <span className={styles.price}>từ {formatVnd(showtime.basePriceVnd)}</span>
                    </Link>
                  </li>
                ))}
              </ul>
            </section>
          ))}
        </div>
      )}
    </>
  );
}
