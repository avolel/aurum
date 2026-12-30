import { useEffect, useRef } from 'react';
import { createChart, LineSeries, type ISeriesApi } from 'lightweight-charts';
import type { ApiResponse } from '../../models/common/ApiResponse.model';
import type { CursorPage } from '../../models/common/CursorPage.model';
import type { PriceTickDto } from '../../models/prices/PriceTickDto.model';
import type { QuoteMessage } from '../../models/prices/PriceUpdate.model';
import { chartPoints } from './chartPoints';

interface Props {
  pages: ApiResponse<CursorPage<PriceTickDto>>[] | undefined;
  live: QuoteMessage | null;
}

export default function PriceChart({ pages, live }: Props) {
  const container = useRef<HTMLDivElement>(null);
  const series = useRef<ISeriesApi<'Line'> | null>(null);

  useEffect(() => {
    const chart = createChart(container.current!, {
      autoSize: true,
      timeScale: { timeVisible: true },
    });
    series.current = chart.addSeries(LineSeries, { color: '#b8860b', lineWidth: 2 });
    return () => {
      chart.remove();
      series.current = null;
    };
  }, []);

  useEffect(() => {
    const ticks = (pages ?? []).flatMap((page) => page.data?.items ?? []);
    series.current?.setData(chartPoints(ticks, live));
  }, [pages, live]);

  return <div ref={container} style={{ width: '100%', height: 320 }} />;
}
