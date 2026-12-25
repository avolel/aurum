/** Matches Aurum.App.SharedKernel.Constants.PriceEventDirection */
export type PriceEventDirection = 'Up' | 'Down';

/** Matches Aurum.App.DTOs.Prices.PriceEventDto */
export interface PriceEventDto {
  symbol: string;
  detectedAt: string;
  windowCode: string;
  windowStartedAt: string;
  windowEndedAt: string;
  direction: PriceEventDirection;
  startMid: number;
  endMid: number;
  deltaAbsolute: number;
  deltaPercent: number;
  velocityPercentPerMinute: number;
  volatility: number | null;
  sampleCount: number;
  sourceCode: string;
  baselineSourceCode: string;
  isCrossSource: boolean;
  thresholdProfile: string;
  triggeredRule: string;
}
