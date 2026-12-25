/** Matches Aurum.App.DTOs.Prices.LivePriceDto */
export interface LivePriceDto {
  symbol: string;
  mid: number;
  bid: number | null;
  ask: number | null;
  observedAt: string;
  receivedAt: string;
  sourceCode: string;
  isFallback: boolean;
  attemptedSources: string[];
  ageSeconds: number;
  isStale: boolean;
}
