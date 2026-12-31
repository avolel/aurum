import type { UserProfileDto } from './UserProfileDto.model';

/** Matches Aurum.App.SharedKernel.Constants.UserRoles */
export type UserRole = 'Admin' | 'User';

/** Matches Aurum.App.SharedKernel.Constants.UserStatuses */
export type UserStatus = 'Active' | 'Locked' | 'Deactivated';

/** Matches Aurum.App.DTOs.Users.UserDto */
export interface UserDto {
  id: number;
  userName: string;
  role: UserRole;
  status: UserStatus;
  createdAt: string;
  mustChangePassword: boolean;
  profile: UserProfileDto | null;
}
