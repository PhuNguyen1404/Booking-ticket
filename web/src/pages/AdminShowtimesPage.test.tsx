import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { ApiError } from '../api/client';
import { errorMessage } from '../lib/errorMessages';
import { formatDateTime, formatVnd } from '../lib/format';
import { json, problem, renderPage, requestsTo, stubApi, type ApiRoutes } from '../test/renderPage';
import { AdminShowtimesPage } from './AdminShowtimesPage';

const ADMIN = { id: 1, email: 'admin@cinema.local', fullName: 'Admin', role: 'Admin' };
const MOVIES = 'GET /api/admin/movies?page=1&pageSize=50';
const LIST = 'GET /api/admin/showtimes?page=1&pageSize=50';
const FILTERED = 'GET /api/admin/showtimes?movieId=3&page=1&pageSize=50';
const FREE = {
  id: 7,
  movieId: 3,
  movieTitle: 'Phim A',
  auditoriumId: 1,
  auditoriumName: 'Phòng 1',
  startsAt: '2030-01-15T13:00:00Z',
  endsAt: '2030-01-15T14:40:00Z',
  basePriceVnd: 90000,
  isActive: true,
  movieIsActive: true,
  bookingCount: 0,
  soldSeatCount: 0,
};
const BOOKED = { ...FREE, id: 8, movieId: 5, movieTitle: 'Phim B', bookingCount: 2, soldSeatCount: 3 };

function listOf(items: unknown[], totalCount = items.length, page = 1) {
  return () => json(200, { items, page, pageSize: 50, totalCount });
}

function setup(extra: ApiRoutes = {}, url = '/admin/showtimes') {
  const routes: ApiRoutes = {
    'GET /api/auth/me': () => json(200, ADMIN),
    [MOVIES]: listOf([
      { id: 3, title: 'Phim A' },
      { id: 5, title: 'Phim B' },
    ]),
    [LIST]: listOf([FREE, BOOKED]),
    ...extra,
  };
  const fetchMock = stubApi(routes);
  const queryClient = renderPage(url, '/admin/showtimes', <AdminShowtimesPage />);
  return { routes, fetchMock, queryClient, main: within(screen.getByRole('main')) };
}

async function rowOf(title: string) {
  return within((await screen.findByRole('cell', { name: title })).closest('tr')!);
}

function conflictMessage() {
  return errorMessage(new ApiError({ code: 'RESOURCE_IN_USE', status: 409, retryable: false, message: 'x' }));
}

afterEach(() => {
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
});

