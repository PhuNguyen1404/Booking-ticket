import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { ApiError } from '../api/client';
import { errorMessage } from '../lib/errorMessages';
import { json, problem, renderPage, requestsTo, stubApi, type ApiRoutes } from '../test/renderPage';
import { AdminShowtimePage } from './AdminShowtimePage';

const ADMIN = { id: 1, email: 'admin@cinema.local', fullName: 'Admin', role: 'Admin' };
const AUDITORIUMS = 'GET /api/admin/auditoriums';
const MOVIES = 'GET /api/admin/movies?page=1&pageSize=50';
const MOVIE = {
  id: 3,
  title: 'Phim A',
  genre: 'Drama',
  durationMinutes: 100,
  ageRating: 'P',
  releaseYear: null,
  isActive: true,
  showtimeCount: 0,
  bookingCount: 0,
};

const SHOWTIMES = 'GET /api/admin/showtimes?page=1&pageSize=50';
const UPDATE = 'PUT /api/admin/showtimes/7';
// Built from local parts, so that the expected input value holds in any time zone.
const STARTS_AT = new Date(2030, 0, 5, 9, 7).toISOString();
const SHOWTIME = {
  id: 7,
  movieId: 3,
  movieTitle: 'Phim A',
  auditoriumId: 2,
  auditoriumName: 'Phòng 2',
  startsAt: STARTS_AT,
  endsAt: new Date(2030, 0, 5, 10, 47).toISOString(),
  basePriceVnd: 120000,
  isActive: true,
  movieIsActive: true,
  bookingCount: 0,
  soldSeatCount: 0,
};

function listOf(items: unknown[]) {
  return () => json(200, { items, page: 1, pageSize: 50, totalCount: items.length });
}

function setupEdit(extra: ApiRoutes = {}, url = '/admin/showtimes/7/edit') {
  const routes: ApiRoutes = {
    'GET /api/auth/me': () => json(200, ADMIN),
    [AUDITORIUMS]: () =>
      json(200, [
        { id: 1, name: 'Phòng 1', seatCount: 80 },
        { id: 2, name: 'Phòng 2', seatCount: 60 },
      ]),
    [MOVIES]: listOf([MOVIE]),
    [SHOWTIMES]: listOf([{ ...SHOWTIME, id: 6, basePriceVnd: 50000 }, SHOWTIME]),
    ...extra,
  };
  const fetchMock = stubApi(routes);
  const queryClient = renderPage(url, '/admin/showtimes/:showtimeId/edit', <AdminShowtimePage />);
  return { routes, fetchMock, queryClient, main: within(screen.getByRole('main')) };
}

