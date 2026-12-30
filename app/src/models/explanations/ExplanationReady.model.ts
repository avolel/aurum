import type { ExplanationStatus } from './ExplanationListItemDto.model';

/** Matches Aurum.Api.Hubs.ExplanationReady */
export interface ExplanationReady {
  symbol: string;
  explanationId: number;
  status: Extract<ExplanationStatus, 'Published' | 'AwaitingConfirmation'>;
}
