import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import type { SeatMapDto, SeatStatus } from '../api/types';
import { json, problem, renderPage, requestsTo, stubApi, type ApiRoutes } from '../test/renderPage';
import { SeatMapPage } from './SeatMapPage';

const USER = { id: 1, email: 'khach1@test.local', fullName: 'Khách Một', role: 'Customer' };
const SEATS = 'GET /api/showtimes/5/seats';

function seatMap(a1: SeatStatus): SeatMapDto {
  return {
    showtimeId: 5,
    movieTitle: 'Phim A',
    auditoriumName: 'Phòng 1',
    startsAt: '2030-01-02T12:00:00Z',
    seats: [
      { seatId: 1, row: 'A', number: 1, type: 'Standard', priceVnd: 90_000, status: a1 },
      { seatId: 2, row: 'A', number: 2, type: 'Standard', priceVnd: 90_000, status: 'Available' },
    ],
  };
}

function seatA1() {
  return screen.getByRole('button', { name: /^Ghế A1,/ });
}

afterEach(() => {
  vi.useRealTimers();
  vi.unstubAllGlobals();
});

describe('SeatMapPage', () => {
  it('refetches for the numeric key that other pages invalidate, and a seat taken meanwhile stays unselected', async () => {
    const routes: ApiRoutes = {
      'GET /api/auth/me': () => json(200, USER),
      [SEATS]: () => json(200, seatMap('Available')),
    };
    const fetchMock = stubApi(routes);
    const queryClient = renderPage('/showtimes/5', '/showtimes/:showtimeId', <SeatMapPage />);

    await userEvent.click(await screen.findByRole('button', { name: /^Ghế A1,/ }));
    expect(seatA1()).toHaveAttribute('aria-pressed', 'true');

    // Someone else holds A1; BookingPage and AdminShowtimePage invalidate with ids from DTOs, which are numbers.
    routes[SEATS] = () => json(200, seatMap('Held'));
    await queryClient.invalidateQueries({ queryKey: ['seats', 5] });
    await waitFor(() => expect(seatA1()).toBeDisabled());
    expect(screen.getByText(/Đã chọn 0 ghế/)).toBeInTheDocument();

    // The hold lapses: A1 is free again but was not chosen again.
    routes[SEATS] = () => json(200, seatMap('Available'));
    await queryClient.invalidateQueries({ queryKey: ['seats', 5] });
    await waitFor(() => expect(seatA1()).toBeEnabled());
    expect(seatA1()).toHaveAttribute('aria-pressed', 'false');
    expect(screen.getByText(/Đã chọn 0 ghế/)).toBeInTheDocument();
    expect(requestsTo(fetchMock, SEATS)).toBe(3);
  });

  it('tells the user when a refresh drops a chosen seat that someone else took', async () => {
    const routes: ApiRoutes = {
      'GET /api/auth/me': () => json(200, USER),
      [SEATS]: () => json(200, seatMap('Available')),
    };
    stubApi(routes);
    const queryClient = renderPage('/showtimes/5', '/showtimes/:showtimeId', <SeatMapPage />);

    await userEvent.click(await screen.findByRole('button', { name: /^Ghế A1,/ }));
    await userEvent.click(screen.getByRole('button', { name: /^Ghế A2,/ }));

    routes[SEATS] = () => json(200, seatMap('Held'));
    await queryClient.invalidateQueries({ queryKey: ['seats', 5] });

    expect(await screen.findByRole('alert')).toHaveTextContent('Một số ghế vừa có người giữ, vui lòng chọn lại');
    expect(screen.getByText(/Đã chọn 1 ghế/)).toBeInTheDocument();

    // Choosing again means the user has seen it.
    await userEvent.click(screen.getByRole('button', { name: /^Ghế A2,/ }));
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
  });

  it('sends one hold for a double click', async () => {
    let answer: (response: Response) => void = () => {};
    const fetchMock = stubApi({
      'GET /api/auth/me': () => json(200, USER),
      [SEATS]: () => json(200, seatMap('Available')),
      'POST /api/bookings': () => new Promise<Response>((resolve) => (answer = resolve)),
    });
    renderPage('/showtimes/5', '/showtimes/:showtimeId', <SeatMapPage />);

    await userEvent.click(await screen.findByRole('button', { name: /^Ghế A1,/ }));
    await userEvent.dblClick(screen.getByRole('button', { name: 'Giữ ghế' }));
    answer(json(201, { id: '0f8fad5b-d9cb-469f-a165-70867728950e' }));

    expect(await screen.findByText('Trang khác')).toBeInTheDocument();
    expect(requestsTo(fetchMock, 'POST /api/bookings')).toBe(1);
  });

  it('still sends the hold when the session could not be checked', async () => {
    stubApi({
      'GET /api/auth/me': () => problem(500, 'INTERNAL_ERROR', true),
      [SEATS]: () => json(200, seatMap('Available')),
      'POST /api/bookings': () => json(201, { id: '0f8fad5b-d9cb-469f-a165-70867728950e' }),
    });
    renderPage('/showtimes/5', '/showtimes/:showtimeId', <SeatMapPage />);

    await screen.findByText('Không kiểm tra được đăng nhập');
    await userEvent.click(seatA1());
    await userEvent.click(screen.getByRole('button', { name: 'Giữ ghế' }));

    // Reaching the booking route (not /login) means the POST was sent and answered.
    expect(await screen.findByText('Trang khác')).toBeInTheDocument();
  });

  it('shows not found without a retry button for an unknown showtime, and stops polling it', async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true });
    const fetchMock = stubApi({
      'GET /api/auth/me': () => json(200, USER),
      [SEATS]: () => problem(404, 'NOT_FOUND'),
    });
    renderPage('/showtimes/5', '/showtimes/:showtimeId', <SeatMapPage />);

    const main = within(screen.getByRole('main'));
    expect(await main.findByText('Không tìm thấy dữ liệu')).toBeInTheDocument();
    expect(main.getByRole('link', { name: 'Phim' })).toHaveAttribute('href', '/');
    expect(main.queryByRole('button', { name: 'Thử lại' })).not.toBeInTheDocument();

    await vi.advanceTimersByTimeAsync(31_000);
    expect(requestsTo(fetchMock, SEATS)).toBe(1);
  });

  it('shows the not-found page for an id that is not a number, without asking the API', async () => {
    const fetchMock = stubApi({ 'GET /api/auth/me': () => json(200, USER) });
    renderPage('/showtimes/abc', '/showtimes/:showtimeId', <SeatMapPage />);

    expect(await screen.findByText('Không tìm thấy trang')).toBeInTheDocument();
    expect(fetchMock.mock.calls.map(([input]) => String(input))).toEqual(['/api/auth/me']);
  });
});
