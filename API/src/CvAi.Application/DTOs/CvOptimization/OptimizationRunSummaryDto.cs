namespace CvAi.Application.DTOs.CvOptimization;

public sealed class OptimizationRunSummaryDto
{
    public Guid Id { get; init; }

    public string Status { get; init; } = string.Empty;

    public string SourceFileName { get; init; } = string.Empty;

    public string SourceFormat { get; init; } = string.Empty;

    public string? OutputFormat { get; init; }

    public double? Score { get; init; }

    public DateTime CreatedAtUtc { get; init; }

    public DateTime? CompletedAtUtc { get; init; }
}
