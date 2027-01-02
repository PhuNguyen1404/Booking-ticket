import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useRef, useState, type FormEvent, type ReactNode } from 'react';
import { useNavigate, useParams } from 'react-router';
import { ApiError, apiFetch, isNotFound } from '../api/client';
import type { AdminMovieDetailDto, SaveMovieDescription, SaveMovieRequest } from '../api/types';
import { AdminNav } from '../components/AdminNav';
import { ErrorState, Loading } from '../components/QueryState';
import { errorMessage } from '../lib/errorMessages';
import { parseId } from '../lib/routeParams';
import styles from './AdminMovieFormPage.module.css';
import { NotFoundPage } from './NotFoundPage';

type FieldName =
  | 'title'
  | 'originalTitle'
  | 'releaseYear'
  | 'director'
  | 'imdbRating'
  | 'genre'
  | 'durationMinutes'
  | 'ageRating'
  | 'tagline'
  | 'synopsis'
  | 'themes'
  | 'highlights';
type CastFieldName = 'actorName' | 'characterName' | 'characterDescription';
type Values = Record<FieldName, string>;
type CastRow = Record<CastFieldName, string> & { key: number };

const REQUIRED: FieldName[] = ['title', 'genre', 'durationMinutes', 'ageRating'];
// The server reads these into whole numbers; a fraction would fail the whole request, not the box.
const WHOLE_NUMBERS: FieldName[] = ['releaseYear', 'durationMinutes'];
const REQUIRED_CAST: CastFieldName[] = ['actorName', 'characterName'];
const DESCRIPTION_FIELDS: FieldName[] = ['tagline', 'synopsis', 'themes', 'highlights'];

export function AdminMovieFormPage() {
  const raw = useParams().movieId;
  if (raw === undefined) return <MovieForm />;

  const movieId = parseId(raw);
  if (movieId === null) return <NotFoundPage />;
  return <EditMovie key={movieId} movieId={movieId} />;
}

function EditMovie({ movieId }: { movieId: number }) {
  // The form copies the movie once, so it must not start from an earlier visit's cached copy.
  const movie = useQuery({
    queryKey: ['admin-movie', movieId],
    queryFn: ({ signal }) => apiFetch<AdminMovieDetailDto>(`/api/admin/movies/${movieId}`, { signal }),
    gcTime: 0,
  });

  if (movie.data) return <MovieForm movie={movie.data} />;
  if (isNotFound(movie.error)) return <NotFoundPage />;

  return (
    <>
      <AdminNav />
      {movie.isPending ? <Loading /> : <ErrorState error={movie.error} onRetry={() => void movie.refetch()} />}
    </>
  );
}

function initialValues(movie: AdminMovieDetailDto | undefined): Values {
  return {
    title: movie?.title ?? '',
    originalTitle: movie?.originalTitle ?? '',
    releaseYear: movie?.releaseYear?.toString() ?? '',
    director: movie?.director ?? '',
    imdbRating: movie?.imdbRating?.toString() ?? '',
    genre: movie?.genre ?? '',
    durationMinutes: movie?.durationMinutes.toString() ?? '',
    ageRating: movie?.ageRating ?? '',
    tagline: movie?.description?.tagline ?? '',
    synopsis: movie?.description?.synopsis ?? '',
    themes: movie?.description?.themes.join('\n') ?? '',
    highlights: movie?.description?.highlights.join('\n') ?? '',
  };
}

const optionalText = (value: string) => value.trim() || null;
const optionalNumber = (value: string) => (value === '' ? null : Number(value));
const lines = (value: string) =>
  value
    .split('\n')
    .map((line) => line.trim())
    .filter(Boolean);

function toRequest(values: Values, cast: CastRow[]): SaveMovieRequest {
  const description: SaveMovieDescription = {
    tagline: optionalText(values.tagline),
    synopsis: optionalText(values.synopsis),
    themes: lines(values.themes),
    highlights: lines(values.highlights),
  };
  const hasDescription =
    description.tagline !== null ||
    description.synopsis !== null ||
    description.themes.length > 0 ||
    description.highlights.length > 0;

  return {
    title: values.title.trim(),
    originalTitle: optionalText(values.originalTitle),
    releaseYear: optionalNumber(values.releaseYear),
    director: optionalText(values.director),
    imdbRating: optionalNumber(values.imdbRating),
    genre: values.genre.trim(),
    durationMinutes: Number(values.durationMinutes),
    ageRating: values.ageRating.trim(),
    description: hasDescription ? description : null,
    cast: cast.map((row) => ({
      actorName: row.actorName.trim(),
      characterName: row.characterName.trim(),
      characterDescription: optionalText(row.characterDescription),
    })),
  };
}

