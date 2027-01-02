import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { ApiError } from '../api/client';
import { errorMessage } from '../lib/errorMessages';
import { formatVnd } from '../lib/format';
import { json, problem, renderPage, requestsTo, stubApi, type ApiRoutes } from '../test/renderPage';
import { AdminCombosPage } from './AdminCombosPage';

const ADMIN = { id: 1, email: 'admin@cinema.local', fullName: 'Admin', role: 'Admin' };
const LIST = 'GET /api/admin/combos?page=1&pageSize=50';
const CREATE = 'POST /api/admin/combos';
const UPDATE = 'PUT /api/admin/combos/3';
const SHOWN = {
  id: 3,
  name: 'Combo A',
  description: '1 bắp, 1 nước',
  priceVnd: 79000,
  imageUrl: 'https://img.example/a.png',
  isActive: true,
  soldQuantity: 12,
};
const HIDDEN = {
  ...SHOWN,
  id: 5,
  name: 'Combo B',
  description: null,
  imageUrl: null,
  isActive: false,
  soldQuantity: 0,
};

function listOf(items: unknown[], totalCount = items.length, page = 1) {
  return () => json(200, { items, page, pageSize: 50, totalCount });
}

function setup(extra: ApiRoutes = {}) {
  const routes: ApiRoutes = {
    'GET /api/auth/me': () => json(200, ADMIN),
    [LIST]: listOf([SHOWN, HIDDEN]),
    ...extra,
  };
  const fetchMock = stubApi(routes);
  const queryClient = renderPage('/admin/combos', '/admin/combos', <AdminCombosPage />);
  return { routes, fetchMock, queryClient, main: within(screen.getByRole('main')) };
}

async function rowOf(name: string) {
  return within((await screen.findByRole('cell', { name })).closest('tr')!);
}

function bodyOf(fetchMock: ReturnType<typeof stubApi>, method: string) {
  const call = fetchMock.mock.calls.find(([, init]) => init?.method === method)!;
  return JSON.parse(String(call[1]?.body));
}

async function fill(label: string, value: string) {
  const input = screen.getByLabelText(label);
  await userEvent.clear(input);
  await userEvent.type(input, value);
}

function invalidatedKeys(invalidate: { mock: { calls: unknown[][] } }) {
  return invalidate.mock.calls.map(([filters]) => (filters as { queryKey?: unknown }).queryKey);
}

afterEach(() => {
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
});

