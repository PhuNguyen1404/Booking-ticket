import { screen, within } from '@testing-library/react';
import { json, problem, renderPage, stubApi } from '../test/renderPage';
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
