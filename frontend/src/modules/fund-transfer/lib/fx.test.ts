import { convertAmount, crossRate } from './fx';

describe('fx previews', () => {
  it('applies the contract formula with the margin', () => {
    // EUR → USD with EUR 0.92 per USD and 0.5% margin.
    const rate = crossRate(0.92, 1, 0.5);
    expect(rate).toBeCloseTo(1.0815217, 6);
    expect(convertAmount(250, rate)).toBe(270.38);
  });

  it('uses rate 1 for the same currency', () => {
    expect(crossRate(0.92, 0.92, 0.5, true)).toBe(1);
  });

  it('rounds down to cents', () => {
    expect(convertAmount(1, 0.999)).toBe(0.99);
    expect(convertAmount(10, 1.1)).toBe(11);
  });
});
