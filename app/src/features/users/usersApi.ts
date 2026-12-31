import { apiSlice } from '../../services/api';
import type { ApiResponse } from '../../models/common/ApiResponse.model';
import type { UserDto, UserRole, UserStatus } from '../../models/users/UserDto.model';
import type { UserProfileDto } from '../../models/users/UserProfileDto.model';

export const usersApi = apiSlice.injectEndpoints({
  endpoints: (build) => ({
    getUsers: build.query<ApiResponse<UserDto[]>, void>({
      query: () => '/users',
      providesTags: ['User'],
    }),
    setUserStatus: build.mutation<ApiResponse<boolean>, { id: number; status: UserStatus }>({
      query: ({ id, status }) => ({ url: `/users/${id}/status`, method: 'PUT', body: { status } }),
      invalidatesTags: ['User'],
    }),
    setUserPassword: build.mutation<ApiResponse<boolean>, { id: number; newPassword: string }>({
      query: ({ id, newPassword }) => ({ url: `/users/${id}/password`, method: 'PUT', body: { newPassword } }),
    }),
    createUser: build.mutation<ApiResponse<UserDto>, { userName: string; password: string; role: UserRole }>({
      query: (body) => ({ url: '/users', method: 'POST', body }),
      invalidatesTags: ['User'],
    }),
    changeOwnPassword: build.mutation<ApiResponse<boolean>, { currentPassword: string; newPassword: string }>({
      query: (body) => ({ url: '/users/me/password', method: 'PUT', body }),
    }),
    completeSetup: build.mutation<ApiResponse<boolean>, { newPassword: string; profile: UserProfileDto }>({
      query: (body) => ({ url: '/users/me/setup', method: 'PUT', body }),
      invalidatesTags: ['User'],
    }),
    saveOwnProfile: build.mutation<ApiResponse<boolean>, UserProfileDto>({
      query: (body) => ({ url: '/users/me/profile', method: 'PUT', body }),
      invalidatesTags: ['User'],
    }),
    signOutEveryoneElse: build.mutation<ApiResponse<boolean>, void>({
      query: () => ({ url: '/sessions', method: 'DELETE' }),
    }),
  }),
});

export const {
  useGetUsersQuery,
  useSetUserStatusMutation,
  useSetUserPasswordMutation,
  useSignOutEveryoneElseMutation,
  useCreateUserMutation,
  useChangeOwnPasswordMutation,
  useCompleteSetupMutation,
  useSaveOwnProfileMutation,
} = usersApi;
