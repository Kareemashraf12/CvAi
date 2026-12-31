export type OptimizationRunStatus = 'Pending' | 'Running' | 'Completed' | 'Failed';

export interface IOptimizationRun {
  id: string;
  status: OptimizationRunStatus;
  sourceFileName: string;
  sourceFormat: string;
  outputFormat: string | null;
  score: number | null;
  optimizationSummary: string | null;
  critiqueHistory: string | null;
  downloadUrl: string | null;
  errorMessage: string | null;
  createdAtUtc: string;
  completedAtUtc: string | null;
}

export interface IOptimizationRunSummary {
  id: string;
  status: OptimizationRunStatus;
  sourceFileName: string;
  sourceFormat: string;
  outputFormat: string | null;
  score: number | null;
  createdAtUtc: string;
  completedAtUtc: string | null;
}
