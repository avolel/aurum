import { apiSlice } from '../../services/api';
import type { ApiResponse } from '../../models/common/ApiResponse.model';
import type { SessionDto } from '../../models/sessions/SessionDto.model';
import type { UserDto } from '../../models/users/UserDto.model';

export const authApi = apiSlice.injectEndpoints({
  endpoints: (build) => ({
    signIn: build.mutation<ApiResponse<SessionDto>, { userName: string; password: string }>({
      query: (body) => ({ url: '/sessions', method: 'POST', body }),
    }),
    signOut: build.mutation<ApiResponse<boolean>, void>({
      query: () => ({ url: '/sessions/current', method: 'DELETE' }),
    }),
    getCurrentUser: build.query<ApiResponse<UserDto>, void>({
      query: () => '/users/me',
      providesTags: ['User'],
    }),
  }),
});

export const { useSignInMutation, useSignOutMutation, useGetCurrentUserQuery } = authApi;
