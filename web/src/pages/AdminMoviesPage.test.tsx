import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { ApiError } from '../api/client';
import { errorMessage } from '../lib/errorMessages';
import { json, problem, renderPage, requestsTo, stubApi, type ApiRoutes } from '../test/renderPage';
import { AdminMoviesPage } from './AdminMoviesPage';

const ADMIN = { id: 1, email: 'admin@cinema.local', fullName: 'Admin', role: 'Admin' };
const LIST = 'GET /api/admin/movies?page=1&pageSize=50';
const SHOWN = {
  id: 3,
  title: 'Phim A',
  genre: 'Drama',
  durationMinutes: 100,
  ageRating: 'P',
  releaseYear: 2024,
  isActive: true,
  showtimeCount: 4,
  bookingCount: 7,
};
const HIDDEN = { ...SHOWN, id: 5, title: 'Phim B', isActive: false, showtimeCount: 0, bookingCount: 0 };

function listOf(items: unknown[], totalCount = items.length, page = 1) {
  return () => json(200, { items, page, pageSize: 50, totalCount });
}

function setup(extra: ApiRoutes = {}, url = '/admin/movies') {
  const routes: ApiRoutes = {
    'GET /api/auth/me': () => json(200, ADMIN),
    [LIST]: listOf([SHOWN, HIDDEN]),
    ...extra,
  };
  const fetchMock = stubApi(routes);
  const queryClient = renderPage(url, '/admin/movies', <AdminMoviesPage />);
  return { routes, fetchMock, queryClient, main: within(screen.getByRole('main')) };
}

async function rowOf(title: string) {
  return within((await screen.findByRole('cell', { name: title })).closest('tr')!);
}

afterEach(() => {
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
});

