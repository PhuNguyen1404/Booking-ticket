import { screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MoviesPage } from '../pages/MoviesPage';
import { json, problem, renderPage, requestsTo, stubApi, type ApiRoutes } from '../test/renderPage';
import { RequireAuth } from './RequireAuth';

const USER = { id: 1, email: 'khach1@test.local', fullName: 'Khách Một', role: 'Customer' };
const MOVIES = '/api/movies?page=1&pageSize=12';

afterEach(() => {
  vi.unstubAllGlobals();
});

function header() {
  return within(screen.getByRole('banner'));
}

describe('AuthProvider session status', () => {
  it('does not offer to sign in when /me fails with a server error, and checks again once the server answers', async () => {
    const routes: ApiRoutes = {
      'GET /api/auth/me': () => problem(500, 'INTERNAL_ERROR', true),
      [`GET ${MOVIES}`]: () => problem(500, 'INTERNAL_ERROR', true),
    };
    const fetchMock = stubApi(routes);
    renderPage('/', '/', <MoviesPage />);

    expect(await header().findByText('Không kiểm tra được đăng nhập')).toBeInTheDocument();
    expect(header().queryByRole('link', { name: 'Đăng nhập' })).not.toBeInTheDocument();

    routes['GET /api/auth/me'] = () => json(200, USER);
    routes[`GET ${MOVIES}`] = () => json(200, { items: [], page: 1, pageSize: 12, totalCount: 0 });
    await userEvent.click(within(screen.getByRole('main')).getByRole('button', { name: 'Thử lại' }));

    expect(await header().findByText('Khách Một')).toBeInTheDocument();
    expect(requestsTo(fetchMock, 'GET /api/auth/me')).toBe(2);
  });

  it('offers to sign in when /me answers 401', async () => {
    stubApi({
      'GET /api/auth/me': () => problem(401, 'UNAUTHORIZED'),
      [`GET ${MOVIES}`]: () => json(200, { items: [], page: 1, pageSize: 12, totalCount: 0 }),
    });
    renderPage('/', '/', <MoviesPage />);

    expect(await header().findByRole('link', { name: 'Đăng nhập' })).toBeInTheDocument();
    expect(header().queryByText('Không kiểm tra được đăng nhập')).not.toBeInTheDocument();
  });

  it('lets the header retry the session check', async () => {
    const routes: ApiRoutes = {
      'GET /api/auth/me': () => Promise.reject(new TypeError('Failed to fetch')),
      [`GET ${MOVIES}`]: () => Promise.reject(new TypeError('Failed to fetch')),
    };
    stubApi(routes);
    renderPage('/', '/', <MoviesPage />);

    await header().findByText('Không kiểm tra được đăng nhập');
    routes['GET /api/auth/me'] = () => json(200, USER);
    await userEvent.click(header().getByRole('button', { name: 'Thử lại' }));

    expect(await header().findByText('Khách Một')).toBeInTheDocument();
  });
});

describe('RequireAuth', () => {
  it('shows an error with retry instead of the login page while the session is unknown', async () => {
    const routes: ApiRoutes = { 'GET /api/auth/me': () => problem(503, 'INTERNAL_ERROR', true) };
    stubApi(routes);
    renderPage(
      '/me/bookings',
      '/me/bookings',
      <RequireAuth>
        <p>Nội dung riêng</p>
      </RequireAuth>,
    );

    const main = within(screen.getByRole('main'));
    expect(await main.findByText('Không tải được dữ liệu')).toBeInTheDocument();
    expect(screen.queryByText('Trang khác')).not.toBeInTheDocument();

    routes['GET /api/auth/me'] = () => json(200, USER);
    await userEvent.click(main.getByRole('button', { name: 'Thử lại' }));

    expect(await main.findByText('Nội dung riêng')).toBeInTheDocument();
  });

  it('sends a signed-out user to the login page', async () => {
    stubApi({ 'GET /api/auth/me': () => problem(401, 'UNAUTHORIZED') });
    renderPage(
      '/me/bookings',
      '/me/bookings',
      <RequireAuth>
        <p>Nội dung riêng</p>
      </RequireAuth>,
    );

    expect(await screen.findByText('Trang khác')).toBeInTheDocument();
  });
});
