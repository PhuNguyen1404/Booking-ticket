import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import type { MovieDetailDto, ShowtimeDto } from '../api/types';
import { json, problem, renderPage, requestsTo, stubApi, type ApiRoutes } from '../test/renderPage';
import { MovieShowtimesPage } from './MovieShowtimesPage';

const USER = { id: 1, email: 'admin@cinema.local', fullName: 'Admin', role: 'Admin' };
const MOVIE = 'GET /api/movies/3';
const SHOWTIMES = 'GET /api/movies/3/showtimes';

const DETAIL: MovieDetailDto = {
  id: 3,
  title: 'Nhà tù Shawshank',
  originalTitle: 'The Shawshank Redemption',
  releaseYear: 1994,
  description: {
    tagline: 'Hy vọng không bị giam được.',
    synopsis: 'Đoạn một.\n\nĐoạn hai.',
    themes: ['hy vọng', 'tình bạn'],
    highlights: ['Diễn xuất chắc tay.', 'Nhịp kể điềm tĩnh.'],
  },
  genre: 'Chính kịch',
  durationMinutes: 142,
  ageRating: 'T16',
  director: 'Frank Darabont',
  imdbRating: 9.3,
  cast: [
    { actorName: 'Tim Robbins', characterName: 'Andy Dufresne', characterDescription: 'Một nhân viên ngân hàng.' },
    { actorName: 'Morgan Freeman', characterName: 'Red', characterDescription: 'Người tù lâu năm.' },
  ],
};

function showtime(id: number, startsAt: string): ShowtimeDto {
  return {
    id,
    movieId: 3,
    auditoriumId: 1,
    auditoriumName: 'Phòng 1',
    startsAt,
    endsAt: startsAt,
    basePriceVnd: 90_000,
  };
}

function stubMovie(overrides: ApiRoutes = {}) {
  const routes: ApiRoutes = {
    'GET /api/auth/me': () => json(200, USER),
    [MOVIE]: () => json(200, DETAIL),
    [SHOWTIMES]: () => json(200, [showtime(7, '2030-01-02T12:00:00Z')]),
    ...overrides,
  };
  return { routes, fetchMock: stubApi(routes) };
}

function renderMovie() {
  const queryClient = renderPage('/movies/3', '/movies/:movieId', <MovieShowtimesPage />);
  return { queryClient, main: within(screen.getByRole('main')) };
}

function sectionHeadings(): (string | null)[] {
  const headings = within(screen.getByRole('main')).getAllByRole('heading', { level: 2 });
  return headings.map((heading) => heading.textContent);
}

afterEach(() => {
  vi.unstubAllGlobals();
});

