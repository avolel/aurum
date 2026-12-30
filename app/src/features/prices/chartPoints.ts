import type { UTCTimestamp } from 'lightweight-charts';

export type ChartPoint = { time: UTCTimestamp; value: number } | { time: UTCTimestamp };

const GAP_SECONDS = 30 * 60;

export function chartPoints(
  ticks: { observedAt: string; mid: number }[],
  live: { observedAt: string; mid: number } | null,
): ChartPoint[] {
  const points: ChartPoint[] = [];
  let last: number | null = null;

  for (const tick of live ? [...ticks, live] : ticks) {
    const time = Math.floor(Date.parse(tick.observedAt) / 1000);
    if (last !== null && time <= last) continue;
    if (last !== null && time - last > GAP_SECONDS) points.push({ time: (last + 1) as UTCTimestamp });
    points.push({ time: time as UTCTimestamp, value: tick.mid });
    last = time;
  }

  return points;
}
