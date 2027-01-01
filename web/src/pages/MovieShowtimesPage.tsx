import { useQuery, type UseQueryResult } from '@tanstack/react-query';
import { Link, useParams } from 'react-router';
import { apiFetch } from '../api/client';
import type { CastMemberDto, MovieDetailDto, ShowtimeDto } from '../api/types';
import { ErrorState, Loading } from '../components/QueryState';
import { formatDate, formatImdbRating, formatTime, formatVnd } from '../lib/format';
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
  // Both are declared before any early return, so the two requests go out together.
  const movie = useQuery({
    queryKey: ['movie', movieId],
    queryFn: ({ signal }) => apiFetch<MovieDetailDto>(`/api/movies/${movieId}`, { signal }),
  });
  const showtimes = useQuery({
    queryKey: ['movie-showtimes', movieId],
    queryFn: ({ signal }) => apiFetch<ShowtimeDto[]>(`/api/movies/${movieId}/showtimes`, { signal }),
  });

  if (movie.isPending) return <Loading />;
  if (!movie.data) return <ErrorState error={movie.error} onRetry={() => void movie.refetch()} />;

  return (
    <>
      <Link to="/" className={styles.back}>
        ← Tất cả phim
      </Link>
      <MovieHeader movie={movie.data} />
      <MovieIntroduction movie={movie.data} />
      <Cast cast={movie.data.cast} />
      <Showtimes showtimes={showtimes} />
    </>
  );
}

// Movies that came through the migration carry empty strings and lists, which count as absent.
function MovieHeader({ movie }: { movie: MovieDetailDto }) {
  const tagline = movie.description?.tagline;
  const origin = [movie.originalTitle, movie.releaseYear].filter(Boolean).join(' · ');

  return (
    <header className={styles.hero}>
      <h1 className={styles.heroTitle}>{movie.title}</h1>
      {tagline && <p className={styles.tagline}>{tagline}</p>}
      {origin && <p className={styles.origin}>{origin}</p>}
      <p className={styles.badges}>
        <span className="badge">{movie.ageRating}</span>
        <span className="badge">{movie.genre}</span>
        <span className="badge">{movie.durationMinutes} phút</span>
        {movie.imdbRating !== null && <span className="badge">IMDb {formatImdbRating(movie.imdbRating)}</span>}
      </p>
      {movie.director && <p className={styles.director}>Đạo diễn: {movie.director}</p>}
    </header>
  );
}

function MovieIntroduction({ movie }: { movie: MovieDetailDto }) {
  const paragraphs = movie.description?.synopsis.split('\n\n').filter((text) => text.trim()) ?? [];
  const themes = movie.description?.themes.filter((text) => text.trim()) ?? [];
  const highlights = movie.description?.highlights.filter((text) => text.trim()) ?? [];

  return (
    <>
      {paragraphs.length > 0 && (
        <section aria-labelledby="synopsis-heading">
          <h2 id="synopsis-heading">Giới thiệu</h2>
          <div className={`card ${styles.prose}`}>
            {paragraphs.map((text, index) => (
              <p key={index}>{text}</p>
            ))}
          </div>
        </section>
      )}
      {themes.length > 0 && (
        <ul className={styles.themes} aria-label="Chủ đề">
          {themes.map((theme, index) => (
            <li key={index} className="badge">
              {theme}
            </li>
          ))}
        </ul>
      )}
      {highlights.length > 0 && (
        <section aria-labelledby="highlights-heading">
          <h2 id="highlights-heading">Điểm nổi bật</h2>
          <ul className={styles.highlights}>
            {highlights.map((highlight, index) => (
              <li key={index}>{highlight}</li>
            ))}
          </ul>
        </section>
      )}
    </>
  );
}

function Cast({ cast }: { cast: CastMemberDto[] }) {
  return (
    <section aria-labelledby="cast-heading">
      <h2 id="cast-heading">Nhân vật & diễn viên</h2>
      {cast.length === 0 ? (
        <p className="card">Chưa có thông tin diễn viên</p>
      ) : (
        <ul className={styles.cast}>
          {cast.map((member, index) => (
            <li key={index} className={`card ${styles.member}`}>
              <span className={styles.avatar} aria-hidden="true">
                {member.characterName.trim().charAt(0)}
              </span>
              <div>
                <strong>{member.characterName}</strong>
                <p className={styles.actor}>do {member.actorName} thủ vai</p>
                {member.characterDescription && <p className={styles.role}>{member.characterDescription}</p>}
              </div>
            </li>
          ))}
        </ul>
      )}
    </section>
  );
}

// Loads and fails on its own, so a broken schedule does not hide the introduction.
function Showtimes({ showtimes }: { showtimes: UseQueryResult<ShowtimeDto[]> }) {
  function content() {
    if (showtimes.isPending) return <Loading />;
    if (!showtimes.data) return <ErrorState error={showtimes.error} onRetry={() => void showtimes.refetch()} />;
    if (showtimes.data.length === 0) return <p className="card">Chưa có suất chiếu</p>;

    return (
      <div className={styles.days}>
        {groupByDay(showtimes.data).map(([day, list]) => (
          <section key={day} className={`card ${styles.day}`}>
            <h3 className={styles.dayTitle}>{day}</h3>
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
    );
  }

  return (
    <section aria-labelledby="showtimes-heading">
      <h2 id="showtimes-heading">Suất chiếu</h2>
      <p className="muted">Chọn một suất để xem sơ đồ ghế. Giờ chiếu theo giờ Việt Nam.</p>
      {content()}
    </section>
  );
}
