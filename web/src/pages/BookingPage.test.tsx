import { screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { formatVnd } from '../lib/format';
import { json, problem, renderPage, requestsTo, stubApi } from '../test/renderPage';
import { BookingPage } from './BookingPage';

const USER = { id: 1, email: 'khach1@test.local', fullName: 'Khách Một', role: 'Customer' };
const BOOKING_ID = '0f8fad5b-d9cb-469f-a165-70867728950e';
const PAY = `POST /api/bookings/${BOOKING_ID}/pay`;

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
  combos: [],
};
const paid = { ...booking, status: 'Paid', paidAt: '2099-01-01T00:01:00Z' };

const solo = {
  id: 1,
  name: 'Combo Solo',
  description: '1 bắp, 1 nước',
  priceVnd: 79_000,
  imageUrl: 'https://img.test/solo.png',
};
const couple = {
  id: 2,
  name: 'Combo Couple',
  description: null,
  priceVnd: 109_000,
  imageUrl: 'http://img.test/couple.png',
};

// Intl puts a no-break space before the currency sign; the queries see a plain one.
const money = (amountVnd: number) => formatVnd(amountVnd).replace(/\s+/g, ' ');

function routes(overrides: Parameters<typeof stubApi>[0] = {}) {
  return {
    'GET /api/auth/me': () => json(200, USER),
    [`GET /api/bookings/${BOOKING_ID}`]: () => json(200, booking),
    'GET /api/combos': () => json(200, [solo, couple]),
    ...overrides,
  };
}

function renderBooking() {
  renderPage(`/bookings/${BOOKING_ID}`, '/bookings/:bookingId', <BookingPage />);
}

function amountOf(term: string) {
  return screen.getByText(term).nextElementSibling;
}

function quantityOf(name: string) {
  return screen.getByRole('button', { name: `Thêm ${name}` }).previousElementSibling;
}

