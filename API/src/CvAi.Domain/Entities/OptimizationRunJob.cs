namespace CvAi.Domain.Entities;

public sealed class OptimizationRunJob
{
    public Guid Id { get; set; }

    public Guid RunId { get; set; }

    public string JobDescription { get; set; } = string.Empty;

    public string InputKey { get; set; } = string.Empty;

    public string OutputKey { get; set; } = string.Empty;

    public DateTime CreatedAtUtc { get; set; }
}
