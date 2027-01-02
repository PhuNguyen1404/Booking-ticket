import { fireEvent, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { formatVnd } from '../lib/format';
import { json, problem, renderPage, requestsTo, stubApi, type ApiRoutes } from '../test/renderPage';
import { AdminDashboardPage, salesRange } from './AdminDashboardPage';

const ADMIN = { id: 1, email: 'admin@cinema.local', fullName: 'Admin', role: 'Admin' };
const TOP = {
  movieId: 3,
  title: 'Phim A',
  isActive: true,
  tickets: 8,
  bookings: 3,
  ticketRevenueVnd: 720_000,
  comboRevenueVnd: 158_000,
};
const SECOND = {
  movieId: 5,
  title: 'Phim B',
  isActive: false,
  tickets: 2,
  bookings: 1,
  ticketRevenueVnd: 180_000,
  comboRevenueVnd: 0,
};
const TOTALS = { tickets: 11, bookings: 4, ticketRevenueVnd: 900_000, comboRevenueVnd: 158_000 };

function key(from: string, to: string) {
  return `GET /api/admin/dashboard/movie-sales?${new URLSearchParams({ from, to })}`;
}

// The last 30 days seen from 2030-03-15 in Vietnam (UTC+7): 14/02 00:00 up to 16/03 00:00.
const DEFAULT = key('2030-02-13T17:00:00.000Z', '2030-03-15T17:00:00.000Z');

function report(movies: unknown[], totals: unknown = TOTALS) {
  return () => json(200, { from: '2030-02-13T17:00:00Z', to: '2030-03-15T17:00:00Z', totals, movies });
}

function setup(extra: ApiRoutes = {}) {
  const routes: ApiRoutes = {
    'GET /api/auth/me': () => json(200, ADMIN),
    [DEFAULT]: report([TOP, SECOND]),
    ...extra,
  };
  const fetchMock = stubApi(routes);
  renderPage('/admin', '/admin', <AdminDashboardPage />);
  return { routes, fetchMock, main: within(screen.getByRole('main')) };
}

function pickDates(from: string, to: string) {
  fireEvent.change(screen.getByLabelText('Từ ngày'), { target: { value: from } });
  fireEvent.change(screen.getByLabelText('Đến ngày'), { target: { value: to } });
}

function salesRequests(fetchMock: ReturnType<typeof stubApi>) {
  return fetchMock.mock.calls.filter(([input]) => String(input).startsWith('/api/admin/dashboard/')).length;
}

function view() {
  return userEvent.click(screen.getByRole('button', { name: 'Xem' }));
}

beforeEach(() => {
  // A fixed zone, so that "local midnight" differs from UTC midnight on every machine.
  vi.stubEnv('TZ', 'Asia/Ho_Chi_Minh');
  vi.useFakeTimers({ toFake: ['Date'] });
  vi.setSystemTime(new Date(2030, 2, 15, 10, 30));
});

afterEach(() => {
  vi.useRealTimers();
  vi.unstubAllEnvs();
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
});

describe('salesRange', () => {
  it('runs from local midnight of the first day to local midnight after the last day', () => {
    expect(salesRange('2030-01-01', '2030-01-31')).toEqual({
      from: '2029-12-31T17:00:00.000Z',
      to: '2030-01-31T17:00:00.000Z',
    });
    expect(salesRange('2030-01-01', '2030-01-01')).toEqual({
      from: '2029-12-31T17:00:00.000Z',
      to: '2030-01-01T17:00:00.000Z',
    });
  });

  it('refuses a reversed or incomplete range', () => {
    expect(salesRange('2030-01-02', '2030-01-01')).toEqual({ error: 'Ngày kết thúc phải sau ngày bắt đầu' });
    expect(salesRange('', '2030-01-01')).toEqual({ error: 'Chọn đủ ngày bắt đầu và ngày kết thúc' });
    expect(salesRange('2030-01-01', '')).toEqual({ error: 'Chọn đủ ngày bắt đầu và ngày kết thúc' });
  });
});

describe('AdminDashboardPage', () => {
  it('shows the totals and ranks the movies of the last 30 days', async () => {
    const { main } = setup();

    const table = await main.findByRole('table');
    expect(screen.getByLabelText('Từ ngày')).toHaveValue('2030-02-14');
    expect(screen.getByLabelText('Đến ngày')).toHaveValue('2030-03-15');
    expect(main.getByRole('navigation', { name: 'Quản trị' })).toBeInTheDocument();
    expect(main.getByRole('link', { name: 'Tổng quan' })).toHaveAttribute('href', '/admin');
    expect(screen.getByRole('link', { name: 'Quản trị' })).toHaveAttribute('href', '/admin');

    expect(main.getAllByRole('term').map((term) => [term.textContent, term.nextSibling?.textContent])).toEqual([
      ['Vé đã bán', '11'],
      ['Số booking', '4'],
      ['Doanh thu vé', formatVnd(900_000)],
      ['Doanh thu combo', formatVnd(158_000)],
    ]);

    expect(within(table).getAllByRole('columnheader').map((cell) => cell.textContent)).toEqual([
      '#',
      'Phim',
      'Vé',
      'Booking',
      'Doanh thu vé',
      'Doanh thu combo',
      'Tỷ lệ',
    ]);
    const [, first, second] = within(table).getAllByRole('row');
    const cells = (row: HTMLElement) => within(row).getAllByRole('cell');
    expect(cells(first).slice(0, 4).map((cell) => cell.textContent)).toEqual(['1', 'Phim A', '8', '3']);
    expect(cells(first).slice(4, 6).map((cell) => cell.textContent)).toEqual([
      formatVnd(720_000),
      formatVnd(158_000),
    ]);
    expect(cells(second).slice(0, 4).map((cell) => cell.textContent)).toEqual(['2', 'Phim BĐang ẩn', '2', '1']);
    expect(within(first).queryByText('Đang ẩn')).not.toBeInTheDocument();
    expect(within(first).getByRole('img', { name: '8 vé' }).style.width).toBe('100%');
    expect(within(second).getByRole('img', { name: '2 vé' }).style.width).toBe('25%');
  });

  it('asks for the chosen days when "Xem" is pressed, not while they are typed', async () => {
    const chosen = key('2029-12-31T17:00:00.000Z', '2030-01-31T17:00:00.000Z');
    const { fetchMock, main } = setup({ [chosen]: report([{ ...TOP, title: 'Phim C' }]) });
    await main.findByRole('table');

    pickDates('2030-01-01', '2030-01-31');
    expect(salesRequests(fetchMock)).toBe(1);
    await view();

    expect(await main.findByRole('cell', { name: 'Phim C' })).toBeInTheDocument();
    expect(requestsTo(fetchMock, chosen)).toBe(1);
  });

  it('asks again when "Xem" is pressed with the same days', async () => {
    const { routes, fetchMock, main } = setup();
    await main.findByRole('table');
    routes[DEFAULT] = report([{ ...TOP, title: 'Phim C' }]);

    await view();

    expect(await main.findByRole('cell', { name: 'Phim C' })).toBeInTheDocument();
    expect(requestsTo(fetchMock, DEFAULT)).toBe(2);
  });

  it('does not call the API when the last day is before the first', async () => {
    const { fetchMock, main } = setup();
    await main.findByRole('table');

    pickDates('2030-03-10', '2030-03-09');
    await view();

    expect(main.getByRole('alert')).toHaveTextContent('Ngày kết thúc phải sau ngày bắt đầu');
    expect(salesRequests(fetchMock)).toBe(1);
  });

  it('shows that it is loading', async () => {
    const { main } = setup({ [DEFAULT]: () => new Promise<Response>(() => {}) });

    expect(await main.findByRole('status')).toHaveTextContent('Đang tải…');
    expect(main.queryByRole('table')).not.toBeInTheDocument();
  });

  it('says so when nothing was sold', async () => {
    const none = { tickets: 0, bookings: 0, ticketRevenueVnd: 0, comboRevenueVnd: 0 };
    const { main } = setup({ [DEFAULT]: report([], none) });

    expect(await main.findByText('Chưa có vé nào được bán trong khoảng này')).toBeInTheDocument();
    expect(main.queryByRole('table')).not.toBeInTheDocument();
  });

  it('offers a retry after a failure', async () => {
    const { routes, main } = setup({ [DEFAULT]: () => problem(500, 'INTERNAL_ERROR') });
    const retry = await main.findByRole('button', { name: 'Thử lại' });
    routes[DEFAULT] = report([TOP]);

    await userEvent.click(retry);

    expect(await main.findByRole('cell', { name: 'Phim A' })).toBeInTheDocument();
    expect(main.queryByRole('alert')).not.toBeInTheDocument();
  });

  it("shows the server's field errors on a 400", async () => {
    const body = {
      status: 400,
      code: 'VALIDATION_FAILED',
      errors: { to: ['The range must not exceed 366 days.'] },
    };
    const { main } = setup({ [DEFAULT]: () => json(400, body) });

    expect(await main.findByText('Dữ liệu không hợp lệ')).toBeInTheDocument();
    expect(main.getByText('The range must not exceed 366 days.')).toBeInTheDocument();
  });
});
