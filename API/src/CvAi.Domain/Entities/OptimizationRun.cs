namespace CvAi.Domain.Entities;

public sealed class OptimizationRun
{
    public Guid Id { get; set; }

    public string UserId { get; set; } = string.Empty;

    public OptimizationRunStatus Status { get; set; }

    public string SourceFileName { get; set; } = string.Empty;

    public string SourceFormat { get; set; } = string.Empty;

    public string? OptimizedKey { get; set; }

    public string? OutputFormat { get; set; }

    public double? Score { get; set; }

    public string? OptimizationSummary { get; set; }

    public string? CritiqueHistory { get; set; }

    public string? ErrorMessage { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime? CompletedAtUtc { get; set; }
}
