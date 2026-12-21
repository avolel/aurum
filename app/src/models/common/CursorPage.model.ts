/** Matches Aurum.App.SharedKernel.Common.CursorPage<T> */
export interface CursorPage<T> {
  items: T[];
  nextCursor: string | null;
}
