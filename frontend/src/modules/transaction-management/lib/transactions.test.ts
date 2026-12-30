import { ApiError, isDefiniteRefusal } from '@/core/http';
import { parseAmount, utcDay } from './transactions';

const failure = (status: number) => new ApiError(status, 'x', null, null, {}, null);

describe('transaction helpers', () => {
  it.each([
    ['10', 10],
    ['10.25', 10.25],
    ['0', null],
    ['1.234', null],
    ['', null],
    ['1.', null],
  ])('parses the amount %s', (text, expected) => expect(parseAmount(text)).toBe(expected));

  it('only treats a clear answer as a refusal', () => {
    expect([400, 403, 404, 422].every((s) => isDefiniteRefusal(failure(s)))).toBe(true);
    expect([0, 401, 409, 429, 500, 503].some((s) => isDefiniteRefusal(failure(s)))).toBe(false);
    expect(isDefiniteRefusal(new Error('boom'))).toBe(false);
  });

  it('counts back in UTC days', () =>
    expect(utcDay(1, new Date('2026-03-01T00:30:00Z'))).toBe('2026-02-28'));
});
