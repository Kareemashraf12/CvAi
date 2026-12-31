using System.Threading.RateLimiting;
using CvAi.Application.Common.Settings;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Http;

namespace CvAi.API.Extensions;

public static class RateLimitingExtensions
{
    public static IServiceCollection AddCvOptimizationRateLimiting(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var aiServiceSettings = configuration
            .GetSection(AiServiceSettings.SectionName)
            .Get<AiServiceSettings>()
            ?? new AiServiceSettings();

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            options.AddPolicy("cv-optimization", httpContext =>
            {
                var userId = httpContext.User.FindFirst(
                    System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;

                var partitionKey = !string.IsNullOrWhiteSpace(userId)
                    ? $"user:{userId}"
                    : $"ip:{httpContext.Connection.RemoteIpAddress}";

                return RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey,
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = Math.Max(aiServiceSettings.MaxRunsPerUserPerDay, 1),
                        Window = TimeSpan.FromDays(1),
                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                        QueueLimit = 0
                    });
            });
        });

        return services;
    }

    public static WebApplication UseCvOptimizationRateLimiting(this WebApplication app)
    {
        app.UseRateLimiter();
        return app;
    }
}
