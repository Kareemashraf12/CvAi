import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  OnInit,
  inject,
  signal,
} from '@angular/core';
import {
  FormControl,
  FormGroup,
  NonNullableFormBuilder,
  ReactiveFormsModule,
  Validators,
} from '@angular/forms';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { CvOptimizationService } from '../../services/cv-optimization.service';
import {
  IOptimizationRun,
  IOptimizationRunSummary,
} from '../../interfaces/ICvOptimization';
import { firstErrorMessage } from '../../utils/form-validation';

// Mirrors the .NET AiServiceSettings defaults; the API re-validates.
const MAX_CV_SIZE_BYTES = 10 * 1024 * 1024;
const ALLOWED_CV_EXTENSIONS = ['.docx', '.tex', '.tax'];
const MAX_JOB_DESCRIPTION_LENGTH = 20_000;
const POLL_INTERVAL_MS = 3000;

@Component({
  selector: 'app-optimize',
  imports: [ReactiveFormsModule],
  templateUrl: './optimize.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Optimize implements OnInit {
  private readonly optimizationService = inject(CvOptimizationService);
  private readonly formBuilder = inject(NonNullableFormBuilder);
  private readonly destroyRef = inject(DestroyRef);

  readonly form: FormGroup<{
    jobDescription: FormControl<string>;
  }> = this.formBuilder.group({
    jobDescription: [
      '',
      [Validators.required, Validators.maxLength(MAX_JOB_DESCRIPTION_LENGTH)],
    ],
  });

  readonly cvFile = signal<File | null>(null);
  readonly fileError = signal<string | null>(null);

  readonly submitting = signal(false);
  readonly elapsedSeconds = signal(0);
  readonly error = signal<string | null>(null);
  readonly result = signal<IOptimizationRun | null>(null);

  readonly history = signal<IOptimizationRunSummary[]>([]);
  readonly loadingHistory = signal(false);
  readonly historyError = signal<string | null>(null);
  readonly deletingRunId = signal<string | null>(null);
  readonly openingRunId = signal<string | null>(null);

  readonly dragOver = signal(false);
  readonly jobDescriptionLength = signal(0);

  private elapsedTimer: ReturnType<typeof setInterval> | null = null;
  private pollTimer: ReturnType<typeof setInterval> | null = null;

  constructor() {
    this.destroyRef.onDestroy(() => {
      this.stopElapsedTimer();
      this.stopPolling();
    });

    this.form.controls.jobDescription.valueChanges
      .pipe(takeUntilDestroyed())
      .subscribe((value) => this.jobDescriptionLength.set(value?.length ?? 0));
  }

  ngOnInit(): void {
    void this.loadHistory();
  }

  get jobDescriptionMessage(): string | null {
    return firstErrorMessage(this.form.controls.jobDescription, {
      required: 'Paste the job description you are applying for.',
      maxlength: `Job description must not exceed ${MAX_JOB_DESCRIPTION_LENGTH} characters.`,
    });
  }

  scorePercent(): number | null {
    const score = this.result()?.score;
    return typeof score === 'number' ? Math.round(score * 100) : null;
  }

  /** dashoffset for the score gauge circle (r=34, circumference ≈ 213.6). */
  scoreDashOffset(): number {
    const score = this.result()?.score;
    const fraction = typeof score === 'number' ? Math.min(Math.max(score, 0), 1) : 0;
    return 213.6 * (1 - fraction);
  }

  formatFileSize(bytes: number): string {
    if (bytes < 1024) {
      return `${bytes} B`;
    }
    if (bytes < 1024 * 1024) {
      return `${(bytes / 1024).toFixed(1)} KB`;
    }
    return `${(bytes / (1024 * 1024)).toFixed(1)} MB`;
  }

  formatElapsed(): string {
    const total = this.elapsedSeconds();
    const minutes = Math.floor(total / 60);
    const seconds = total % 60;
    return `${minutes}:${seconds.toString().padStart(2, '0')}`;
  }

  formatCount(value: number): string {
    return value.toLocaleString('en-US');
  }

  formatDate(value: string | null): string {
    if (!value) {
      return '—';
    }
    const date = new Date(value);
    return Number.isNaN(date.getTime()) ? '—' : date.toLocaleDateString();
  }

  formatScore(score: number | null): string {
    return typeof score === 'number' ? `${Math.round(score * 100)}%` : '—';
  }

  statusLabel(status: string): string {
    switch (status) {
      case 'Pending':
        return 'Queued';
      case 'Running':
        return 'Optimizing';
      case 'Completed':
        return 'Completed';
      case 'Failed':
        return 'Failed';
      default:
        return status;
    }
  }

  onFileSelected(event: Event): void {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0] ?? null;
    input.value = '';

    if (file) {
      this.setFile(file);
    }
  }

  onDragOver(event: DragEvent): void {
    event.preventDefault();
    if (!this.submitting()) {
      this.dragOver.set(true);
    }
  }

  onDragLeave(event: DragEvent): void {
    const zone = event.currentTarget as HTMLElement;
    if (!zone.contains(event.relatedTarget as Node)) {
      this.dragOver.set(false);
    }
  }

  onDrop(event: DragEvent): void {
    event.preventDefault();
    this.dragOver.set(false);

    if (this.submitting()) {
      return;
    }

    const file = event.dataTransfer?.files?.[0] ?? null;
    if (file) {
      this.setFile(file);
    }
  }

  private setFile(file: File): void {
    this.fileError.set(null);
    this.error.set(null);

    const extension = file.name.slice(file.name.lastIndexOf('.')).toLowerCase();
    if (!ALLOWED_CV_EXTENSIONS.includes(extension)) {
      this.fileError.set('CV must be a .docx, .tex, or .tax file.');
      return;
    }

    if (file.size > MAX_CV_SIZE_BYTES) {
      this.fileError.set('CV file must not exceed 10 MB.');
      return;
    }

    this.cvFile.set(file);
  }

  removeFile(): void {
    this.cvFile.set(null);
    this.fileError.set(null);
  }

  async onSubmit(): Promise<void> {
    const file = this.cvFile();
    let valid = true;

    if (!file) {
      this.fileError.set('Upload your current CV (.docx, .tex, or .tax).');
      valid = false;
    }

    if (this.form.invalid) {
      this.form.markAllAsTouched();
      valid = false;
    }

    if (!valid || !file) {
      return;
    }

    this.submitting.set(true);
    this.error.set(null);
    this.result.set(null);
    this.startElapsedTimer();

    try {
      const run = await this.optimizationService.start(
        file,
        this.form.getRawValue().jobDescription.trim(),
      );

      if (run.status === 'Completed' || run.status === 'Failed') {
        this.handleTerminalRun(run);
      } else {
        this.startPolling(run.id);
      }
    } catch (e) {
      this.error.set(
        e instanceof Error ? e.message : 'Failed to optimize your CV.',
      );
      this.stopElapsedTimer();
      this.submitting.set(false);
    }
  }

  private startPolling(runId: string): void {
    this.stopPolling();

    this.pollTimer = setInterval(() => {
      void this.pollRun(runId);
    }, POLL_INTERVAL_MS);
  }

  private async pollRun(runId: string): Promise<void> {
    try {
      const run = await this.optimizationService.getRun(runId);

      if (run.status === 'Completed' || run.status === 'Failed') {
        this.stopPolling();
        this.handleTerminalRun(run);
      }
    } catch (e) {
      this.stopPolling();
      this.stopElapsedTimer();
      this.submitting.set(false);
      this.error.set(
        e instanceof Error ? e.message : 'Failed to check optimization status.',
      );
    }
  }

  private handleTerminalRun(run: IOptimizationRun): void {
    this.stopElapsedTimer();
    this.submitting.set(false);

    if (run.status === 'Completed') {
      this.result.set(run);
      document
        .getElementById('optimize-result')
        ?.scrollIntoView({ behavior: 'smooth', block: 'start' });
    } else {
      this.error.set(run.errorMessage || 'Optimization failed. Please try again.');
    }

    void this.loadHistory();
  }

  private stopPolling(): void {
    if (this.pollTimer !== null) {
      clearInterval(this.pollTimer);
      this.pollTimer = null;
    }
  }

  async loadHistory(): Promise<void> {
    this.loadingHistory.set(true);
    this.historyError.set(null);

    try {
      this.history.set(await this.optimizationService.listRuns());
    } catch (e) {
      this.historyError.set(
        e instanceof Error ? e.message : 'Failed to load your optimization history.',
      );
    } finally {
      this.loadingHistory.set(false);
    }
  }

  async openRun(runId: string): Promise<void> {
    this.openingRunId.set(runId);
    this.error.set(null);

    try {
      const run = await this.optimizationService.getRun(runId);

      if (run.status === 'Completed') {
        this.result.set(run);
        document
          .getElementById('optimize-result')
          ?.scrollIntoView({ behavior: 'smooth', block: 'start' });
      } else if (run.status === 'Failed') {
        this.error.set(run.errorMessage || 'Optimization failed. Please try again.');
      } else {
        this.error.set('This optimization is still in progress. Please check History shortly.');
      }
    } catch (e) {
      this.error.set(
        e instanceof Error ? e.message : 'Failed to open optimization.',
      );
    } finally {
      this.openingRunId.set(null);
    }
  }

  async deleteRun(runId: string): Promise<void> {
    this.deletingRunId.set(runId);
    this.historyError.set(null);

    try {
      await this.optimizationService.deleteRun(runId);
      this.history.update((runs) => runs.filter((run) => run.id !== runId));

      if (this.result()?.id === runId) {
        this.result.set(null);
      }
    } catch (e) {
      this.historyError.set(
        e instanceof Error ? e.message : 'Failed to delete optimization.',
      );
    } finally {
      this.deletingRunId.set(null);
    }
  }

  downloadResult(): void {
    const url = this.result()?.downloadUrl;
    if (!url) {
      return;
    }

    window.open(url, '_blank', 'noopener');
  }

  optimizeAnother(): void {
    this.result.set(null);
    this.error.set(null);
    this.cvFile.set(null);
    this.form.reset();
  }

  private startElapsedTimer(): void {
    this.stopElapsedTimer();
    this.elapsedSeconds.set(0);
    this.elapsedTimer = setInterval(() => {
      this.elapsedSeconds.update((value) => value + 1);
    }, 1000);
  }

  private stopElapsedTimer(): void {
    if (this.elapsedTimer !== null) {
      clearInterval(this.elapsedTimer);
      this.elapsedTimer = null;
    }
  }
}
