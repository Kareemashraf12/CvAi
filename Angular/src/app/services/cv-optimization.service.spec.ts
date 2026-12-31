import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { CvOptimizationService } from './cv-optimization.service';

describe('CvOptimizationService', () => {
  let service: CvOptimizationService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(CvOptimizationService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('start() posts multipart and returns the run', async () => {
    const file = new File(['cv'], 'cv.tex', { type: 'text/x-tex' });
    const promise = service.start(file, 'Backend role');

    const req = httpMock.expectOne((r) => r.url.endsWith('/cv-optimizations'));
    expect(req.request.method).toBe('POST');
    expect(req.request.body instanceof FormData).toBe(true);

    req.flush({
      success: true,
      message: 'Optimization queued.',
      data: {
        id: 'run-1',
        status: 'Pending',
        sourceFileName: 'cv.tex',
        sourceFormat: 'latex',
        outputFormat: null,
        score: null,
        optimizationSummary: null,
        critiqueHistory: null,
        downloadUrl: null,
        errorMessage: null,
        createdAtUtc: '2026-12-31T00:00:00Z',
        completedAtUtc: null,
      },
    });

    const run = await promise;
    expect(run.id).toBe('run-1');
    expect(run.status).toBe('Pending');
  });

  it('listRuns() returns summaries', async () => {
    const promise = service.listRuns();

    const req = httpMock.expectOne((r) => r.url.endsWith('/cv-optimizations'));
    expect(req.request.method).toBe('GET');

    req.flush({
      success: true,
      data: [
        {
          id: 'run-1',
          status: 'Completed',
          sourceFileName: 'cv.tex',
          sourceFormat: 'latex',
          outputFormat: 'latex',
          score: 0.9,
          createdAtUtc: '2026-12-31T00:00:00Z',
          completedAtUtc: '2026-12-31T00:05:00Z',
        },
      ],
    });

    const runs = await promise;
    expect(runs.length).toBe(1);
    expect(runs[0].status).toBe('Completed');
  });

  it('getRun() surfaces backend error messages', async () => {
    const promise = service.getRun('missing');
    const expectation = expect(promise).rejects.toThrow('Optimization run was not found.');

    const req = httpMock.expectOne((r) => r.url.endsWith('/cv-optimizations/missing'));
    req.flush(
      { success: false, message: 'Optimization run was not found.', data: null },
      { status: 400, statusText: 'Bad Request' },
    );

    await expectation;
  });
});
