/** Matches Aurum.App.DTOs.Prices.PriceTickDto */
export interface PriceTickDto {
  observedAt: string;
  receivedAt: string;
  mid: number;
  bid: number | null;
  ask: number | null;
  sourceCode: string;
}
