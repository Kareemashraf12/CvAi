using CvAi.Application.Common.Settings;
using CvAi.Infrastructure;
namespace CvAi.API.Extensions;

public static class AiServiceExtensions
{

    public static IServiceCollection AddAiService(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var aiServiceSettings = configuration
            .GetSection(AiServiceSettings.SectionName)
            .Get<AiServiceSettings>()
            ?? new AiServiceSettings();

        if (!Uri.TryCreate(aiServiceSettings.BaseUrl, UriKind.Absolute, out _))
            throw new InvalidOperationException("AiService BaseUrl must be an absolute URL.");

        if (aiServiceSettings.TimeoutSeconds <= 0)
            throw new InvalidOperationException("AiService TimeoutSeconds must be positive.");

        if (aiServiceSettings.MaxCvFileSizeInBytes <= 0)
            throw new InvalidOperationException("AiService MaxCvFileSizeInBytes must be positive.");

        if (aiServiceSettings.MaxJobDescriptionLength <= 0)
            throw new InvalidOperationException("AiService MaxJobDescriptionLength must be positive.");

        if (aiServiceSettings.AllowedExtensions is null ||
            aiServiceSettings.AllowedExtensions.Length == 0)
        {
            throw new InvalidOperationException("AiService AllowedExtensions must not be empty.");
        }

        if (aiServiceSettings.MaxRunsPerUserPerDay <= 0)
            throw new InvalidOperationException("AiService MaxRunsPerUserPerDay must be positive.");

        services.AddCvOptimizationServices(aiServiceSettings);

        return services;
    }
}
