import { isGuid, parseId } from './routeParams';

describe('parseId', () => {
  it.each([
    ['5', 5],
    ['2147483647', 2147483647],
  ])('reads %s as the number %i', (raw, id) => {
    expect(parseId(raw)).toBe(id);
  });

  it.each([undefined, '', '0', '-1', '05', '1.5', '1e3', 'abc', '2147483648', '99999999999'])(
    'rejects %j',
    (raw) => {
      expect(parseId(raw)).toBeNull();
    },
  );
});

describe('isGuid', () => {
  it.each(['0f8fad5b-d9cb-469f-a165-70867728950e', '0F8FAD5B-D9CB-469F-A165-70867728950E'])('accepts %s', (raw) => {
    expect(isGuid(raw)).toBe(true);
  });

  it.each([undefined, '', 'mine', '123', '0f8fad5b-d9cb-469f-a165-70867728950', '0f8fad5bd9cb469fa16570867728950e'])(
    'rejects %j',
    (raw) => {
      expect(isGuid(raw)).toBe(false);
    },
  );
});
