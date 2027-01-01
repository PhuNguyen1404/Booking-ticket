import { screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { json, problem, renderPage, requestsTo, stubApi } from '../test/renderPage';
import { BookingPage } from './BookingPage';

const USER = { id: 1, email: 'khach1@test.local', fullName: 'Khách Một', role: 'Customer' };
const BOOKING_ID = '0f8fad5b-d9cb-469f-a165-70867728950e';

afterEach(() => {
  vi.unstubAllGlobals();
});

describe('BookingPage', () => {
  it.each(['mine', '123', `${BOOKING_ID}x`])('shows not found for the id %s without asking the API', async (id) => {
    const fetchMock = stubApi({ 'GET /api/auth/me': () => json(200, USER) });
    renderPage(`/bookings/${id}`, '/bookings/:bookingId', <BookingPage />);

    const main = within(screen.getByRole('main'));
    expect(await main.findByText('Không tìm thấy dữ liệu')).toBeInTheDocument();
    expect(fetchMock.mock.calls.map(([input]) => String(input))).toEqual(['/api/auth/me']);
  });

  it('sends one payment for a double click', async () => {
    const booking = {
      id: BOOKING_ID,
      showtimeId: 5,
      movieTitle: 'Phim A',
      auditoriumName: 'Phòng 1',
      startsAt: '2099-01-02T12:00:00Z',
      status: 'Pending',
      expiresAt: '2099-01-01T00:10:00Z',
      totalVnd: 90_000,
      createdAt: '2099-01-01T00:00:00Z',
      paidAt: null,
      cancelledAt: null,
      refundStatus: null,
      seats: [{ seatId: 1, row: 'A', number: 1, priceVnd: 90_000 }],
    };
    const paid = { ...booking, status: 'Paid', paidAt: '2099-01-01T00:01:00Z' };
    let current: typeof booking | typeof paid = booking;
    let answer: (response: Response) => void = () => {};
    const fetchMock = stubApi({
      'GET /api/auth/me': () => json(200, USER),
      [`GET /api/bookings/${BOOKING_ID}`]: () => json(200, current),
      [`POST /api/bookings/${BOOKING_ID}/pay`]: () => new Promise<Response>((resolve) => (answer = resolve)),
    });
    renderPage(`/bookings/${BOOKING_ID}`, '/bookings/:bookingId', <BookingPage />);

    await userEvent.dblClick(await screen.findByRole('button', { name: 'Thanh toán' }));
    current = paid;
    answer(json(200, paid));

    expect(await screen.findByText('Thanh toán thành công')).toBeInTheDocument();
    expect(requestsTo(fetchMock, `POST /api/bookings/${BOOKING_ID}/pay`)).toBe(1);
  });

  it('shows not found without a retry button when the booking answers 404', async () => {
    stubApi({
      'GET /api/auth/me': () => json(200, USER),
      [`GET /api/bookings/${BOOKING_ID}`]: () => problem(404, 'NOT_FOUND'),
    });
    renderPage(`/bookings/${BOOKING_ID}`, '/bookings/:bookingId', <BookingPage />);

    const main = within(screen.getByRole('main'));
    expect(await main.findByText('Không tìm thấy dữ liệu')).toBeInTheDocument();
    expect(main.queryByRole('button', { name: 'Thử lại' })).not.toBeInTheDocument();
  });
});
