import { Service, inject } from '@angular/core';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { firstValueFrom, Observable } from 'rxjs';
import { IApiResult } from '../interfaces/IAuth';
import { IOptimizationRun, IOptimizationRunSummary } from '../interfaces/ICvOptimization';
import { environment } from '../../environments/environment';

const API_URL = `${environment.apiBaseUrl}/cv-optimizations`;

@Service()
export class CvOptimizationService {
  private readonly http = inject(HttpClient);

  async start(file: File, jobDescription: string): Promise<IOptimizationRun> {
    const formData = new FormData();
    formData.append('cv', file);
    formData.append('jobDescription', jobDescription);

    const res = await this.request<IOptimizationRun>(
      this.http.post<IApiResult<IOptimizationRun>>(API_URL, formData),
      'Failed to start optimization.',
    );

    if (!res) {
      throw new Error('Failed to start optimization.');
    }

    return res;
  }

  async getRun(runId: string): Promise<IOptimizationRun> {
    const res = await this.request<IOptimizationRun>(
      this.http.get<IApiResult<IOptimizationRun>>(`${API_URL}/${runId}`),
      'Failed to load optimization.',
    );

    if (!res) {
      throw new Error('Failed to load optimization.');
    }

    return res;
  }

  async listRuns(): Promise<IOptimizationRunSummary[]> {
    const res = await this.request<IOptimizationRunSummary[]>(
      this.http.get<IApiResult<IOptimizationRunSummary[]>>(API_URL),
      'Failed to load optimization history.',
    );

    return res ?? [];
  }

  async deleteRun(runId: string): Promise<void> {
    await this.request<unknown>(
      this.http.delete<IApiResult<unknown>>(`${API_URL}/${runId}`),
      'Failed to delete optimization.',
    );
  }

  // ---------- helpers ----------

  private async request<T>(
    call: Observable<IApiResult<T>>,
    fallback: string,
  ): Promise<T | undefined> {
    try {
      const res = await firstValueFrom(call);
      if (!res.success) {
        throw new Error(this.messageOf(res) || fallback);
      }
      return res.data;
    } catch (err) {
      if (err instanceof Error && !(err instanceof HttpErrorResponse)) {
        throw err;
      }
      console.error('CV optimization request failed:', err);
      throw new Error(this.messageOfError(err) || fallback);
    }
  }

  private messageOf(res: IApiResult<unknown>): string {
    return res.errors?.[0] ?? res.message ?? '';
  }

  private messageOfError(error: unknown): string {
    if (!(error instanceof HttpErrorResponse)) {
      return error instanceof Error ? error.message : '';
    }

    const body = error.error as
      | { message?: string; errors?: unknown }
      | null;

    if (body && typeof body === 'object') {
      if (typeof body.message === 'string' && body.message) {
        return body.message;
      }
      if (body.errors && typeof body.errors === 'object' && !Array.isArray(body.errors)) {
        const first = Object.values(body.errors as Record<string, unknown>)[0];
        if (Array.isArray(first) && first[0]) {
          return String(first[0]);
        }
      }
      if (Array.isArray(body.errors) && body.errors[0]) {
        return String(body.errors[0]);
      }
    }

    return error.status === 0
      ? 'Network error — the API is unreachable. Is it running?'
      : `Request failed (HTTP ${error.status}).`;
  }
}
