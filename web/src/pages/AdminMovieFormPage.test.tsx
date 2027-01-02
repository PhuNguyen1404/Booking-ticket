import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { json, problem, renderPage, stubApi, type ApiRoutes } from '../test/renderPage';
import { AdminMovieFormPage } from './AdminMovieFormPage';

const ADMIN = { id: 1, email: 'admin@cinema.local', fullName: 'Admin', role: 'Admin' };
const CREATE = 'POST /api/admin/movies';
const DETAIL = 'GET /api/admin/movies/3';
const UPDATE = 'PUT /api/admin/movies/3';
// The editable fields of the movie below.
const FIELDS = {
  title: 'Phim A',
  originalTitle: 'Movie A',
  releaseYear: 2024,
  director: 'Đạo diễn A',
  imdbRating: 7.5,
  genre: 'Drama',
  durationMinutes: 100,
  ageRating: 'T13',
  description: { tagline: 'Khẩu hiệu A', synopsis: 'Đoạn 1', themes: ['Một', 'Hai'], highlights: ['Hay'] },
  cast: [
    { actorName: 'An', characterName: 'Vai An', characterDescription: '' },
    { actorName: 'Bình', characterName: 'Vai Bình', characterDescription: 'Bạn thân' },
  ],
};
const MOVIE = { id: 3, ...FIELDS, isActive: true, showtimeCount: 0, bookingCount: 0 };

function setupNew(extra: ApiRoutes = {}) {
  const fetchMock = stubApi({ 'GET /api/auth/me': () => json(200, ADMIN), ...extra });
  const queryClient = renderPage('/admin/movies/new', '/admin/movies/new', <AdminMovieFormPage />);
  return { fetchMock, queryClient };
}

function setupEdit(extra: ApiRoutes = {}, id = '3') {
  const fetchMock = stubApi({ 'GET /api/auth/me': () => json(200, ADMIN), [DETAIL]: () => json(200, MOVIE), ...extra });
  const queryClient = renderPage(`/admin/movies/${id}/edit`, '/admin/movies/:movieId/edit', <AdminMovieFormPage />);
  return { fetchMock, queryClient };
}

async function fillRequired() {
  await userEvent.type(screen.getByLabelText('Tên phim'), '  Phim thử  ');
  await userEvent.type(screen.getByLabelText('Thể loại'), 'Drama');
  await userEvent.type(screen.getByLabelText('Thời lượng (phút)'), '100');
  await userEvent.type(screen.getByLabelText('Độ tuổi'), 'T13');
}

function sentBody(fetchMock: ReturnType<typeof stubApi>, method: string) {
  const call = fetchMock.mock.calls.find(([, init]) => init?.method === method)!;
  return JSON.parse(String(call[1]?.body));
}

const save = () => userEvent.click(screen.getByRole('button', { name: 'Lưu' }));

afterEach(() => {
  vi.unstubAllGlobals();
});