function payBodies(fetchMock: ReturnType<typeof stubApi>): unknown[] {
  return fetchMock.mock.calls
    .filter(([input, init]) => `${init?.method ?? 'GET'} ${String(input)}` === PAY)
    .map(([, init]) => JSON.parse(String(init?.body)) as unknown);
}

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
    let current: typeof booking | typeof paid = booking;
    let answer: (response: Response) => void = () => {};
    const fetchMock = stubApi(
      routes({
        [`GET /api/bookings/${BOOKING_ID}`]: () => json(200, current),
        [PAY]: () => new Promise<Response>((resolve) => (answer = resolve)),
      }),
    );
    renderBooking();

    await userEvent.dblClick(await screen.findByRole('button', { name: 'Thanh toán' }));
    current = paid;
    answer(json(200, paid));

    expect(await screen.findByText('Thanh toán thành công')).toBeInTheDocument();
    expect(requestsTo(fetchMock, PAY)).toBe(1);
  });

  it('shows not found without a retry button when the booking answers 404', async () => {
    stubApi({
      'GET /api/auth/me': () => json(200, USER),
      [`GET /api/bookings/${BOOKING_ID}`]: () => problem(404, 'NOT_FOUND'),
    });
    renderBooking();

    const main = within(screen.getByRole('main'));
    expect(await main.findByText('Không tìm thấy dữ liệu')).toBeInTheDocument();
    expect(main.queryByRole('button', { name: 'Thử lại' })).not.toBeInTheDocument();
  });

  it('adds the chosen combos to the total and sends them with the payment', async () => {
    const fetchMock = stubApi(routes({ [PAY]: () => new Promise<Response>(() => {}) }));
    renderBooking();

    const add = await screen.findByRole('button', { name: 'Thêm Combo Solo' });
    await userEvent.click(add);
    await userEvent.click(add);

    expect(quantityOf('Combo Solo')).toHaveTextContent('2');
    expect(amountOf('Tạm tính combo')).toHaveTextContent(money(158_000));
    expect(amountOf('Tổng thanh toán')).toHaveTextContent(money(248_000));

    await userEvent.click(screen.getByRole('button', { name: 'Thanh toán' }));

    expect(payBodies(fetchMock)).toEqual([{ simulateOutcome: 'Success', combos: [{ comboId: 1, quantity: 2 }] }]);
    expect(add).toBeDisabled();
    expect(screen.getByRole('button', { name: 'Bớt Combo Solo' })).toBeDisabled();
  });

  it('leaves the combos key out when every quantity is zero', async () => {
    const fetchMock = stubApi(routes({ [PAY]: () => problem(409, 'PAYMENT_DECLINED') }));
    renderBooking();

    await userEvent.click(await screen.findByRole('button', { name: 'Thêm Combo Solo' }));
    await userEvent.click(screen.getByRole('button', { name: 'Bớt Combo Solo' }));
    await userEvent.click(screen.getByRole('button', { name: 'Thanh toán' }));

    expect(await screen.findByRole('alert')).toHaveTextContent('Thanh toán bị từ chối');
    expect(payBodies(fetchMock)).toStrictEqual([{ simulateOutcome: 'Success' }]);
  });

  it('keeps the quantity between 0 and 10', async () => {
    stubApi(routes());
    renderBooking();

    const add = await screen.findByRole('button', { name: 'Thêm Combo Solo' });
    expect(screen.getByRole('button', { name: 'Bớt Combo Solo' })).toBeDisabled();
    for (let i = 0; i < 10; i++) await userEvent.click(add);

    expect(quantityOf('Combo Solo')).toHaveTextContent('10');
    expect(add).toBeDisabled();
  });

  it('shows an image only for an https address', async () => {
    stubApi(routes());
    renderBooking();

    const image = await screen.findByRole('img', { name: 'Combo Solo' });
    expect(image).toHaveAttribute('src', solo.imageUrl);
    expect(image).toHaveAttribute('width', '64');
    expect(image).toHaveAttribute('height', '64');
    expect(screen.queryByRole('img', { name: 'Combo Couple' })).not.toBeInTheDocument();
  });

  it('keeps the chosen combos after a declined payment', async () => {
    stubApi(routes({ [PAY]: () => problem(409, 'PAYMENT_DECLINED') }));
    renderBooking();

    await userEvent.click(await screen.findByRole('button', { name: 'Thêm Combo Solo' }));
    await userEvent.click(screen.getByRole('button', { name: 'Thanh toán' }));

    expect(await screen.findByRole('alert')).toHaveTextContent('Thanh toán bị từ chối');
    expect(quantityOf('Combo Solo')).toHaveTextContent('1');
  });

  it('clears the choice and reloads the combos when one is no longer sold', async () => {
    let combos = [solo, couple];
    const fetchMock = stubApi(
      routes({
        'GET /api/combos': () => json(200, combos),
        [PAY]: () => {
          combos = [couple];
          return problem(409, 'COMBO_UNAVAILABLE');
        },
      }),
    );
    renderBooking();

    await userEvent.click(await screen.findByRole('button', { name: 'Thêm Combo Solo' }));
    await userEvent.click(screen.getByRole('button', { name: 'Thêm Combo Couple' }));
    await userEvent.click(screen.getByRole('button', { name: 'Thanh toán' }));

    expect(await screen.findByRole('alert')).toHaveTextContent(
      'Combo đã thay đổi hoặc ngừng bán, vui lòng chọn lại.',
    );
    expect(screen.queryByRole('button', { name: 'Thêm Combo Solo' })).not.toBeInTheDocument();
    expect(quantityOf('Combo Couple')).toHaveTextContent('0');
    expect(amountOf('Tạm tính combo')).toHaveTextContent(money(0));
    expect(requestsTo(fetchMock, 'GET /api/combos')).toBe(2);
  });

  it('still takes a payment when the combos fail to load, and can load them again', async () => {
    let fail = true;
    const fetchMock = stubApi(
      routes({
        'GET /api/combos': () => (fail ? problem(500, 'INTERNAL_ERROR') : json(200, [solo])),
        [PAY]: () => problem(409, 'PAYMENT_DECLINED'),
      }),
    );
    renderBooking();

    expect(await screen.findByText('Không tải được combo')).toBeInTheDocument();
    await userEvent.click(screen.getByRole('button', { name: 'Thanh toán' }));
    expect(await screen.findByText(/Thanh toán bị từ chối/)).toBeInTheDocument();
    expect(payBodies(fetchMock)).toStrictEqual([{ simulateOutcome: 'Success' }]);

    fail = false;
    await userEvent.click(screen.getByRole('button', { name: 'Thử lại' }));

    expect(await screen.findByRole('button', { name: 'Thêm Combo Solo' })).toBeInTheDocument();
    expect(screen.queryByText('Không tải được combo')).not.toBeInTheDocument();
  });

  it('lists the bought combos of a paid booking without offering more', async () => {
    const withCombos = {
      ...paid,
      totalVnd: 248_000,
      combos: [{ comboId: 1, name: 'Combo Solo', quantity: 2, unitPriceVnd: 79_000 }],
    };
    const fetchMock = stubApi(routes({ [`GET /api/bookings/${BOOKING_ID}`]: () => json(200, withCombos) }));
    renderBooking();

    const heading = await screen.findByRole('heading', { name: 'Combo đã mua' });
    const section = heading.parentElement;
    expect(section).toHaveTextContent('Combo Solo × 2');
    expect(section).toHaveTextContent(money(158_000));
    expect(screen.queryByRole('button', { name: 'Thêm Combo Solo' })).not.toBeInTheDocument();
    expect(screen.queryByText('Tổng thanh toán')).not.toBeInTheDocument();
    expect(requestsTo(fetchMock, 'GET /api/combos')).toBe(0);
  });
});
