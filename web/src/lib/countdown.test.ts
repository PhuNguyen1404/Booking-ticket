import { describe, expect, it } from 'vitest';
import { remaining } from './countdown';

const EXPIRES_AT = '2030-01-01T00:10:00Z';
const expiresMs = Date.parse(EXPIRES_AT);

describe('remaining', () => {
  it('formats the time left as mm:ss (TC-53)', () => {
    expect(remaining(EXPIRES_AT, expiresMs - 65_000)).toEqual({ text: '01:05', expired: false });
    expect(remaining(EXPIRES_AT, expiresMs - 600_000)).toEqual({ text: '10:00', expired: false });
  });

  it('rounds down to the whole second', () => {
    expect(remaining(EXPIRES_AT, expiresMs - 65_999)).toEqual({ text: '01:05', expired: false });
    expect(remaining(EXPIRES_AT, expiresMs - 999)).toEqual({ text: '00:00', expired: false });
  });

  it('is expired at and after the deadline (TC-53)', () => {
    expect(remaining(EXPIRES_AT, expiresMs)).toEqual({ text: '00:00', expired: true });
    expect(remaining(EXPIRES_AT, expiresMs + 5_000)).toEqual({ text: '00:00', expired: true });
  });

  it('treats an unreadable date as expired', () => {
    expect(remaining('not a date', expiresMs)).toEqual({ text: '00:00', expired: true });
  });
});
