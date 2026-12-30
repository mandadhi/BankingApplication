import { bucketStarts, periodLabel, periodRange, shiftPeriod } from './periods';

describe('periods', () => {
  it('covers whole calendar periods, including leap days and year ends', () => {
    expect(periodRange('Month', '2024-02-10')).toEqual({ from: '2024-02-01', to: '2024-02-29' });
    expect(periodRange('Quarter', '2026-12-31')).toEqual({ from: '2026-10-01', to: '2026-12-31' });
    expect(periodRange('Year', '2026-07-04')).toEqual({ from: '2026-01-01', to: '2026-12-31' });
  });

  it('steps across years', () => {
    expect(shiftPeriod('Month', '2026-01-31', -1)).toBe('2025-12-01');
    expect(shiftPeriod('Quarter', '2026-02-01', -1)).toBe('2025-10-01');
    expect(shiftPeriod('Year', '2026-02-01', 1)).toBe('2027-01-01');
  });

  it('labels periods and splits them into days or months', () => {
    expect(periodLabel('Month', '2026-12-30')).toBe('December 2026');
    expect(periodLabel('Quarter', '2026-12-30')).toBe('Q4 2026 (Oct – Dec)');
    expect(bucketStarts('Month', '2026-04-15')).toHaveLength(30);
    expect(bucketStarts('Quarter', '2026-04-15')).toEqual([
      '2026-04-01',
      '2026-05-01',
      '2026-06-01',
    ]);
    expect(bucketStarts('Year', '2026-04-15')).toHaveLength(12);
  });
});
