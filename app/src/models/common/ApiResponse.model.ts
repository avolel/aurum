/** Matches Aurum.App.SharedKernel.Common.ApiResponse<T> */
export interface ApiResponse<T> {
  success: boolean;
  data: T | null;
  message: string | null;
  statusCode: number;
  errors: Record<string, string[]> | null;
}
