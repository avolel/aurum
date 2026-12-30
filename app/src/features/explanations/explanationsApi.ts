import { apiSlice } from '../../services/api';
import type { ApiResponse } from '../../models/common/ApiResponse.model';
import type { CursorPage } from '../../models/common/CursorPage.model';
import type { ExplanationDto } from '../../models/explanations/ExplanationDto.model';
import type {
  ExplanationListItemDto,
  ExplanationStatus,
} from '../../models/explanations/ExplanationListItemDto.model';

export const explanationsApi = apiSlice.injectEndpoints({
  endpoints: (build) => ({
    getExplanations: build.infiniteQuery<
      ApiResponse<CursorPage<ExplanationListItemDto>>,
      { status: ExplanationStatus | null; limit: number },
      string | null
    >({
      infiniteQueryOptions: {
        initialPageParam: null,
        getNextPageParam: (lastPage) => lastPage.data?.nextCursor ?? undefined,
        refetchCachedPages: false,
      },
      query: ({ queryArg, pageParam }) => ({
        url: '/explanations',
        params: {
          symbol: 'XAUUSD',
          status: queryArg.status ?? undefined,
          limit: queryArg.limit,
          cursor: pageParam ?? undefined,
        },
      }),
      providesTags: ['Explanation'],
    }),
    getExplanation: build.query<ApiResponse<ExplanationDto>, number>({
      query: (id) => `/explanations/${id}`,
      providesTags: ['Explanation'],
    }),
  }),
});

export const { useGetExplanationsInfiniteQuery, useGetExplanationQuery } = explanationsApi;
