import { chartPoints } from './chartPoints';

const at = (iso: string) => Date.parse(iso) / 1000;

const fridayToSunday = [
  { observedAt: '2026-12-18T21:30:00Z', mid: 2650.1 },
  { observedAt: '2026-12-18T21:45:00Z', mid: 2651.4 },
  { observedAt: '2026-12-20T23:00:00Z', mid: 2662.0 },
  { observedAt: '2026-12-20T23:15:00Z', mid: 2663.5 },
];

test('turns ticks into points, in seconds', () => {
  expect(chartPoints(fridayToSunday.slice(0, 2), null)).toEqual([
    { time: at('2026-12-18T21:30:00Z'), value: 2650.1 },
    { time: at('2026-12-18T21:45:00Z'), value: 2651.4 },
  ]);
});

test('a weekend gap becomes an empty slot, so the line breaks', () => {
  expect(chartPoints(fridayToSunday, null)).toEqual([
    { time: at('2026-12-18T21:30:00Z'), value: 2650.1 },
    { time: at('2026-12-18T21:45:00Z'), value: 2651.4 },
    { time: at('2026-12-18T21:45:00Z') + 1 },
    { time: at('2026-12-20T23:00:00Z'), value: 2662.0 },
    { time: at('2026-12-20T23:15:00Z'), value: 2663.5 },
  ]);
});

test('a gap of exactly 30 minutes, one missed poll, stays joined', () => {
  const ticks = [
    { observedAt: '2026-12-21T10:00:00Z', mid: 2660 },
    { observedAt: '2026-12-21T10:30:00Z', mid: 2661 },
  ];
  expect(chartPoints(ticks, null)).toHaveLength(2);
});

test('a tick in the same second as the one before is dropped', () => {
  const ticks = [
    { observedAt: '2026-12-21T10:00:00.100Z', mid: 2660 },
    { observedAt: '2026-12-21T10:00:00.900Z', mid: 2661 },
  ];
  expect(chartPoints(ticks, null)).toEqual([{ time: at('2026-12-21T10:00:00Z'), value: 2660 }]);
});

test('a tick older than the one before is dropped, never drawn back in time', () => {
  const ticks = [
    { observedAt: '2026-12-21T10:15:00Z', mid: 2661 },
    { observedAt: '2026-12-21T10:00:00Z', mid: 2660 },
  ];
  expect(chartPoints(ticks, null)).toEqual([{ time: at('2026-12-21T10:15:00Z'), value: 2661 }]);
});

test('a newer live price is added to the end', () => {
  const live = { observedAt: '2026-12-20T23:30:00Z', mid: 2664 };
  expect(chartPoints(fridayToSunday, live).at(-1)).toEqual({ time: at('2026-12-20T23:30:00Z'), value: 2664 });
});

test('a live price the history already has is not added twice', () => {
  const live = { observedAt: '2026-12-20T23:15:00Z', mid: 2663.5 };
  expect(chartPoints(fridayToSunday, live)).toEqual(chartPoints(fridayToSunday, null));
});

test('an older live price is not added', () => {
  const live = { observedAt: '2026-12-20T23:00:00Z', mid: 2600 };
  expect(chartPoints(fridayToSunday, live)).toEqual(chartPoints(fridayToSunday, null));
});

test('a live price after a long gap gets an empty slot before it', () => {
  const live = { observedAt: '2026-12-21T02:00:00Z', mid: 2670 };
  expect(chartPoints(fridayToSunday, live).slice(-2)).toEqual([
    { time: at('2026-12-20T23:15:00Z') + 1 },
    { time: at('2026-12-21T02:00:00Z'), value: 2670 },
  ]);
});

test('no history and a live price gives one point', () => {
  const live = { observedAt: '2026-12-21T10:00:00Z', mid: 2660 };
  expect(chartPoints([], live)).toEqual([{ time: at('2026-12-21T10:00:00Z'), value: 2660 }]);
});

test('nothing at all gives no points', () => {
  expect(chartPoints([], null)).toEqual([]);
});
