using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using CvAi.Application.Abstractions.CvOptimization;
using CvAi.Application.Abstractions.Email;
using CvAi.Application.Abstractions.Files;
using CvAi.Application.Common.Models;
using CvAi.Application.Common.Settings;
using CvAi.Application.DTOs.CvOptimization;
using CvAi.Domain.Entities;
using CvAi.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CvAi.Infrastructure.CvOptimization.Services;

public sealed class CvOptimizationService : ICvOptimizationService
{
    public const string HttpClientName = "AiService";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly ApplicationDbContext _context;
    private readonly IDocumentStorageService _storageService;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly AiServiceSettings _settings;
    private readonly IEmailService _emailService;
    private readonly ILogger<CvOptimizationService> _logger;

    public CvOptimizationService(
        ApplicationDbContext context,
        IDocumentStorageService storageService,
        IHttpClientFactory httpClientFactory,
        AiServiceSettings settings,
        IEmailService emailService,
        ILogger<CvOptimizationService> logger)
    {
        _context = context;
        _storageService = storageService;
        _httpClientFactory = httpClientFactory;
        _settings = settings;
        _emailService = emailService;
        _logger = logger;
    }

    public async Task<ApiResponse<OptimizationRunDto>> StartAsync(
        string userId,
        Stream fileStream,
        string fileName,
        string contentType,
        long fileSize,
        string jobDescription,
        CancellationToken cancellationToken = default)
    {
        var extension = Path.GetExtension(fileName ?? string.Empty).ToLowerInvariant();
        var allowedExtensions = _settings.AllowedExtensions
            .Select(x => x.ToLowerInvariant())
            .ToArray();

        if (string.IsNullOrWhiteSpace(fileName) || !allowedExtensions.Contains(extension))
        {
            return ApiResponse<OptimizationRunDto>.Fail(
                $"Unsupported CV file type '{extension}'. Allowed types: {string.Join(", ", allowedExtensions)}.");
        }

        if (fileSize <= 0)
            return ApiResponse<OptimizationRunDto>.Fail("The uploaded CV file is empty.");

        if (fileSize > _settings.MaxCvFileSizeInBytes)
        {
            return ApiResponse<OptimizationRunDto>.Fail(
                $"CV file must not exceed {_settings.MaxCvFileSizeInBytes / (1024 * 1024)} MB.");
        }

        var jobDescriptionText = jobDescription?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(jobDescriptionText))
            return ApiResponse<OptimizationRunDto>.Fail("A job description is required.");

        if (jobDescriptionText.Length > _settings.MaxJobDescriptionLength)
        {
            return ApiResponse<OptimizationRunDto>.Fail(
                $"Job description must not exceed {_settings.MaxJobDescriptionLength} characters.");
        }

        var todayStartUtc = DateTime.UtcNow.Date;
        var runsToday = await _context.OptimizationRuns
            .AsNoTracking()
            .CountAsync(
                x => x.UserId == userId && x.CreatedAtUtc >= todayStartUtc,
                cancellationToken);

        if (runsToday >= _settings.MaxRunsPerUserPerDay)
        {
            return ApiResponse<OptimizationRunDto>.Fail(
                "You have reached today's optimization limit. Please try again tomorrow.");
        }