describe('MovieShowtimesPage', () => {
  it('introduces the movie, its characters and then its showtimes', async () => {
    stubMovie();
    const { main } = renderMovie();

    expect(await main.findByRole('heading', { level: 1, name: 'Nhà tù Shawshank' })).toBeInTheDocument();
    expect(await main.findByRole('link', { name: /Phòng 1/ })).toHaveAttribute('href', '/showtimes/7');
    expect(main.getByText('Hy vọng không bị giam được.')).toBeInTheDocument();
    expect(main.getByText('The Shawshank Redemption · 1994')).toBeInTheDocument();
    for (const badge of ['T16', 'Chính kịch', '142 phút', 'IMDb 9.3']) {
      expect(main.getByText(badge)).toHaveClass('badge');
    }
    expect(main.getByText('Đạo diễn: Frank Darabont')).toBeInTheDocument();
    expect(main.getByText('Đoạn một.').tagName).toBe('P');
    expect(main.getByText('Đoạn hai.').tagName).toBe('P');
    expect(main.getByText('hy vọng')).toHaveClass('badge');
    expect(main.getByText('Diễn xuất chắc tay.').tagName).toBe('LI');
    expect(sectionHeadings()).toEqual(['Giới thiệu', 'Điểm nổi bật', 'Nhân vật & diễn viên', 'Suất chiếu']);

    const cast = within(main.getByRole('region', { name: 'Nhân vật & diễn viên' })).getAllByRole('listitem');
    expect(cast).toHaveLength(2);
    expect(within(cast[0]).getByText('Andy Dufresne').tagName).toBe('STRONG');
    expect(within(cast[0]).getByText('do Tim Robbins thủ vai')).toBeInTheDocument();
    expect(within(cast[0]).getByText('Một nhân viên ngân hàng.')).toBeInTheDocument();
    expect(within(cast[1]).getByText('do Morgan Freeman thủ vai')).toBeInTheDocument();
  });

  it('leaves out what a movie does not have', async () => {
    stubMovie({
      [MOVIE]: () =>
        json(200, {
          ...DETAIL,
          originalTitle: null,
          releaseYear: null,
          description: null,
          director: null,
          imdbRating: null,
          cast: [],
        }),
    });
    const { main } = renderMovie();

    expect(await main.findByText('Chưa có thông tin diễn viên')).toBeInTheDocument();
    expect(sectionHeadings()).toEqual(['Nhân vật & diễn viên', 'Suất chiếu']);
    expect(main.queryByRole('list', { name: 'Chủ đề' })).not.toBeInTheDocument();
    expect(main.queryByText(/Đạo diễn|IMDb|null/)).not.toBeInTheDocument();
    expect(screen.getByRole('main').querySelectorAll('p:empty')).toHaveLength(0);
  });

  it('treats the empty or blank strings and lists of a migrated movie as absent', async () => {
    stubMovie({
      [MOVIE]: () => json(200, { ...DETAIL, description: { tagline: '', synopsis: '  ', themes: ['  '], highlights: [' '] } }),
    });
    const { main } = renderMovie();

    expect(await main.findByRole('heading', { level: 1 })).toBeInTheDocument();
    expect(sectionHeadings()).toEqual(['Nhân vật & diễn viên', 'Suất chiếu']);
    expect(main.queryByRole('list', { name: 'Chủ đề' })).not.toBeInTheDocument();
    expect(screen.getByRole('main').querySelectorAll('p:empty')).toHaveLength(0);
  });

  it('asks for the showtimes without waiting for the movie', async () => {
    const { fetchMock } = stubMovie({ [MOVIE]: () => new Promise<Response>(() => {}) });
    renderMovie();

    await waitFor(() => expect(requestsTo(fetchMock, SHOWTIMES)).toBe(1));
    expect(requestsTo(fetchMock, MOVIE)).toBe(1);
  });

  it('shows not found without a retry button for an unknown movie', async () => {
    stubMovie({ [MOVIE]: () => problem(404, 'NOT_FOUND'), [SHOWTIMES]: () => problem(404, 'NOT_FOUND') });
    const { main } = renderMovie();

    expect(await main.findByText('Không tìm thấy dữ liệu')).toBeInTheDocument();
    expect(main.getByRole('link', { name: 'Phim' })).toBeInTheDocument();
    expect(main.queryByRole('button', { name: 'Thử lại' })).not.toBeInTheDocument();
  });

  it('offers a retry when the movie cannot be loaded', async () => {
    const { routes } = stubMovie({ [MOVIE]: () => problem(500, 'INTERNAL_ERROR') });
    const { main } = renderMovie();

    expect(await main.findByText('Không tải được dữ liệu')).toBeInTheDocument();
    routes[MOVIE] = () => json(200, DETAIL);
    await userEvent.click(main.getByRole('button', { name: 'Thử lại' }));

    expect(await main.findByRole('heading', { level: 1, name: 'Nhà tù Shawshank' })).toBeInTheDocument();
  });

  it('keeps the introduction when only the showtimes fail', async () => {
    const { routes } = stubMovie({ [SHOWTIMES]: () => problem(500, 'INTERNAL_ERROR') });
    const { main } = renderMovie();

    const section = within(await main.findByRole('region', { name: 'Suất chiếu' }));
    expect(await section.findByText('Không tải được dữ liệu')).toBeInTheDocument();
    expect(main.getByText('Đạo diễn: Frank Darabont')).toBeInTheDocument();

    routes[SHOWTIMES] = () => json(200, [showtime(7, '2030-01-02T12:00:00Z')]);
    await userEvent.click(section.getByRole('button', { name: 'Thử lại' }));

    expect(await section.findByRole('link', { name: /Phòng 1/ })).toBeInTheDocument();
  });

  it('refetches for the numeric key that AdminShowtimePage invalidates', async () => {
    const { routes, fetchMock } = stubMovie({ [SHOWTIMES]: () => json(200, []) });
    const { queryClient } = renderMovie();

    expect(await screen.findByText('Chưa có suất chiếu')).toBeInTheDocument();

    routes[SHOWTIMES] = () => json(200, [showtime(7, '2030-01-02T12:00:00Z')]);
    // AdminShowtimePage passes showtime.movieId from the DTO: a number.
    await queryClient.invalidateQueries({ queryKey: ['movie-showtimes', 3] });

    await waitFor(() => expect(screen.getByRole('link', { name: /Phòng 1/ })).toHaveAttribute('href', '/showtimes/7'));
    expect(requestsTo(fetchMock, SHOWTIMES)).toBe(2);
  });

  it('groups by day in Vietnam time', async () => {
    stubMovie({
      // 17:30Z is already the next day (00:30) in Vietnam.
      [SHOWTIMES]: () => json(200, [showtime(7, '2030-01-02T10:00:00Z'), showtime(8, '2030-01-02T17:30:00Z')]),
    });
    renderMovie();

    const days = await screen.findAllByRole('heading', { level: 3 });
    expect(days.map((day) => day.textContent)).toEqual([
      expect.stringContaining('02/01/2030'),
      expect.stringContaining('03/01/2030'),
    ]);
  });

  it.each(['abc', '0', '3.5', '99999999999'])('shows the not-found page for the movie id %s', async (id) => {
    const fetchMock = stubApi({ 'GET /api/auth/me': () => json(200, USER) });
    renderPage(`/movies/${id}`, '/movies/:movieId', <MovieShowtimesPage />);

    expect(await screen.findByText('Không tìm thấy trang')).toBeInTheDocument();
    expect(fetchMock.mock.calls.map(([input]) => String(input))).toEqual(['/api/auth/me']);
  });
});