function MovieForm({ movie }: { movie?: AdminMovieDetailDto }) {
  const queryClient = useQueryClient();
  const navigate = useNavigate();
  const movieId = movie?.id;

  const [values, setValues] = useState(() => initialValues(movie));
  const [cast, setCast] = useState<CastRow[]>(() => (movie?.cast ?? []).map((member, key) => ({ ...member, key })));
  const nextKey = useRef(cast.length);
  // What the form itself found wrong, by field name or `cast.<row key>.<field>`.
  const [localErrors, setLocalErrors] = useState<ReadonlyMap<string, string>>(new Map());
  // The server names cast errors by position; rows may have been removed since they were sent.
  const [sentKeys, setSentKeys] = useState<number[]>([]);

  const mutation = useMutation({
    mutationFn: (request: SaveMovieRequest) =>
      apiFetch<AdminMovieDetailDto>(movieId === undefined ? '/api/admin/movies' : `/api/admin/movies/${movieId}`, {
        method: movieId === undefined ? 'POST' : 'PUT',
        body: request,
      }),
    onSuccess: (saved) => {
      void queryClient.invalidateQueries({ queryKey: ['admin-movies'] });
      void queryClient.invalidateQueries({ queryKey: ['admin-movie', saved.id] });
      void queryClient.invalidateQueries({ queryKey: ['movies'] });
      void queryClient.invalidateQueries({ queryKey: ['movie', saved.id] });
      // The showtime list shows the movie's title.
      void queryClient.invalidateQueries({ queryKey: ['admin-showtimes'] });
    },
  });

  const serverErrors: Record<string, string[]> = mutation.error instanceof ApiError ? mutation.error.fieldErrors : {};

  function fieldError(name: FieldName): string | undefined {
    const local = localErrors.get(name);
    if (local) return local;
    const serverName = DESCRIPTION_FIELDS.includes(name) ? `description.${name}` : name;
    return serverErrors[serverName]?.join(' ');
  }

  function castError(key: number, name: CastFieldName): string | undefined {
    const local = localErrors.get(`cast.${key}.${name}`);
    if (local) return local;
    return serverErrors[`cast[${sentKeys.indexOf(key)}].${name}`]?.join(' ');
  }

  function submit(event: FormEvent) {
    event.preventDefault();
    if (mutation.isPending) return;

    const errors = new Map<string, string>();
    for (const name of WHOLE_NUMBERS) {
      if (values[name] !== '' && !Number.isInteger(Number(values[name]))) errors.set(name, 'Phải là số nguyên');
    }
    for (const name of REQUIRED) {
      if (!values[name].trim()) errors.set(name, 'Bắt buộc');
    }
    for (const row of cast) {
      for (const name of REQUIRED_CAST) {
        if (!row[name].trim()) errors.set(`cast.${row.key}.${name}`, 'Bắt buộc');
      }
    }
    setLocalErrors(errors);
    if (errors.size > 0) {
      mutation.reset();
      return;
    }

    setSentKeys(cast.map((row) => row.key));
    // Passed here, not to useMutation: someone who has already left the page is not pulled back.
    mutation.mutate(toRequest(values, cast), { onSuccess: () => void navigate('/admin/movies') });
  }

  function addRow() {
    const key = nextKey.current++;
    setCast((rows) => [...rows, { key, actorName: '', characterName: '', characterDescription: '' }]);
  }

  function removeRow(key: number) {
    setCast((rows) => rows.filter((row) => row.key !== key));
  }

  function setRow(key: number, name: CastFieldName, value: string) {
    setCast((rows) => rows.map((row) => (row.key === key ? { ...row, [name]: value } : row)));
  }

  function control(name: FieldName) {
    const error = fieldError(name);
    return {
      id: name,
      value: values[name],
      onChange: (event: { target: { value: string } }) => {
        const { value } = event.target;
        setValues((current) => ({ ...current, [name]: value }));
      },
      'aria-required': REQUIRED.includes(name) || undefined,
      'aria-invalid': error ? true : undefined,
      'aria-describedby': error ? `${name}-error` : undefined,
    };
  }

  function field(name: FieldName, label: string, input: ReactNode, hint?: string) {
    const error = fieldError(name);
    return (
      <div className={styles.field}>
        <label htmlFor={name} className={REQUIRED.includes(name) ? styles.required : undefined}>
          {label}
        </label>
        {input}
        {hint && <p className={styles.hint}>{hint}</p>}
        {error && (
          <p id={`${name}-error`} className={styles.error}>
            {error}
          </p>
        )}
      </div>
    );
  }

  function castField(row: CastRow, name: CastFieldName, label: string) {
    const id = `cast-${row.key}-${name}`;
    const error = castError(row.key, name);
    const required = REQUIRED_CAST.includes(name);
    return (
      <div className={styles.field}>
        <label htmlFor={id} className={required ? styles.required : undefined}>
          {label}
        </label>
        <input
          id={id}
          value={row[name]}
          onChange={(event) => setRow(row.key, name, event.target.value)}
          aria-required={required || undefined}
          aria-invalid={error ? true : undefined}
          aria-describedby={error ? `${id}-error` : undefined}
        />
        {error && (
          <p id={`${id}-error`} className={styles.error}>
            {error}
          </p>
        )}
      </div>
    );
  }

  const descriptionError = serverErrors.description?.join(' ');
  const castListError = serverErrors.cast?.join(' ');

  return (
    <>
      <AdminNav />
      {/* The server checks the values; native validation would block the submit before it can answer. */}
      <form className={styles.form} onSubmit={submit} noValidate>
        <h1>{movie ? 'Sửa phim' : 'Thêm phim'}</h1>
        {mutation.isError && (
          <p role="alert" className="notice notice-error">
            {errorMessage(mutation.error)}
          </p>
        )}
        {field('title', 'Tên phim', <input {...control('title')} />)}
        {field('originalTitle', 'Tên gốc', <input {...control('originalTitle')} />)}
        {field('releaseYear', 'Năm phát hành', <input type="number" {...control('releaseYear')} />)}
        {field('director', 'Đạo diễn', <input {...control('director')} />)}
        {field('imdbRating', 'Điểm IMDb', <input type="number" step="0.1" min="0" max="10" {...control('imdbRating')} />)}
        {field('genre', 'Thể loại', <input {...control('genre')} />)}
        {field('durationMinutes', 'Thời lượng (phút)', <input type="number" {...control('durationMinutes')} />)}
        {field('ageRating', 'Độ tuổi', <input {...control('ageRating')} />)}
        {field('tagline', 'Khẩu hiệu', <input {...control('tagline')} />)}
        {field('synopsis', 'Tóm tắt', <textarea rows={6} {...control('synopsis')} />)}
        {field('themes', 'Chủ đề', <textarea rows={3} {...control('themes')} />, 'Mỗi dòng một mục')}
        {field('highlights', 'Điểm nổi bật', <textarea rows={3} {...control('highlights')} />, 'Mỗi dòng một mục')}
        {descriptionError && <p className={styles.error}>{descriptionError}</p>}

        <fieldset className={styles.cast}>
          <legend>Dàn diễn viên</legend>
          {cast.map((row, index) => (
            <div key={row.key} role="group" aria-label={`Diễn viên ${index + 1}`} className={styles.member}>
              {castField(row, 'actorName', 'Diễn viên')}
              {castField(row, 'characterName', 'Vai')}
              {castField(row, 'characterDescription', 'Mô tả vai')}
              <button
                type="button"
                className="btn-danger"
                disabled={mutation.isPending}
                onClick={() => removeRow(row.key)}
              >
                Bỏ
              </button>
            </div>
          ))}
          {castListError && <p className={styles.error}>{castListError}</p>}
          <button type="button" className="btn-secondary" disabled={mutation.isPending} onClick={addRow}>
            + Thêm diễn viên
          </button>
        </fieldset>

        <button type="submit" disabled={mutation.isPending}>
          Lưu
        </button>
      </form>
    </>
  );
}
