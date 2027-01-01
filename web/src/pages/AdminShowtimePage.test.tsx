import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { json, problem, renderPage, stubApi, type ApiRoutes } from '../test/renderPage';
import { AdminShowtimePage } from './AdminShowtimePage';

const ADMIN = { id: 1, email: 'admin@cinema.local', fullName: 'Admin', role: 'Admin' };
const AUDITORIUMS = 'GET /api/admin/auditoriums';
const MOVIES = 'GET /api/movies?page=1&pageSize=50';
const MOVIE = {
  id: 3,
  title: 'Phim A',
  description: null,
  genre: 'Drama',
  durationMinutes: 100,
  ageRating: 'P',
  originalTitle: null,
  releaseYear: null,
  imdbRating: null,
};

afterEach(() => {
  vi.unstubAllGlobals();
});

describe('AdminShowtimePage', () => {
  it('keeps the form and what was chosen when a background refetch fails', async () => {
    const routes: ApiRoutes = {
      'GET /api/auth/me': () => json(200, ADMIN),
      [AUDITORIUMS]: () => json(200, [{ id: 1, name: 'Phòng 1', seatCount: 80 }]),
      [MOVIES]: () => json(200, { items: [MOVIE], page: 1, pageSize: 50, totalCount: 1 }),
    };
    stubApi(routes);
    const queryClient = renderPage('/admin/showtimes/new', '/admin/showtimes/new', <AdminShowtimePage />);

    await userEvent.selectOptions(await screen.findByLabelText('Phim'), 'Phim A');

    routes[MOVIES] = () => problem(500, 'INTERNAL_ERROR', true);
    await queryClient.refetchQueries({ queryKey: ['admin-movies'] });

    const main = within(screen.getByRole('main'));
    const alert = await main.findByRole('alert');
    expect(alert).toHaveTextContent('Máy chủ gặp lỗi, vui lòng thử lại');
    expect(main.queryByText('Không tải được dữ liệu')).not.toBeInTheDocument();
    expect(screen.getByLabelText('Phim')).toHaveValue('3');

    routes[MOVIES] = () => json(200, { items: [MOVIE], page: 1, pageSize: 50, totalCount: 1 });
    await userEvent.click(within(alert).getByRole('button', { name: 'Thử lại' }));

    await waitFor(() => expect(main.queryByRole('alert')).not.toBeInTheDocument());
    expect(screen.getByLabelText('Phim')).toHaveValue('3');
  });

  it('shows the error state with retry when the lists never loaded', async () => {
    stubApi({
      'GET /api/auth/me': () => json(200, ADMIN),
      [AUDITORIUMS]: () => problem(500, 'INTERNAL_ERROR', true),
      [MOVIES]: () => json(200, { items: [MOVIE], page: 1, pageSize: 50, totalCount: 1 }),
    });
    renderPage('/admin/showtimes/new', '/admin/showtimes/new', <AdminShowtimePage />);

    const main = within(screen.getByRole('main'));
    expect(await main.findByText('Không tải được dữ liệu')).toBeInTheDocument();
    expect(main.getByRole('button', { name: 'Thử lại' })).toBeInTheDocument();
    expect(screen.queryByLabelText('Phim')).not.toBeInTheDocument();
  });
});
