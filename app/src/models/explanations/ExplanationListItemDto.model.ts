import type { PriceEventDirection } from '../prices/PriceEventDto.model';

/** Matches Aurum.App.SharedKernel.Constants.ExplanationStatus */
export type ExplanationStatus = 'Waiting' | 'Published' | 'AwaitingConfirmation' | 'Failed';

/** Matches Aurum.App.DTOs.Explanations.ExplanationListItemDto */
export interface ExplanationListItemDto {
  id: number;
  symbol: string;
  direction: PriceEventDirection;
  moveStartedAt: string;
  moveLastEventAt: string;
  largestDeltaPercent: number | null;
  status: ExplanationStatus;
  reason: string | null;
  mainCause: string | null;
  confidence: number | null;
  checkScore: number | null;
  summary: string | null;
  queuedAt: string;
  finishedAt: string | null;
}