describe('AdminCombosPage', () => {
  it('lists every combo with price, sold quantity and state, without loading images', async () => {
    const { main } = setup();

    const shown = await rowOf('Combo A');
    expect(shown.getAllByRole('cell').map((cell) => cell.textContent)).toContain(formatVnd(79000));
    expect(shown.getByRole('cell', { name: '12' })).toBeInTheDocument();
    expect(shown.getByRole('cell', { name: 'Đang bán' })).toBeInTheDocument();
    expect(shown.getByText('https://img.example/a.png')).toBeInTheDocument();
    expect((await rowOf('Combo B')).getByRole('cell', { name: 'Đang ẩn' })).toBeInTheDocument();
    expect(main.queryByRole('img')).not.toBeInTheDocument();
    expect(main.getByRole('link', { name: 'Combo' })).toHaveAttribute('href', '/admin/combos');
    expect(main.getAllByRole('columnheader').map((cell) => cell.textContent)).toEqual([
      'Tên',
      'Mô tả',
      'Giá',
      'Đã bán',
      'Trạng thái',
      'Thao tác',
    ]);
  });

  it('creates a combo, clears the form and refreshes the admin and public lists', async () => {
    const { routes, fetchMock, queryClient } = setup({ [CREATE]: () => json(201, SHOWN) });
    await rowOf('Combo A');
    routes[LIST] = listOf([SHOWN, HIDDEN, { ...SHOWN, id: 9, name: 'Combo C' }]);
    const invalidate = vi.spyOn(queryClient, 'invalidateQueries');

    await fill('Tên', '  Combo C ');
    await fill('Giá (VND)', '99000');
    await userEvent.click(screen.getByRole('button', { name: 'Thêm combo' }));

    expect(await screen.findByRole('cell', { name: 'Combo C' })).toBeInTheDocument();
    expect(bodyOf(fetchMock, 'POST')).toEqual({ name: 'Combo C', description: null, priceVnd: 99000, imageUrl: null });
    expect(screen.getByLabelText('Tên')).toHaveValue('');
    expect(screen.getByLabelText('Giá (VND)')).toHaveValue(null);
    expect(invalidatedKeys(invalidate)).toContainEqual(['admin-combos']);
    expect(invalidatedKeys(invalidate)).toContainEqual(['combos']);
  });

  it('asks for the required fields without calling the API', async () => {
    const { fetchMock } = setup();
    await rowOf('Combo A');

    await userEvent.click(screen.getByRole('button', { name: 'Thêm combo' }));

    expect(screen.getByLabelText('Tên')).toHaveAccessibleDescription('Bắt buộc');
    expect(screen.getByLabelText('Giá (VND)')).toHaveAccessibleDescription('Bắt buộc');
    expect(requestsTo(fetchMock, CREATE)).toBe(0);
  });

  it('shows server field errors under the inputs and keeps what was typed', async () => {
    const errors = { Name: ['Tên đã tồn tại'], PriceVnd: ['Giá ngoài khoảng'], ImageUrl: ['Chỉ nhận https'] };
    setup({ [CREATE]: () => json(400, { code: 'VALIDATION_FAILED', errors }) });
    await rowOf('Combo A');

    await fill('Tên', 'Combo A');
    await fill('Giá (VND)', '5');
    await fill('Ảnh (URL https)', 'http://x');
    await userEvent.click(screen.getByRole('button', { name: 'Thêm combo' }));

    await waitFor(() => expect(screen.getByLabelText('Tên')).toHaveAccessibleDescription('Tên đã tồn tại'));
    expect(screen.getByLabelText('Giá (VND)')).toHaveAccessibleDescription('Giá ngoài khoảng');
    expect(screen.getByLabelText('Ảnh (URL https)')).toHaveAccessibleDescription('Chỉ nhận https');
    expect(screen.getByLabelText('Tên')).toHaveValue('Combo A');
    expect(screen.getByLabelText('Giá (VND)')).toHaveValue(5);
    expect(screen.getByLabelText('Ảnh (URL https)')).toHaveValue('http://x');
    expect(screen.getByRole('button', { name: 'Thêm combo' })).toBeEnabled();
  });

  it('locks the button while the combo is being sent', async () => {
    let answer!: (response: Response) => void;
    const { fetchMock } = setup({ [CREATE]: () => new Promise<Response>((resolve) => (answer = resolve)) });
    await rowOf('Combo A');

    await fill('Tên', 'Combo C');
    await fill('Giá (VND)', '99000');
    const submit = screen.getByRole('button', { name: 'Thêm combo' });
    await userEvent.click(submit);

    expect(submit).toBeDisabled();
    await userEvent.type(screen.getByLabelText('Tên'), '{Enter}');
    expect(requestsTo(fetchMock, CREATE)).toBe(1);
    answer(json(201, SHOWN));
    await waitFor(() => expect(submit).toBeEnabled());
  });

  it('fills the form from a row and saves it with PUT', async () => {
    const { fetchMock } = setup({ [UPDATE]: () => json(200, SHOWN) });

    await userEvent.click((await rowOf('Combo A')).getByRole('button', { name: 'Sửa' }));

    expect(screen.getByLabelText('Tên')).toHaveValue('Combo A');
    expect(screen.getByLabelText('Mô tả')).toHaveValue('1 bắp, 1 nước');
    expect(screen.getByLabelText('Giá (VND)')).toHaveValue(79000);
    expect(screen.getByLabelText('Ảnh (URL https)')).toHaveValue('https://img.example/a.png');

    await fill('Giá (VND)', '85000');
    await userEvent.click(screen.getByRole('button', { name: 'Lưu thay đổi' }));

    expect(await screen.findByRole('button', { name: 'Thêm combo' })).toBeInTheDocument();
    expect(bodyOf(fetchMock, 'PUT')).toEqual({
      name: 'Combo A',
      description: '1 bắp, 1 nước',
      priceVnd: 85000,
      imageUrl: 'https://img.example/a.png',
    });
    expect(screen.getByLabelText('Tên')).toHaveValue('');
  });

  it('cancels an edit', async () => {
    setup();

    await userEvent.click((await rowOf('Combo A')).getByRole('button', { name: 'Sửa' }));
    await userEvent.click(screen.getByRole('button', { name: 'Hủy' }));

    expect(screen.getByLabelText('Tên')).toHaveValue('');
    expect(screen.getByRole('button', { name: 'Thêm combo' })).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Hủy' })).not.toBeInTheDocument();
  });

  it.each([
    ['Combo A', 'Ẩn', 3, false],
    ['Combo B', 'Hiện', 5, true],
  ])('changes the visibility of %s', async (name, button, id, isActive) => {
    const put = `PUT /api/admin/combos/${id}/visibility`;
    const { fetchMock, queryClient } = setup({ [put]: () => new Response(null, { status: 204 }) });
    const invalidate = vi.spyOn(queryClient, 'invalidateQueries');

    await userEvent.click((await rowOf(name)).getByRole('button', { name: button }));

    await waitFor(() => expect(requestsTo(fetchMock, LIST)).toBe(2));
    expect(bodyOf(fetchMock, 'PUT')).toEqual({ isActive });
    expect(invalidatedKeys(invalidate)).toContainEqual(['combos']);
  });

  it('does not delete when not confirmed', async () => {
    const confirm = vi.spyOn(window, 'confirm').mockReturnValue(false);
    const { fetchMock } = setup();

    await userEvent.click((await rowOf('Combo A')).getByRole('button', { name: 'Xóa' }));

    expect(confirm).toHaveBeenCalledWith('Xóa combo "Combo A"?');
    expect(fetchMock.mock.calls.filter(([, init]) => init?.method === 'DELETE')).toHaveLength(0);
  });

  it('deletes after confirmation and empties the form that was editing that combo', async () => {
    vi.spyOn(window, 'confirm').mockReturnValue(true);
    const { routes } = setup({ 'DELETE /api/admin/combos/3': () => new Response(null, { status: 204 }) });
    const row = await rowOf('Combo A');
    await userEvent.click(row.getByRole('button', { name: 'Sửa' }));
    routes[LIST] = listOf([HIDDEN]);

    await userEvent.click(row.getByRole('button', { name: 'Xóa' }));

    await waitFor(() => expect(screen.queryByRole('cell', { name: 'Combo A' })).not.toBeInTheDocument());
    expect(screen.getByLabelText('Tên')).toHaveValue('');
    expect(screen.getByRole('button', { name: 'Thêm combo' })).toBeInTheDocument();
  });

  it('says why a sold combo cannot be deleted and keeps the row', async () => {
    vi.spyOn(window, 'confirm').mockReturnValue(true);
    const { main } = setup({ 'DELETE /api/admin/combos/3': () => problem(409, 'RESOURCE_IN_USE') });

    await userEvent.click((await rowOf('Combo A')).getByRole('button', { name: 'Xóa' }));

    const expected = errorMessage(
      new ApiError({ code: 'RESOURCE_IN_USE', status: 409, retryable: false, message: 'x' }),
    );
    expect(await main.findByRole('alert')).toHaveTextContent(expected);
    expect(screen.getByRole('cell', { name: 'Combo A' })).toBeInTheDocument();
  });

  it('pages by the total count', async () => {
    const second = 'GET /api/admin/combos?page=2&pageSize=50';
    const { main } = setup({ [LIST]: listOf([SHOWN], 51), [second]: listOf([HIDDEN], 51, 2) });

    await userEvent.click(await main.findByRole('link', { name: 'Trang sau' }));

    expect(await screen.findByRole('cell', { name: 'Combo B' })).toBeInTheDocument();
    expect(main.queryByRole('link', { name: 'Trang sau' })).not.toBeInTheDocument();
    expect(main.getByRole('link', { name: 'Trang trước' })).toBeInTheDocument();
  });

  it('says so when there is no combo', async () => {
    setup({ [LIST]: listOf([]) });

    expect(await screen.findByRole('cell', { name: 'Chưa có combo nào' })).toBeInTheDocument();
  });

  it('shows loading, then offers a retry when the list cannot be loaded', async () => {
    const { routes, main } = setup({ [LIST]: () => problem(500, 'INTERNAL_ERROR', true) });
    expect(main.getByRole('status')).toBeInTheDocument();
    const retry = await main.findByRole('button', { name: 'Thử lại' });
    routes[LIST] = listOf([SHOWN]);

    await userEvent.click(retry);

    expect(await screen.findByRole('cell', { name: 'Combo A' })).toBeInTheDocument();
  });
});