        var run = new OptimizationRun
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Status = OptimizationRunStatus.Pending,
            SourceFileName = fileName,
            SourceFormat = extension == ".docx" ? "markdown" : "latex",
            CreatedAtUtc = DateTime.UtcNow
        };

        _context.OptimizationRuns.Add(run);
        await _context.SaveChangesAsync(cancellationToken);

        try
        {
            var inputKey = $"optimizations/{userId}/{run.Id}/input{extension}";
            var optimizedKey = $"optimizations/{userId}/{run.Id}/optimized.tex";

            await _storageService.UploadAsync(
                inputKey,
                fileStream,
                string.IsNullOrWhiteSpace(contentType) ? "application/octet-stream" : contentType,
                cancellationToken);

            await _storageService.UploadAsync(
                optimizedKey,
                new MemoryStream(Encoding.UTF8.GetBytes("pending")),
                "text/plain; charset=utf-8",
                cancellationToken);

            // EF Core wraps one SaveChanges call in a transaction, so the run
            // update and job insert below commit atomically.
            run.OptimizedKey = optimizedKey;

            _context.OptimizationRunJobs.Add(new OptimizationRunJob
            {
                Id = Guid.NewGuid(),
                RunId = run.Id,
                JobDescription = jobDescriptionText,
                InputKey = inputKey,
                OutputKey = optimizedKey,
                CreatedAtUtc = DateTime.UtcNow
            });

            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed to stage optimization run {RunId} for user {UserId}.",
                run.Id,
                userId);

            run.Status = OptimizationRunStatus.Failed;
            run.ErrorMessage = "Failed to stage the uploaded CV. Please try again.";
            run.CompletedAtUtc = DateTime.UtcNow;
            await _context.SaveChangesAsync(cancellationToken);

            return ApiResponse<OptimizationRunDto>.Fail(run.ErrorMessage);
        }

        _logger.LogInformation(
            "Queued optimization run {RunId} for user {UserId} ({FileName}, {FileSize} bytes).",
            run.Id,
            userId,
            fileName,
            fileSize);

        return ApiResponse<OptimizationRunDto>.Ok(
            await ToRunDtoAsync(run, cancellationToken),
            "Optimization queued.");
    }

    public async Task<ApiResponse<OptimizationRunDto>> GetAsync(
        string userId,
        Guid runId,
        CancellationToken cancellationToken = default)
    {
        var run = await _context.OptimizationRuns
            .AsNoTracking()
            .FirstOrDefaultAsync(
                x => x.Id == runId && x.UserId == userId,
                cancellationToken);

        if (run is null)
            return ApiResponse<OptimizationRunDto>.Fail("Optimization run was not found.");

        return ApiResponse<OptimizationRunDto>.Ok(
            await ToRunDtoAsync(run, cancellationToken),
            "Optimization run retrieved successfully.");
    }

    public async Task<ApiResponse<IReadOnlyList<OptimizationRunSummaryDto>>> ListAsync(
        string userId,
        CancellationToken cancellationToken = default)
    {
        var runs = await _context.OptimizationRuns
            .AsNoTracking()
            .Where(x => x.UserId == userId)
            .OrderByDescending(x => x.CreatedAtUtc)
            .Take(100)
            .ToListAsync(cancellationToken);

        IReadOnlyList<OptimizationRunSummaryDto> summaries = runs
            .Select(x => new OptimizationRunSummaryDto
            {
                Id = x.Id,
                Status = x.Status.ToString(),
                SourceFileName = x.SourceFileName,
                SourceFormat = x.SourceFormat,
                OutputFormat = x.OutputFormat,
                Score = x.Score,
                CreatedAtUtc = x.CreatedAtUtc,
                CompletedAtUtc = x.CompletedAtUtc
            })
            .ToList();

        return ApiResponse<IReadOnlyList<OptimizationRunSummaryDto>>.Ok(
            summaries,
            "Optimization runs retrieved successfully.");
    }

    public async Task<ApiResponse> DeleteAsync(
        string userId,
        Guid runId,
        CancellationToken cancellationToken = default)
    {
        var run = await _context.OptimizationRuns
            .FirstOrDefaultAsync(
                x => x.Id == runId && x.UserId == userId,
                cancellationToken);

        if (run is null)
            return ApiResponse.Fail("Optimization run was not found.");

        var optimizedKey = run.OptimizedKey;

        _context.OptimizationRuns.Remove(run);
        await _context.SaveChangesAsync(cancellationToken);

        if (!string.IsNullOrWhiteSpace(optimizedKey))
        {
            try
            {
                await _storageService.DeleteAsync(optimizedKey, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "Failed to delete optimized CV {OptimizedKey} for run {RunId}.",
                    optimizedKey,
                    run.Id);
            }
        }

        return ApiResponse.Ok("Optimization run deleted successfully.");
    }

    public async Task ProcessPendingAsync(CancellationToken cancellationToken = default)
    {
        var pendingRunIds = await _context.OptimizationRuns
            .AsNoTracking()
            .Where(x => x.Status == OptimizationRunStatus.Pending)
            .OrderBy(x => x.CreatedAtUtc)
            .Select(x => x.Id)
            .Take(3)
            .ToListAsync(cancellationToken);

        foreach (var runId in pendingRunIds)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var claimed = await TryClaimAsync(runId, cancellationToken);

            if (!claimed)
                continue;

            await ProcessRunAsync(runId, cancellationToken);
        }
    }

    private async Task<bool> TryClaimAsync(
        Guid runId,
        CancellationToken cancellationToken)
    {
        var run = await _context.OptimizationRuns
            .FirstOrDefaultAsync(
                x => x.Id == runId && x.Status == OptimizationRunStatus.Pending,
                cancellationToken);

        if (run is null)
            return false;

        // The background worker is single-threaded, so this load-and-save
        // claim is race-free for the current single-instance deployment.
        run.Status = OptimizationRunStatus.Running;
        await _context.SaveChangesAsync(cancellationToken);

        return true;
    }

    private async Task ProcessRunAsync(
        Guid runId,
        CancellationToken cancellationToken)
    {
        var run = await _context.OptimizationRuns
            .FirstOrDefaultAsync(x => x.Id == runId, cancellationToken);

        if (run is null)
            return;

        var job = await _context.OptimizationRunJobs
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.RunId == runId, cancellationToken);

        if (job is null)
        {
            await MarkFailedAsync(
                run,
                "Optimization job data was not found.",
                cancellationToken);
            return;
        }

        try
        {
            await using var inputStream = await _storageService.DownloadAsync(
                job.InputKey,
                cancellationToken);

            var inputBytes = await ReadAllBytesAsync(inputStream, cancellationToken);

            var agentResult = await CallAgentAsync(
                inputBytes,
                Path.GetFileName(job.InputKey),
                job.JobDescription,
                run.UserId,
                cancellationToken);

            using var outputStream = new MemoryStream(
                Encoding.UTF8.GetBytes(agentResult.OptimizedCv));

            await _storageService.UploadAsync(
                job.OutputKey,
                outputStream,
                "text/plain; charset=utf-8",
                cancellationToken);

            run.Status = OptimizationRunStatus.Completed;
            run.Score = agentResult.Score;
            run.OptimizationSummary = agentResult.OptimizationSummary;
            run.CritiqueHistory = agentResult.CritiqueHistory;
            run.SourceFormat = agentResult.SourceFormat;
            run.OutputFormat = agentResult.OutputFormat;
            run.CompletedAtUtc = DateTime.UtcNow;
            run.ErrorMessage = null;

            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "Completed optimization run {RunId} for user {UserId} with score {Score}.",
                run.Id,
                run.UserId,
                run.Score);

            await NotifyCompletionAsync(run, cancellationToken);
        }
        catch (AiServiceUnavailableException ex)
        {
            _logger.LogError(
                ex,
                "AI service unavailable while processing run {RunId}.",
                run.Id);

            await MarkFailedAsync(run, ex.Message, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed to process optimization run {RunId}.",
                run.Id);

            await MarkFailedAsync(
                run,
                "Optimization failed. Please try again.",
                cancellationToken);
        }
    }

    private async Task<CvOptimizationResultDto> CallAgentAsync(
        byte[] inputBytes,
        string fileName,
        string jobDescription,
        string userId,
        CancellationToken cancellationToken)
    {
        using var content = new MultipartFormDataContent
        {
            { new StringContent(jobDescription), "jd" }
        };

        var fileContent = new ByteArrayContent(inputBytes);
        fileContent.Headers.ContentType =
            MediaTypeHeaderValue.TryParse("application/octet-stream", out var mediaType)
                ? mediaType
                : new MediaTypeHeaderValue("application/octet-stream");
        content.Add(fileContent, "cv", fileName);

        var client = _httpClientFactory.CreateClient(HttpClientName);

        HttpResponseMessage response;
        try
        {
            response = await client.PostAsync("/agent_call", content, cancellationToken);
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogError(ex, "AI service timed out while optimizing CV for user {UserId}.", userId);
            throw new AiServiceUnavailableException(
                "The CV optimization service timed out. Please try again.", ex);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "AI service request failed for user {UserId}.", userId);
            throw new AiServiceUnavailableException(
                "The CV optimization service is unavailable. Please try again later.", ex);
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                var errorBody = await response.Content.ReadAsStringAsync(cancellationToken);
                _logger.LogWarning(
                    "AI service returned {StatusCode} for user {UserId}: {Body}",
                    (int)response.StatusCode,
                    userId,
                    Truncate(errorBody, 500));

                throw new AiServiceUnavailableException(
                    "The CV optimization service failed to process this request. Please try again.");
            }

            AgentCallResponse? agentResult;
            try
            {
                agentResult = await response.Content.ReadFromJsonAsync<AgentCallResponse>(
                    JsonOptions,
                    cancellationToken);
            }
            catch (Exception ex) when (ex is JsonException or NotSupportedException)
            {
                _logger.LogError(ex, "AI service returned an unreadable response for user {UserId}.", userId);
                throw new AiServiceUnavailableException(
                    "The CV optimization service returned an unexpected response.", ex);
            }

            if (agentResult is null || string.IsNullOrWhiteSpace(agentResult.OptimizedCv))
            {
                _logger.LogWarning(
                    "AI service returned an empty result for user {UserId}.", userId);
                throw new AiServiceUnavailableException(
                    "The CV optimization service returned an empty result. Please try again.");
            }

            return new CvOptimizationResultDto
            {
                Score = agentResult.Score,
                OptimizationSummary = agentResult.OptimizationSummary ?? string.Empty,
                CritiqueHistory = agentResult.CritiqueHistory ?? string.Empty,
                OptimizedCv = agentResult.OptimizedCv,
                SourceFormat = agentResult.SourceFormat ?? string.Empty,
                OutputFormat = agentResult.OutputFormat ?? string.Empty
            };
        }
    }

    private async Task MarkFailedAsync(
        OptimizationRun run,
        string message,
        CancellationToken cancellationToken)
    {
        run.Status = OptimizationRunStatus.Failed;
        run.ErrorMessage = message;
        run.CompletedAtUtc = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogWarning(
            "Optimization run {RunId} failed: {Message}",
            run.Id,
            message);
    }

    private async Task NotifyCompletionAsync(
        OptimizationRun run,
        CancellationToken cancellationToken)
    {
        try
        {
            var user = await _context.Users
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == run.UserId, cancellationToken);

            if (string.IsNullOrWhiteSpace(user?.Email))
                return;

            var scoreText = run.Score.HasValue
                ? $"Score: {Math.Round(run.Score.Value * 100)}%"
                : "Completed";

            await _emailService.SendEmailAsync(
                user.Email,
                "Your optimized CV is ready",
                $"Your CV optimization is complete.\n\n{scoreText}\n\n" +
                "Open CVPilot to view and download your optimized CV.",
                cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Failed to send completion email for optimization run {RunId}.",
                run.Id);
        }
    }

    private async Task<OptimizationRunDto> ToRunDtoAsync(
        OptimizationRun run,
        CancellationToken cancellationToken)
    {
        string? downloadUrl = null;

        if (run.Status == OptimizationRunStatus.Completed &&
            !string.IsNullOrWhiteSpace(run.OptimizedKey))
        {
            downloadUrl = await _storageService.GetDownloadUrlAsync(
                run.OptimizedKey,
                cancellationToken);
        }

        return new OptimizationRunDto
        {
            Id = run.Id,
            Status = run.Status.ToString(),
            SourceFileName = run.SourceFileName,
            SourceFormat = run.SourceFormat,
            OutputFormat = run.OutputFormat,
            Score = run.Score,
            OptimizationSummary = run.OptimizationSummary,
            CritiqueHistory = run.CritiqueHistory,
            DownloadUrl = downloadUrl,
            ErrorMessage = run.ErrorMessage,
            CreatedAtUtc = run.CreatedAtUtc,
            CompletedAtUtc = run.CompletedAtUtc
        };
    }

    private static async Task<byte[]> ReadAllBytesAsync(
        Stream stream,
        CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer, cancellationToken);
        return buffer.ToArray();
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];

    /// <summary>
    /// Shape of the Python service's <c>POST /agent_call</c> response
    /// (snake_case JSON in <c>AI/src/api/agent.py</c>).
    /// </summary>
    private sealed class AgentCallResponse
    {
        [JsonPropertyName("score")]
        public double? Score { get; set; }

        [JsonPropertyName("optimization_summary")]
        public string? OptimizationSummary { get; set; }

        [JsonPropertyName("critique_history")]
        public string? CritiqueHistory { get; set; }

        [JsonPropertyName("optimized_cv")]
        public string? OptimizedCv { get; set; }

        [JsonPropertyName("source_format")]
        public string? SourceFormat { get; set; }

        [JsonPropertyName("output_format")]
        public string? OutputFormat { get; set; }
    }
}
