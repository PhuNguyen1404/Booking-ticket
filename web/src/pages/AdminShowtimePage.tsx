import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState, type FormEvent } from 'react';
import { useNavigate, useParams } from 'react-router';
import { adminMoviesQuery } from '../api/adminQueries';
import { ApiError, apiFetch } from '../api/client';
import type { AdminShowtimeDto, AdminShowtimeListItemDto, AuditoriumDto, Paged } from '../api/types';
import { AdminNav } from '../components/AdminNav';
import { ErrorState, Loading } from '../components/QueryState';
import { errorMessage } from '../lib/errorMessages';
import { formatDateTime } from '../lib/format';
import { parseId } from '../lib/routeParams';
import styles from './AdminShowtimePage.module.css';
import { NotFoundPage } from './NotFoundPage';

const DEFAULT_BASE_PRICE_VND = '90000';

// The value a datetime-local input expects, in the browser's time zone; empty for an unreadable time.
function toLocalInputValue(iso: string): string {
  const date = new Date(iso);
  if (Number.isNaN(date.getTime())) return '';
  const pad = (n: number) => String(n).padStart(2, '0');
  const day = `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}`;
  return `${day}T${pad(date.getHours())}:${pad(date.getMinutes())}`;
}

// The body of both POST and PUT.
interface SaveShowtimeInput {
  movieId: number;
  auditoriumId: number;
  startsAt: string;
  basePriceVnd: number;
}

type FieldName = 'movieId' | 'auditoriumId' | 'startsAt' | 'basePriceVnd';
type LocalErrors = Partial<Record<FieldName, string>>;

export function AdminShowtimePage() {
  const raw = useParams().showtimeId;
  if (raw === undefined) {
    return (
      <>
        <AdminNav />
        <ShowtimeForm />
      </>
    );
  }

  const showtimeId = parseId(raw);
  if (showtimeId === null) return <NotFoundPage />;
  return <EditShowtime key={showtimeId} showtimeId={showtimeId} />;
}

function EditShowtime({ showtimeId }: { showtimeId: number }) {
  // Known limit: there is no endpoint for one showtime, so only the 50 latest by start time can be
  // filled in; an older one shows as not found.
  // The form copies the showtime once, so it must not start from an earlier visit's cached copy.
  const list = useQuery({
    queryKey: ['admin-showtimes', null, 1, 'edit'],
    queryFn: ({ signal }) =>
      apiFetch<Paged<AdminShowtimeListItemDto>>('/api/admin/showtimes?page=1&pageSize=50', { signal }),
    gcTime: 0,
  });
  const showtime = list.data?.items.find((item) => item.id === showtimeId);

  if (list.data && !showtime) return <NotFoundPage />;

  return (
    <>
      <AdminNav />
      {showtime ? (
        <ShowtimeForm showtime={showtime} />
      ) : list.isPending ? (
        <Loading />
      ) : (
        <ErrorState error={list.error} onRetry={() => void list.refetch()} />
      )}
    </>
  );
}