describe('AdminMovieFormPage', () => {
  it('marks empty required boxes, including cast rows, without calling the API', async () => {
    const { fetchMock } = setupNew();
    await userEvent.click(await screen.findByRole('button', { name: '+ Thêm diễn viên' }));

    await save();

    for (const label of ['Tên phim', 'Thể loại', 'Thời lượng (phút)', 'Độ tuổi', 'Diễn viên', 'Vai']) {
      expect(screen.getByLabelText(label)).toHaveAccessibleDescription('Bắt buộc');
    }
    expect(screen.getByLabelText('Tên gốc')).not.toHaveAccessibleDescription();
    expect(fetchMock.mock.calls.filter(([, init]) => init?.method === 'POST')).toHaveLength(0);
  });

  it('sends empty optional boxes as null, then invalidates and returns to the list', async () => {
    const { fetchMock, queryClient } = setupNew({ [CREATE]: () => json(201, { ...MOVIE, id: 9 }) });
    const invalidate = vi.spyOn(queryClient, 'invalidateQueries');
    await screen.findByLabelText('Tên phim');
    await fillRequired();

    await save();

    expect(await screen.findByText('Trang khác')).toBeInTheDocument();
    expect(sentBody(fetchMock, 'POST')).toEqual({
      title: 'Phim thử',
      originalTitle: null,
      releaseYear: null,
      director: null,
      imdbRating: null,
      genre: 'Drama',
      durationMinutes: 100,
      ageRating: 'T13',
      description: null,
      cast: [],
    });
    expect(invalidate.mock.calls.map(([filters]) => filters?.queryKey)).toEqual([
      ['admin-movies'],
      ['admin-movie', 9],
      ['movies'],
      ['movie', 9],
      ['admin-showtimes'],
    ]);
  });

  it('splits themes and highlights by line and drops removed cast rows', async () => {
    const { fetchMock } = setupNew({ [CREATE]: () => json(201, MOVIE) });
    await screen.findByLabelText('Tên phim');
    await fillRequired();
    await userEvent.type(screen.getByLabelText('Chủ đề'), ' Một {Enter}{Enter}Hai');
    await userEvent.type(screen.getByLabelText('Điểm IMDb'), '8.5');
    const add = screen.getByRole('button', { name: '+ Thêm diễn viên' });
    await userEvent.click(add);
    await userEvent.click(add);
    const second = within(screen.getByRole('group', { name: 'Diễn viên 2' }));
    await userEvent.type(second.getByLabelText('Diễn viên'), 'Bình');
    await userEvent.type(second.getByLabelText('Vai'), 'Vai Bình');
    await userEvent.click(within(screen.getByRole('group', { name: 'Diễn viên 1' })).getByRole('button', { name: 'Bỏ' }));

    await save();

    await screen.findByText('Trang khác');
    const body = sentBody(fetchMock, 'POST');
    expect(body.imdbRating).toBe(8.5);
    expect(body.description).toEqual({ tagline: null, synopsis: null, themes: ['Một', 'Hai'], highlights: [] });
    expect(body.cast).toEqual([{ actorName: 'Bình', characterName: 'Vai Bình', characterDescription: null }]);
  });

  it('shows server field errors under their boxes and keeps what was typed', async () => {
    setupNew({
      [CREATE]: () =>
        json(400, {
          status: 400,
          code: 'VALIDATION_FAILED',
          errors: {
            durationMinutes: ['Duration is out of range.'],
            'description.synopsis': ['Synopsis is too long.'],
            'cast[0].actorName': ['Actor name is too long.'],
          },
        }),
    });
    await screen.findByLabelText('Tên phim');
    await fillRequired();
    await userEvent.type(screen.getByLabelText('Tóm tắt'), 'Dài');
    await userEvent.click(screen.getByRole('button', { name: '+ Thêm diễn viên' }));
    await userEvent.type(screen.getByLabelText('Diễn viên'), 'An');
    await userEvent.type(screen.getByLabelText('Vai'), 'Vai An');

    await save();

    expect(await within(screen.getByRole('main')).findByRole('alert')).toHaveTextContent('Dữ liệu không hợp lệ');
    expect(screen.getByLabelText('Thời lượng (phút)')).toHaveAccessibleDescription('Duration is out of range.');
    expect(screen.getByLabelText('Tóm tắt')).toHaveAccessibleDescription('Synopsis is too long.');
    expect(screen.getByLabelText('Diễn viên')).toHaveAccessibleDescription('Actor name is too long.');
    expect(screen.getByLabelText('Thời lượng (phút)')).toHaveValue(100);
    expect(screen.getByLabelText('Diễn viên')).toHaveValue('An');
  });

  it('asks for a whole number of minutes and a whole year without calling the API', async () => {
    const { fetchMock } = setupNew({ [CREATE]: () => json(201, MOVIE) });
    await screen.findByLabelText('Tên phim');
    await fillRequired();
    await userEvent.clear(screen.getByLabelText('Thời lượng (phút)'));
    await userEvent.type(screen.getByLabelText('Thời lượng (phút)'), '100.5');
    await userEvent.type(screen.getByLabelText('Năm phát hành'), '2024.5');

    await save();

    expect(screen.getByLabelText('Thời lượng (phút)')).toHaveAccessibleDescription('Phải là số nguyên');
    expect(screen.getByLabelText('Năm phát hành')).toHaveAccessibleDescription('Phải là số nguyên');
    expect(screen.getByLabelText('Thời lượng (phút)')).toHaveValue(100.5);
    expect(fetchMock.mock.calls.filter(([, init]) => init?.method === 'POST')).toHaveLength(0);
  });

  it('locks the save button while the request is on its way', async () => {
    let answer: (response: Response) => void = () => {};
    setupNew({ [CREATE]: () => new Promise<Response>((resolve) => (answer = resolve)) });
    await screen.findByLabelText('Tên phim');
    await fillRequired();

    await save();

    await waitFor(() => expect(screen.getByRole('button', { name: 'Lưu' })).toBeDisabled());
    answer(problem(500, 'INTERNAL_ERROR', true));
    await waitFor(() => expect(screen.getByRole('button', { name: 'Lưu' })).toBeEnabled());
    expect(screen.getByLabelText('Thể loại')).toHaveValue('Drama');
  });

  it('loads the movie into the form and saves it with PUT', async () => {
    const { fetchMock } = setupEdit({ [UPDATE]: () => json(200, MOVIE) });
    const title = await screen.findByLabelText('Tên phim');
    expect(title).toHaveValue('Phim A');
    expect(screen.getByLabelText('Chủ đề')).toHaveValue('Một\nHai');
    await userEvent.clear(title);
    await userEvent.type(title, 'Phim A mới');

    await save();

    expect(await screen.findByText('Trang khác')).toBeInTheDocument();
    expect(sentBody(fetchMock, 'PUT')).toEqual({
      ...FIELDS,
      title: 'Phim A mới',
      cast: [{ ...MOVIE.cast[0], characterDescription: null }, MOVIE.cast[1]],
    });
  });

  it('adds and removes cast rows of a loaded movie and sends the new list with PUT', async () => {
    const { fetchMock } = setupEdit({ [UPDATE]: () => json(200, MOVIE) });
    await screen.findByLabelText('Tên phim');
    expect(screen.getAllByRole('group', { name: /^Diễn viên \d+$/ })).toHaveLength(2);

    await userEvent.click(within(screen.getByRole('group', { name: 'Diễn viên 1' })).getByRole('button', { name: 'Bỏ' }));
    await userEvent.click(screen.getByRole('button', { name: '+ Thêm diễn viên' }));
    const added = within(screen.getByRole('group', { name: 'Diễn viên 2' }));
    await userEvent.type(added.getByLabelText('Diễn viên'), 'Chi');
    await userEvent.type(added.getByLabelText('Vai'), 'Vai Chi');

    await save();

    expect(await screen.findByText('Trang khác')).toBeInTheDocument();
    expect(sentBody(fetchMock, 'PUT').cast).toEqual([
      MOVIE.cast[1],
      { actorName: 'Chi', characterName: 'Vai Chi', characterDescription: null },
    ]);
  });

  it('shows the general error when the change is refused', async () => {
    setupEdit({ [UPDATE]: () => problem(409, 'RESOURCE_IN_USE') });
    await screen.findByLabelText('Tên phim');

    await save();

    expect(await within(screen.getByRole('main')).findByRole('alert')).toBeInTheDocument();
    expect(screen.getByLabelText('Tên phim')).toHaveValue('Phim A');
  });

  it('shows the not-found page for an unknown id', async () => {
    setupEdit({ [DETAIL]: () => problem(404, 'NOT_FOUND') });

    expect(await screen.findByRole('heading', { name: 'Không tìm thấy trang' })).toBeInTheDocument();
  });

  it('shows the not-found page for a malformed id without asking the API', async () => {
    const { fetchMock } = setupEdit({}, 'abc');

    expect(await screen.findByRole('heading', { name: 'Không tìm thấy trang' })).toBeInTheDocument();
    expect(fetchMock.mock.calls.map(([input]) => String(input))).toEqual(['/api/auth/me']);
  });
});
