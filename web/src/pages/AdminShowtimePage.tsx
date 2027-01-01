import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState, type FormEvent } from 'react';
import { ApiError, apiFetch } from '../api/client';
import type { AdminShowtimeDto, AuditoriumDto, MovieDto, Paged } from '../api/types';
import { ErrorState, Loading } from '../components/QueryState';
import { errorMessage } from '../lib/errorMessages';
import { formatDateTime } from '../lib/format';
import styles from './AdminShowtimePage.module.css';

const DEFAULT_BASE_PRICE_VND = '90000';

interface CreateShowtimeInput {
  movieId: number;
  auditoriumId: number;
  startsAt: string;
  basePriceVnd: number;
}

type FieldName = 'movieId' | 'auditoriumId' | 'startsAt' | 'basePriceVnd';
type LocalErrors = Partial<Record<FieldName, string>>;

export function AdminShowtimePage() {
  const queryClient = useQueryClient();
  const auditoriums = useQuery({
    queryKey: ['admin-auditoriums'],
    queryFn: ({ signal }) => apiFetch<AuditoriumDto[]>('/api/admin/auditoriums', { signal }),
  });
  const movies = useQuery({
    queryKey: ['admin-movies'],
    queryFn: ({ signal }) => apiFetch<Paged<MovieDto>>('/api/movies?page=1&pageSize=50', { signal }),
  });

  // The form keeps movie and auditorium after a success; only the start time is cleared.
  const [movieId, setMovieId] = useState('');
  const [auditoriumId, setAuditoriumId] = useState('');
  const [startsAt, setStartsAt] = useState('');
  const [basePriceVnd, setBasePriceVnd] = useState(DEFAULT_BASE_PRICE_VND);
  const [localErrors, setLocalErrors] = useState<LocalErrors>({});

  const mutation = useMutation({
    mutationFn: (input: CreateShowtimeInput) =>
      apiFetch<AdminShowtimeDto>('/api/admin/showtimes', { method: 'POST', body: input }),
    onSuccess: (showtime) => {
      void queryClient.invalidateQueries({ queryKey: ['movie-showtimes', showtime.movieId] });
      setStartsAt('');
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
  const created = mutation.isSuccess ? mutation.data : undefined;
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
      <h1>Tạo suất chiếu</h1>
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
        Tạo suất chiếu
      </button>
    </form>
  );
}