describe('AdminShowtimesPage', () => {
  it('lists the showtimes and locks edit and delete on a booked one', async () => {
    const { main } = setup();

    const free = await rowOf('Phim A');
    expect(free.getByRole('link', { name: 'Sửa' })).toHaveAttribute('href', '/admin/showtimes/7/edit');
    expect(free.getByRole('button', { name: 'Xóa' })).toBeEnabled();
    expect(free.queryByText('Đã có vé')).not.toBeInTheDocument();
    expect(free.getByRole('cell', { name: formatDateTime(FREE.startsAt) })).toBeInTheDocument();
    // The matcher folds the no-break space of the currency format into a plain one.
    expect(free.getByText(formatVnd(90000).replace(/\s/g, ' '))).toBeInTheDocument();

    const booked = await rowOf('Phim B');
    expect(booked.queryByRole('link', { name: 'Sửa' })).not.toBeInTheDocument();
    expect(booked.getByRole('button', { name: 'Sửa' })).toBeDisabled();
    expect(booked.getByRole('button', { name: 'Xóa' })).toBeDisabled();
    expect(booked.getByRole('button', { name: 'Ẩn' })).toBeEnabled();
    expect(booked.getByText('Đã có vé')).toBeInTheDocument();
    expect(booked.getByRole('cell', { name: '3' })).toBeInTheDocument();

    expect(main.getByRole('navigation', { name: 'Quản trị' })).toBeInTheDocument();
    expect(main.getByRole('link', { name: '+ Tạo suất chiếu' })).toHaveAttribute('href', '/admin/showtimes/new');
    expect(main.getAllByRole('columnheader').map((cell) => cell.textContent)).toEqual([
      'Phim',
      'Phòng',
      'Bắt đầu',
      'Giá gốc',
      'Đã bán',
      'Trạng thái',
      'Thao tác',
    ]);
  });

  it('marks a showtime as hidden when it or its movie is hidden', async () => {
    setup({
      [LIST]: listOf([
        { ...FREE, isActive: false },
        { ...BOOKED, movieIsActive: false },
        { ...FREE, id: 9, movieTitle: 'Phim C' },
      ]),
    });

    const own = await rowOf('Phim A');
    expect(own.getByText('Đang ẩn')).toBeInTheDocument();
    expect(own.getByRole('button', { name: 'Hiện' })).toBeInTheDocument();
    const byMovie = await rowOf('Phim B');
    expect(byMovie.getByText('Đang ẩn')).toBeInTheDocument();
    expect(byMovie.getByRole('button', { name: 'Ẩn' })).toBeInTheDocument();
    expect((await rowOf('Phim C')).queryByText('Đang ẩn')).not.toBeInTheDocument();
  });

  it('filters by movie, starting again from the first page', async () => {
    const second = 'GET /api/admin/showtimes?page=2&pageSize=50';
    const { fetchMock, queryClient } = setup(
      { [second]: listOf([BOOKED], 51, 2), [FILTERED]: listOf([FREE]) },
      '/admin/showtimes?page=2',
    );
    await screen.findByRole('cell', { name: 'Phim B' });
    await screen.findByRole('option', { name: 'Phim A' });

    await userEvent.selectOptions(screen.getByLabelText('Phim'), 'Phim A');

    expect(await screen.findByRole('cell', { name: 'Phim A' })).toBeInTheDocument();
    expect(requestsTo(fetchMock, FILTERED)).toBe(1);
    expect(queryClient.getQueryData(['admin-showtimes', 3, 1])).toBeDefined();
    expect(screen.getByLabelText('Phim')).toHaveValue('3');

    await userEvent.selectOptions(screen.getByLabelText('Phim'), 'Tất cả');

    await waitFor(() => expect(requestsTo(fetchMock, LIST)).toBe(1));
  });

  it('keeps the filter when turning pages', async () => {
    const next = 'GET /api/admin/showtimes?movieId=3&page=2&pageSize=50';
    const { main, fetchMock } = setup(
      { [FILTERED]: listOf([FREE], 51), [next]: listOf([{ ...FREE, id: 9, movieTitle: 'Phim C' }], 51, 2) },
      '/admin/showtimes?movieId=3',
    );

    await userEvent.click(await main.findByRole('link', { name: 'Trang sau' }));

    expect(await screen.findByRole('cell', { name: 'Phim C' })).toBeInTheDocument();
    expect(requestsTo(fetchMock, next)).toBe(1);
    expect(main.queryByRole('link', { name: 'Trang sau' })).not.toBeInTheDocument();
    expect(main.getByRole('link', { name: 'Trang trước' })).toBeInTheDocument();
  });

  it.each([
    { from: FREE, label: 'Ẩn', isActive: false },
    { from: { ...FREE, isActive: false }, label: 'Hiện', isActive: true },
  ])('sends the new visibility on "$label" and refreshes both lists', async ({ from, label, isActive }) => {
    const put = 'PUT /api/admin/showtimes/7/visibility';
    const { fetchMock, queryClient } = setup({
      [LIST]: listOf([from]),
      [put]: () => new Response(null, { status: 204 }),
    });
    const invalidate = vi.spyOn(queryClient, 'invalidateQueries');

    await userEvent.click((await rowOf('Phim A')).getByRole('button', { name: label }));

    await waitFor(() => expect(requestsTo(fetchMock, LIST)).toBe(2));
    const call = fetchMock.mock.calls.find(([, init]) => init?.method === 'PUT')!;
    expect(JSON.parse(String(call[1]?.body))).toEqual({ isActive });
    expect(invalidate).toHaveBeenCalledWith({ queryKey: ['admin-showtimes'] });
    expect(invalidate).toHaveBeenCalledWith({ queryKey: ['movie-showtimes'] });
  });

  it('does not call the API when the delete is not confirmed', async () => {
    const confirm = vi.spyOn(window, 'confirm').mockReturnValue(false);
    const { fetchMock } = setup();

    await userEvent.click((await rowOf('Phim A')).getByRole('button', { name: 'Xóa' }));

    expect(confirm).toHaveBeenCalledWith(`Xóa suất chiếu "Phim A" lúc ${formatDateTime(FREE.startsAt)}?`);
    expect(fetchMock.mock.calls.filter(([, init]) => init?.method === 'DELETE')).toHaveLength(0);
  });

  it('deletes after confirmation and reloads the list', async () => {
    vi.spyOn(window, 'confirm').mockReturnValue(true);
    const remove = 'DELETE /api/admin/showtimes/7';
    const { routes, fetchMock } = setup({ [remove]: () => new Response(null, { status: 204 }) });
    const row = await rowOf('Phim A');
    routes[LIST] = listOf([BOOKED]);

    await userEvent.click(row.getByRole('button', { name: 'Xóa' }));

    await waitFor(() => expect(screen.queryByRole('cell', { name: 'Phim A' })).not.toBeInTheDocument());
    expect(requestsTo(fetchMock, remove)).toBe(1);
  });

  it('shows why a showtime could not be deleted and reloads the list', async () => {
    vi.spyOn(window, 'confirm').mockReturnValue(true);
    const { main, fetchMock } = setup({ 'DELETE /api/admin/showtimes/7': () => problem(409, 'RESOURCE_IN_USE') });

    await userEvent.click((await rowOf('Phim A')).getByRole('button', { name: 'Xóa' }));

    expect(await main.findByRole('alert')).toHaveTextContent(conflictMessage());
    expect(screen.getByRole('cell', { name: 'Phim A' })).toBeInTheDocument();
    await waitFor(() => expect(requestsTo(fetchMock, LIST)).toBe(2));
  });

  it('says so when there is no showtime', async () => {
    setup({ [LIST]: listOf([]) });

    expect(await screen.findByRole('cell', { name: 'Chưa có suất chiếu nào' })).toBeInTheDocument();
  });

  it('offers a retry when the list cannot be loaded', async () => {
    const { routes, main } = setup({ [LIST]: () => problem(500, 'INTERNAL_ERROR', true) });
    const retry = await main.findByRole('button', { name: 'Thử lại' });
    routes[LIST] = listOf([FREE]);

    await userEvent.click(retry);

    expect(await screen.findByRole('cell', { name: 'Phim A' })).toBeInTheDocument();
  });

  it('offers a retry when the movie filter cannot be loaded', async () => {
    const { routes, main } = setup({ [MOVIES]: () => problem(500, 'INTERNAL_ERROR', true) });
    const retry = await main.findByRole('button', { name: 'Thử lại' });
    routes[MOVIES] = listOf([{ id: 3, title: 'Phim A' }]);

    await userEvent.click(retry);

    expect(await screen.findByRole('option', { name: 'Phim A' })).toBeInTheDocument();
    expect(main.queryByRole('alert')).not.toBeInTheDocument();
  });
});
