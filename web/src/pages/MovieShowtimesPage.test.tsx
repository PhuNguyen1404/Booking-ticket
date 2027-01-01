import { screen, waitFor, within } from '@testing-library/react';
import type { ShowtimeDto } from '../api/types';
import { json, problem, renderPage, requestsTo, stubApi, type ApiRoutes } from '../test/renderPage';
import { MovieShowtimesPage } from './MovieShowtimesPage';

const USER = { id: 1, email: 'admin@cinema.local', fullName: 'Admin', role: 'Admin' };
const SHOWTIMES = 'GET /api/movies/3/showtimes';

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

afterEach(() => {
  vi.unstubAllGlobals();
});

describe('MovieShowtimesPage', () => {
  it('refetches for the numeric key that AdminShowtimePage invalidates', async () => {
    const routes: ApiRoutes = {
      'GET /api/auth/me': () => json(200, USER),
      [SHOWTIMES]: () => json(200, []),
    };
    const fetchMock = stubApi(routes);
    const queryClient = renderPage('/movies/3', '/movies/:movieId', <MovieShowtimesPage />);

    expect(await screen.findByText('Chưa có suất chiếu')).toBeInTheDocument();

    routes[SHOWTIMES] = () => json(200, [showtime(7, '2030-01-02T12:00:00Z')]);
    // AdminShowtimePage passes showtime.movieId from the DTO: a number.
    await queryClient.invalidateQueries({ queryKey: ['movie-showtimes', 3] });

    await waitFor(() => expect(screen.getByRole('link', { name: /Phòng 1/ })).toHaveAttribute('href', '/showtimes/7'));
    expect(requestsTo(fetchMock, SHOWTIMES)).toBe(2);
  });

  it('groups by day in Vietnam time', async () => {
    stubApi({
      'GET /api/auth/me': () => json(200, USER),
      // 17:30Z is already the next day (00:30) in Vietnam.
      [SHOWTIMES]: () => json(200, [showtime(7, '2030-01-02T10:00:00Z'), showtime(8, '2030-01-02T17:30:00Z')]),
    });
    renderPage('/movies/3', '/movies/:movieId', <MovieShowtimesPage />);

    const days = await screen.findAllByRole('heading', { level: 2 });
    expect(days.map((day) => day.textContent)).toEqual([
      expect.stringContaining('02/01/2030'),
      expect.stringContaining('03/01/2030'),
    ]);
  });

  it('shows not found without a retry button for an unknown movie', async () => {
    stubApi({
      'GET /api/auth/me': () => json(200, USER),
      [SHOWTIMES]: () => problem(404, 'NOT_FOUND'),
    });
    renderPage('/movies/3', '/movies/:movieId', <MovieShowtimesPage />);

    const main = within(screen.getByRole('main'));
    expect(await main.findByText('Không tìm thấy dữ liệu')).toBeInTheDocument();
    expect(main.getByRole('link', { name: 'Phim' })).toBeInTheDocument();
    expect(main.queryByRole('button', { name: 'Thử lại' })).not.toBeInTheDocument();
  });

  it.each(['abc', '0', '3.5', '99999999999'])('shows the not-found page for the movie id %s', async (id) => {
    const fetchMock = stubApi({ 'GET /api/auth/me': () => json(200, USER) });
    renderPage(`/movies/${id}`, '/movies/:movieId', <MovieShowtimesPage />);

    expect(await screen.findByText('Không tìm thấy trang')).toBeInTheDocument();
    expect(fetchMock.mock.calls.map(([input]) => String(input))).toEqual(['/api/auth/me']);
  });
});
