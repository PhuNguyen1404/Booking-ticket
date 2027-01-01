import { useQuery } from '@tanstack/react-query';
import { Link, useParams } from 'react-router';
import { apiFetch } from '../api/client';
import type { ShowtimeDto } from '../api/types';
import { ErrorState, Loading } from '../components/QueryState';
import { formatDate, formatDateTime } from '../lib/format';
import { parseId } from '../lib/routeParams';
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
      <h1>Suất chiếu</h1>
      {showtimes.data.length === 0 ? (
        <p>Chưa có suất chiếu</p>
      ) : (
        groupByDay(showtimes.data).map(([day, list]) => (
          <section key={day}>
            <h2>{day}</h2>
            <ul>
              {list.map((showtime) => (
                <li key={showtime.id}>
                  <Link to={`/showtimes/${showtime.id}`}>
                    {formatDateTime(showtime.startsAt)} · {showtime.auditoriumName}
                  </Link>
                </li>
              ))}
            </ul>
          </section>
        ))
      )}
    </>
  );
}
