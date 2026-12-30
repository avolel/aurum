import { apiSlice } from '../../services/api';
import type { ApiResponse } from '../../models/common/ApiResponse.model';
import type { CursorPage } from '../../models/common/CursorPage.model';
import type { PriceEventDto } from '../../models/prices/PriceEventDto.model';

export const pricesApi = apiSlice.injectEndpoints({
  endpoints: (build) => ({
    getEvents: build.query<ApiResponse<CursorPage<PriceEventDto>>, void>({
      query: () => '/events?symbol=XAUUSD&limit=20',
      providesTags: ['PriceEvent'],
    }),
  }),
});

export const { useGetEventsQuery } = pricesApi;
