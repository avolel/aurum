import type { ExplanationListItemDto } from './ExplanationListItemDto.model';

/** Matches Aurum.App.DTOs.Explanations.ExplanationFactorDto */
export interface ExplanationFactorDto {
  cause: string;
  confidence: number;
  isMain: boolean;
}

/** Matches Aurum.App.DTOs.Explanations.ExplanationSourceDto */
export interface ExplanationSourceDto {
  position: number;
  title: string;
  url: string;
  source: string;
  publishedAt: string;
}

/** Matches Aurum.App.DTOs.Explanations.ExplanationDto */
export interface ExplanationDto extends ExplanationListItemDto {
  attempts: number;
  model: string | null;
  modelDigest: string | null;
  ollamaVersion: string | null;
  explainPromptVersion: string | null;
  checkPromptVersion: string | null;
  temperature: number | null;
  seed: number | null;
  contextWindow: number | null;
  sourceCount: number;
  factors: ExplanationFactorDto[];
  sources: ExplanationSourceDto[];
}
