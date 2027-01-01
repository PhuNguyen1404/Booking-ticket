import { safeReturnTo } from './returnTo';

describe('safeReturnTo', () => {
  it.each(['/me/bookings', '/showtimes/3?x=1', '/'])('keeps the internal path %s', (path) => {
    expect(safeReturnTo(path)).toBe(path);
  });

  it.each([
    '//evil.com',
    '/\\evil.com',
    'https://evil.com',
    'javascript:alert(1)',
    'me/bookings',
    '/\t/evil.com',
    '/\n/evil.com',
    '',
    null,
  ])('falls back to / for %j', (raw) => {
    expect(safeReturnTo(raw)).toBe('/');
  });
});
