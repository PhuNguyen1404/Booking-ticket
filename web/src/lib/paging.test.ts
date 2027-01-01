import { parsePage } from './paging';

describe('parsePage', () => {
  it.each([
    ['1', 1],
    ['2', 2],
    ['9999999', 9999999],
  ])('reads %s as page %i', (raw, page) => {
    expect(parsePage(raw)).toBe(page);
  });

  it.each([null, '', '0', '-1', '007', '1.5', 'abc', '10000000'])('falls back to page 1 for %j', (raw) => {
    expect(parsePage(raw)).toBe(1);
  });
});
