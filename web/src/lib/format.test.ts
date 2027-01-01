import { formatDate } from './format';

describe('formatDate', () => {
  it('uses the Vietnam date, which can be the next day in UTC terms', () => {
    expect(formatDate('2030-01-02T17:30:00Z')).toContain('03/01/2030');
  });

  it('returns an unreadable date unchanged instead of throwing', () => {
    expect(formatDate('not a date')).toBe('not a date');
  });
});