function ShowtimeForm({ showtime }: { showtime?: AdminShowtimeListItemDto }) {
  const queryClient = useQueryClient();
  const navigate = useNavigate();
  const auditoriums = useQuery({
    queryKey: ['admin-auditoriums'],
    queryFn: ({ signal }) => apiFetch<AuditoriumDto[]>('/api/admin/auditoriums', { signal }),
  });
  const movies = useQuery(adminMoviesQuery(1));

  // The form keeps movie and auditorium after a success; only the start time is cleared.
  const [movieId, setMovieId] = useState(() => showtime?.movieId.toString() ?? '');
  const [auditoriumId, setAuditoriumId] = useState(() => showtime?.auditoriumId.toString() ?? '');
  const [startsAt, setStartsAt] = useState(() => (showtime ? toLocalInputValue(showtime.startsAt) : ''));
  const [basePriceVnd, setBasePriceVnd] = useState(
    () => showtime?.basePriceVnd.toString() ?? DEFAULT_BASE_PRICE_VND,
  );
  const [localErrors, setLocalErrors] = useState<LocalErrors>({});

  const mutation = useMutation({
    mutationFn: (input: SaveShowtimeInput) =>
      showtime
        ? apiFetch<AdminShowtimeDto>(`/api/admin/showtimes/${showtime.id}`, { method: 'PUT', body: input })
        : apiFetch<AdminShowtimeDto>('/api/admin/showtimes', { method: 'POST', body: input }),
    onSuccess: () => {
      if (showtime) void navigate('/admin/showtimes');
      else setStartsAt('');
    },
    // After a failure too: a 404 or 409 means what is cached is out of date.
    onSettled: () => {
      void queryClient.invalidateQueries({ queryKey: ['admin-showtimes'] });
      void queryClient.invalidateQueries({ queryKey: ['movie-showtimes'] });
    },
  });

  function reloadLists() {
    void auditoriums.refetch();
    void movies.refetch();
  }

  if (auditoriums.isPending || movies.isPending) {
    return <Loading />;
  }

  // Only a list that never loaded replaces the form; a failed background refetch keeps what is typed.
  if (!auditoriums.data || !movies.data) {
    return <ErrorState error={auditoriums.error ?? movies.error} onRetry={reloadLists} />;
  }

  const movieItems = movies.data.items;
  const auditoriumItems = auditoriums.data;
  const reloadError = auditoriums.error ?? movies.error;
  const created = !showtime && mutation.isSuccess ? mutation.data : undefined;
  // The movie list holds the first 50 by title; the edited showtime's movie may not be among them.
  const movieMissing = showtime !== undefined && !movieItems.some((movie) => movie.id === showtime.movieId);
  const title = showtime ? 'Sửa suất chiếu' : 'Tạo suất chiếu';
  const serverErrors: Record<string, string[]> = mutation.error instanceof ApiError ? mutation.error.fieldErrors : {};

  function fieldError(name: FieldName): string | undefined {
    return localErrors[name] ?? serverErrors[name]?.join(' ');
  }

  function submit(event: FormEvent) {
    event.preventDefault();
    if (mutation.isPending) return;

    const errors: LocalErrors = {};
    if (!movieId) errors.movieId = 'Bắt buộc';
    if (!auditoriumId) errors.auditoriumId = 'Bắt buộc';
    if (!startsAt) errors.startsAt = 'Bắt buộc';
    if (!basePriceVnd) errors.basePriceVnd = 'Bắt buộc';
    setLocalErrors(errors);
    if (Object.keys(errors).length > 0) return;

    mutation.mutate({
      movieId: Number(movieId),
      auditoriumId: Number(auditoriumId),
      // datetime-local is read in the browser's time zone, the API takes UTC.
      startsAt: new Date(startsAt).toISOString(),
      basePriceVnd: Number(basePriceVnd),
    });
  }

  const movieError = fieldError('movieId');
  const auditoriumError = fieldError('auditoriumId');
  const startsAtError = fieldError('startsAt');
  const basePriceError = fieldError('basePriceVnd');

  return (
    <form className={styles.form} onSubmit={submit}>
      <h1>{title}</h1>
      {reloadError && (
        <p role="alert" className={styles.error}>
          {`Không tải lại được danh sách phim và phòng: ${errorMessage(reloadError)} `}
          <button type="button" onClick={reloadLists}>
            Thử lại
          </button>
        </p>
      )}
      {mutation.isError && (
        <p role="alert" className={styles.error}>
          {errorMessage(mutation.error)}
        </p>
      )}
      {created && (
        <p role="status" className={styles.success}>
          {`Đã tạo suất chiếu ${formatDateTime(created.startsAt)} – ${formatDateTime(created.endsAt)}, ${created.seatCount} ghế`}
        </p>
      )}
      <div className={styles.field}>
        <label htmlFor="movieId">Phim</label>
        <select
          id="movieId"
          value={movieId}
          onChange={(event) => setMovieId(event.target.value)}
          aria-invalid={movieError ? true : undefined}
          aria-describedby={movieError ? 'movieId-error' : undefined}
        >
          <option value="">{movieItems.length === 0 ? 'Chưa có phim' : 'Chọn phim'}</option>
          {movieMissing && <option value={showtime.movieId}>{showtime.movieTitle}</option>}
          {movieItems.map((movie) => (
            <option key={movie.id} value={movie.id}>
              {movie.title}
            </option>
          ))}
        </select>
        {movieError && (
          <p id="movieId-error" className={styles.error}>
            {movieError}
          </p>
        )}
      </div>
      <div className={styles.field}>
        <label htmlFor="auditoriumId">Phòng</label>
        <select
          id="auditoriumId"
          value={auditoriumId}
          onChange={(event) => setAuditoriumId(event.target.value)}
          aria-invalid={auditoriumError ? true : undefined}
          aria-describedby={auditoriumError ? 'auditoriumId-error' : undefined}
        >
          <option value="">{auditoriumItems.length === 0 ? 'Chưa có phòng' : 'Chọn phòng'}</option>
          {auditoriumItems.map((auditorium) => (
            <option key={auditorium.id} value={auditorium.id}>
              {`${auditorium.name} (${auditorium.seatCount} ghế)`}
            </option>
          ))}
        </select>
        {auditoriumError && (
          <p id="auditoriumId-error" className={styles.error}>
            {auditoriumError}
          </p>
        )}
      </div>
      <div className={styles.field}>
        <label htmlFor="startsAt">Giờ bắt đầu</label>
        <input
          id="startsAt"
          type="datetime-local"
          value={startsAt}
          onChange={(event) => setStartsAt(event.target.value)}
          aria-invalid={startsAtError ? true : undefined}
          aria-describedby={startsAtError ? 'startsAt-hint startsAt-error' : 'startsAt-hint'}
        />
        <p id="startsAt-hint" className={styles.hint}>
          Theo giờ trên máy của bạn
        </p>
        {startsAtError && (
          <p id="startsAt-error" className={styles.error}>
            {startsAtError}
          </p>
        )}
      </div>
      <div className={styles.field}>
        <label htmlFor="basePriceVnd">Giá gốc (₫)</label>
        <input
          id="basePriceVnd"
          type="number"
          inputMode="numeric"
          min={10000}
          max={1000000}
          value={basePriceVnd}
          onChange={(event) => setBasePriceVnd(event.target.value)}
          aria-invalid={basePriceError ? true : undefined}
          aria-describedby={basePriceError ? 'basePriceVnd-error' : undefined}
        />
        {basePriceError && (
          <p id="basePriceVnd-error" className={styles.error}>
            {basePriceError}
          </p>
        )}
      </div>
      <button type="submit" disabled={mutation.isPending}>
        {showtime ? 'Lưu' : title}
      </button>
    </form>
  );
}
