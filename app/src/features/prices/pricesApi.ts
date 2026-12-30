import { apiSlice } from '../../services/api';
import type { ApiResponse } from '../../models/common/ApiResponse.model';
import type { CursorPage } from '../../models/common/CursorPage.model';
import type { PriceEventDto } from '../../models/prices/PriceEventDto.model';
import type { PriceTickDto } from '../../models/prices/PriceTickDto.model';

export const pricesApi = apiSlice.injectEndpoints({
  endpoints: (build) => ({
    getEvents: build.query<ApiResponse<CursorPage<PriceEventDto>>, void>({
      query: () => '/events?symbol=XAUUSD&limit=20',
      providesTags: ['PriceEvent'],
    }),
    getHistory: build.infiniteQuery<ApiResponse<CursorPage<PriceTickDto>>, { from: string }, string | null>({
      infiniteQueryOptions: {
        initialPageParam: null,
        getNextPageParam: (lastPage) => lastPage.data?.nextCursor ?? undefined,
      },
      query: ({ queryArg, pageParam }) => ({
        url: '/price/history',
        params: { symbol: 'XAUUSD', from: queryArg.from, limit: 500, cursor: pageParam ?? undefined },
      }),
    }),
  }),
});

export const { useGetEventsQuery, useGetHistoryInfiniteQuery } = pricesApi;
