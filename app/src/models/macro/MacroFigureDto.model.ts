/** Matches Aurum.App.DTOs.Macro.MacroFigureDto */
export interface MacroFigureDto {
  code: string;
  title: string;
  units: string | null;
  value: number;
  observedOn: string;
  releasedAt: string | null;
  ageDays: number;
}
