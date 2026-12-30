import { apiSlice } from '../../services/api';
import type { ApiResponse } from '../../models/common/ApiResponse.model';
import type { MacroFigureDto } from '../../models/macro/MacroFigureDto.model';

export const macroApi = apiSlice.injectEndpoints({
  endpoints: (build) => ({
    getMacroSnapshot: build.query<ApiResponse<MacroFigureDto[]>, void>({
      query: () => '/macro/snapshot',
    }),
  }),
});

export const { useGetMacroSnapshotQuery } = macroApi;
