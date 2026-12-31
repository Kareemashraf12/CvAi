namespace CvAi.Application.DTOs.CvOptimization;

public sealed class OptimizationRunDto
{
    public Guid Id { get; init; }

    public string Status { get; init; } = string.Empty;

    public string SourceFileName { get; init; } = string.Empty;

    public string SourceFormat { get; init; } = string.Empty;

    public string? OutputFormat { get; init; }

    public double? Score { get; init; }

    public string? OptimizationSummary { get; init; }

    public string? CritiqueHistory { get; init; }

    public string? DownloadUrl { get; init; }

    public string? ErrorMessage { get; init; }

    public DateTime CreatedAtUtc { get; init; }

    public DateTime? CompletedAtUtc { get; init; }
}