describe('AdminMoviesPage', () => {
  it('lists every movie with its counts, marks the hidden one and links to the forms', async () => {
    const { main } = setup();

    const shown = await rowOf('Phim A');
    expect(shown.getByRole('cell', { name: '100 phút' })).toBeInTheDocument();
    expect(shown.getByRole('cell', { name: '4' })).toBeInTheDocument();
    expect(shown.getByRole('cell', { name: '7' })).toBeInTheDocument();
    expect(shown.queryByText('Đang ẩn')).not.toBeInTheDocument();
    expect(shown.getByRole('link', { name: 'Sửa' })).toHaveAttribute('href', '/admin/movies/3/edit');
    expect((await rowOf('Phim B')).getByText('Đang ẩn')).toBeInTheDocument();
    expect(main.getByRole('link', { name: '+ Thêm phim' })).toHaveAttribute('href', '/admin/movies/new');
    expect(main.getByRole('navigation', { name: 'Quản trị' })).toBeInTheDocument();
    expect(main.getAllByRole('columnheader').map((cell) => cell.textContent)).toEqual([
      'Tên phim',
      'Thể loại',
      'Thời lượng',
      'Suất',
      'Booking',
      'Trạng thái',
      'Thao tác',
    ]);
  });

  it('hides a movie, then reloads the list', async () => {
    const put = 'PUT /api/admin/movies/3/visibility';
    const { routes, fetchMock } = setup({ [put]: () => new Response(null, { status: 204 }) });
    const row = await rowOf('Phim A');
    routes[LIST] = listOf([{ ...SHOWN, isActive: false }]);

    await userEvent.click(row.getByRole('button', { name: 'Ẩn' }));

    expect(await screen.findByRole('button', { name: 'Hiện' })).toBeInTheDocument();
    const call = fetchMock.mock.calls.find(([, init]) => init?.method === 'PUT')!;
    expect(JSON.parse(String(call[1]?.body))).toEqual({ isActive: false });
  });

  it('refreshes the showtime list too, since it shows the movie and whether it is hidden', async () => {
    const put = 'PUT /api/admin/movies/3/visibility';
    const { queryClient } = setup({ [put]: () => new Response(null, { status: 204 }) });
    const invalidate = vi.spyOn(queryClient, 'invalidateQueries');

    await userEvent.click((await rowOf('Phim A')).getByRole('button', { name: 'Ẩn' }));

    await waitFor(() =>
      expect(invalidate.mock.calls.map(([filters]) => filters?.queryKey)).toContainEqual(['admin-showtimes']),
    );
  });

  it('shows a hidden movie again', async () => {
    const put = 'PUT /api/admin/movies/5/visibility';
    const { fetchMock } = setup({ [put]: () => new Response(null, { status: 204 }) });

    await userEvent.click((await rowOf('Phim B')).getByRole('button', { name: 'Hiện' }));

    await waitFor(() => expect(requestsTo(fetchMock, put)).toBe(1));
    const call = fetchMock.mock.calls.find(([, init]) => init?.method === 'PUT')!;
    expect(JSON.parse(String(call[1]?.body))).toEqual({ isActive: true });
  });

  it('does not call the API when the delete is not confirmed', async () => {
    const confirm = vi.spyOn(window, 'confirm').mockReturnValue(false);
    const { fetchMock } = setup();

    await userEvent.click((await rowOf('Phim A')).getByRole('button', { name: 'Xóa' }));

    expect(confirm).toHaveBeenCalledWith('Xóa phim "Phim A"?');
    expect(fetchMock.mock.calls.filter(([, init]) => init?.method === 'DELETE')).toHaveLength(0);
  });

  it('deletes after confirmation and reloads the list', async () => {
    vi.spyOn(window, 'confirm').mockReturnValue(true);
    const remove = 'DELETE /api/admin/movies/3';
    const { routes, fetchMock } = setup({ [remove]: () => new Response(null, { status: 204 }) });
    const row = await rowOf('Phim A');
    routes[LIST] = listOf([HIDDEN]);

    await userEvent.click(row.getByRole('button', { name: 'Xóa' }));

    await waitFor(() => expect(screen.queryByRole('cell', { name: 'Phim A' })).not.toBeInTheDocument());
    expect(requestsTo(fetchMock, remove)).toBe(1);
  });

  it('shows why a movie could not be deleted and keeps the row', async () => {
    vi.spyOn(window, 'confirm').mockReturnValue(true);
    const { main } = setup({ 'DELETE /api/admin/movies/3': () => problem(409, 'RESOURCE_IN_USE') });

    await userEvent.click((await rowOf('Phim A')).getByRole('button', { name: 'Xóa' }));

    const expected = errorMessage(
      new ApiError({ code: 'RESOURCE_IN_USE', status: 409, retryable: false, message: 'x' }),
    );
    expect(await main.findByRole('alert')).toHaveTextContent(expected);
    expect(screen.getByRole('cell', { name: 'Phim A' })).toBeInTheDocument();
  });

  it('pages by the total count', async () => {
    const second = 'GET /api/admin/movies?page=2&pageSize=50';
    const { main } = setup({ [LIST]: listOf([SHOWN], 51), [second]: listOf([HIDDEN], 51, 2) });

    await userEvent.click(await main.findByRole('link', { name: 'Trang sau' }));

    expect(await screen.findByRole('cell', { name: 'Phim B' })).toBeInTheDocument();
    expect(main.queryByRole('link', { name: 'Trang sau' })).not.toBeInTheDocument();
    expect(main.getByRole('link', { name: 'Trang trước' })).toBeInTheDocument();
  });

  it('says so when there is no movie', async () => {
    setup({ [LIST]: listOf([]) });

    expect(await screen.findByRole('cell', { name: 'Chưa có phim nào' })).toBeInTheDocument();
  });

  it('offers a retry when the list cannot be loaded', async () => {
    const { routes, main } = setup({ [LIST]: () => problem(500, 'INTERNAL_ERROR', true) });
    const retry = await main.findByRole('button', { name: 'Thử lại' });
    routes[LIST] = listOf([SHOWN]);

    await userEvent.click(retry);

    expect(await screen.findByRole('cell', { name: 'Phim A' })).toBeInTheDocument();
  });
});
