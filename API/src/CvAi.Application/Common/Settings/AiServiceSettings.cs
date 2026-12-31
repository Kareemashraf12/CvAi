namespace CvAi.Application.Common.Settings;

public sealed class AiServiceSettings
{
    public const string SectionName = "AiService";

    public string BaseUrl { get; set; } = "http://localhost:8000";

    public int TimeoutSeconds { get; set; } = 600;

    public long MaxCvFileSizeInBytes { get; set; } = 10 * 1024 * 1024;

    public int MaxJobDescriptionLength { get; set; } = 20_000;

    public string[] AllowedExtensions { get; set; } =
    [
        ".docx",
        ".tex",
        ".tax"
    ];

    public int MaxRunsPerUserPerDay { get; set; } = 20;
}
