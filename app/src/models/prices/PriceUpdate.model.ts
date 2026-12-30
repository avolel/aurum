/** Matches Aurum.Api.Hubs.QuoteMessage. `age` is a C# TimeSpan, sent as "hh:mm:ss.fffffff". */
export interface QuoteMessage {
  mid: number;
  bid: number | null;
  ask: number | null;
  observedAt: string;
  sourceCode: string;
  isFallback: boolean;
  age: string;
  isStale: boolean;
}

/** Matches Aurum.Api.Hubs.WindowMessage */
export interface WindowMessage {
  deltaPercent: number;
  deltaAbsolute: number;
  velocityPercentPerMinute: number;
  volatility: number | null;
  sampleCount: number;
  crossSource: boolean;
  startedAt: string;
  endedAt: string;
}

/** Matches Aurum.App.Infrastructure.Pricing.Deltas.DeltaWindow codes, shortest first */
export type WindowCode = '1m' | '5m' | '15m' | '1h' | '4h' | '1d';

/** Matches Aurum.Api.Hubs.PriceUpdate. A null quote means connected with no price yet; a null window means no answer, never zero (D-17). */
export interface PriceUpdate {
  symbol: string;
  quote: QuoteMessage | null;
  windows: Record<WindowCode, WindowMessage | null>;
}