afterEach(() => {
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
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

  it('creates a showtime, stays on the form and refreshes both lists', async () => {
    const create = 'POST /api/admin/showtimes';
    const fetchMock = stubApi({
      'GET /api/auth/me': () => json(200, ADMIN),
      [AUDITORIUMS]: () => json(200, [{ id: 1, name: 'Phòng 1', seatCount: 80 }]),
      [MOVIES]: listOf([MOVIE]),
      [create]: () => json(201, { ...SHOWTIME, seatCount: 80 }),
    });
    const queryClient = renderPage('/admin/showtimes/new', '/admin/showtimes/new', <AdminShowtimePage />);
    const invalidate = vi.spyOn(queryClient, 'invalidateQueries');

    await userEvent.selectOptions(await screen.findByLabelText('Phim'), 'Phim A');
    await userEvent.selectOptions(screen.getByLabelText('Phòng'), '1');
    await userEvent.type(screen.getByLabelText('Giờ bắt đầu'), '2030-01-05T09:07');
    await userEvent.click(screen.getByRole('button', { name: 'Tạo suất chiếu' }));

    expect(await screen.findByRole('status')).toHaveTextContent('80 ghế');
    expect(screen.getByLabelText('Giờ bắt đầu')).toHaveValue('');
    expect(screen.getByRole('navigation', { name: 'Quản trị' })).toBeInTheDocument();
    expect(requestsTo(fetchMock, create)).toBe(1);
    expect(invalidate).toHaveBeenCalledWith({ queryKey: ['admin-showtimes'] });
    expect(invalidate).toHaveBeenCalledWith({ queryKey: ['movie-showtimes'] });
  });

  it('fills the edit form with the showtime, its start in local time', async () => {
    const { main } = setupEdit();

    expect(await screen.findByRole('heading', { name: 'Sửa suất chiếu' })).toBeInTheDocument();
    expect(await screen.findByLabelText('Phim')).toHaveValue('3');
    expect(screen.getByLabelText('Phòng')).toHaveValue('2');
    expect(screen.getByLabelText('Giờ bắt đầu')).toHaveValue('2030-01-05T09:07');
    expect(screen.getByLabelText('Giá gốc (₫)')).toHaveValue(120000);
    expect(main.getByRole('navigation', { name: 'Quản trị' })).toBeInTheDocument();
  });

  it('keeps the movie of the showtime when the movie list does not hold it', async () => {
    setupEdit({ [MOVIES]: listOf([]) });

    expect(await screen.findByLabelText('Phim')).toHaveValue('3');
    expect(screen.getByRole('option', { name: 'Phim A' })).toBeInTheDocument();
  });

  it('saves with PUT, refreshes both lists and goes back to the list', async () => {
    const { fetchMock, queryClient } = setupEdit({ [UPDATE]: () => json(200, { ...SHOWTIME, seatCount: 60 }) });
    const invalidate = vi.spyOn(queryClient, 'invalidateQueries');

    await userEvent.selectOptions(await screen.findByLabelText('Phòng'), '1');
    await userEvent.click(screen.getByRole('button', { name: 'Lưu' }));

    expect(await screen.findByText('Trang khác')).toBeInTheDocument();
    const call = fetchMock.mock.calls.find(([, init]) => init?.method === 'PUT')!;
    expect(JSON.parse(String(call[1]?.body))).toEqual({
      movieId: 3,
      auditoriumId: 1,
      startsAt: STARTS_AT,
      basePriceVnd: 120000,
    });
    expect(invalidate).toHaveBeenCalledWith({ queryKey: ['admin-showtimes'] });
    expect(invalidate).toHaveBeenCalledWith({ queryKey: ['movie-showtimes'] });
  });

  it('shows why the showtime could not be saved and keeps what was typed', async () => {
    const { main } = setupEdit({ [UPDATE]: () => problem(409, 'RESOURCE_IN_USE') });

    await userEvent.selectOptions(await screen.findByLabelText('Phòng'), '1');
    await userEvent.click(screen.getByRole('button', { name: 'Lưu' }));

    const expected = errorMessage(
      new ApiError({ code: 'RESOURCE_IN_USE', status: 409, retryable: false, message: 'x' }),
    );
    expect(await main.findByRole('alert')).toHaveTextContent(expected);
    expect(screen.getByLabelText('Phòng')).toHaveValue('1');
  });

  it('shows the not found page for a showtime that is not in the list', async () => {
    setupEdit({ [SHOWTIMES]: listOf([{ ...SHOWTIME, id: 6 }]) });

    expect(await screen.findByRole('heading', { name: 'Không tìm thấy trang' })).toBeInTheDocument();
    expect(screen.queryByLabelText('Phim')).not.toBeInTheDocument();
  });

  it('shows the not found page for an id that is not a number, without asking for the list', async () => {
    const { fetchMock } = setupEdit({}, '/admin/showtimes/abc/edit');

    expect(await screen.findByRole('heading', { name: 'Không tìm thấy trang' })).toBeInTheDocument();
    expect(requestsTo(fetchMock, SHOWTIMES)).toBe(0);
  });

  it('offers a retry when the showtime cannot be loaded', async () => {
    const { routes, main } = setupEdit({ [SHOWTIMES]: () => problem(500, 'INTERNAL_ERROR', true) });
    const retry = await main.findByRole('button', { name: 'Thử lại' });
    routes[SHOWTIMES] = listOf([SHOWTIME]);

    await userEvent.click(retry);

    expect(await screen.findByLabelText('Giờ bắt đầu')).toHaveValue('2030-01-05T09:07');
  });
});
