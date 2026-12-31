using CvAi.Application.Common.Models;
using CvAi.Application.DTOs.CvOptimization;

namespace CvAi.Application.Abstractions.CvOptimization;

public interface ICvOptimizationService
{
    Task<ApiResponse<OptimizationRunDto>> StartAsync(
        string userId,
        Stream fileStream,
        string fileName,
        string contentType,
        long fileSize,
        string jobDescription,
        CancellationToken cancellationToken = default);

    Task<ApiResponse<OptimizationRunDto>> GetAsync(
        string userId,
        Guid runId,
        CancellationToken cancellationToken = default);

    Task<ApiResponse<IReadOnlyList<OptimizationRunSummaryDto>>> ListAsync(
        string userId,
        CancellationToken cancellationToken = default);

    Task<ApiResponse> DeleteAsync(
        string userId,
        Guid runId,
        CancellationToken cancellationToken = default);

    Task ProcessPendingAsync(CancellationToken cancellationToken = default);
}
