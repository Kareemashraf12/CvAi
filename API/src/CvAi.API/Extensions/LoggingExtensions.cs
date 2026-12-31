using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Serilog;

namespace CvAi.API.Extensions;

public static class LoggingExtensions
{
    public static WebApplicationBuilder AddStructuredLogging(
        this WebApplicationBuilder builder)
    {
        builder.Host.UseSerilog((context, services, configuration) =>
            configuration.ReadFrom.Configuration(context.Configuration)
                .ReadFrom.Services(services)
                .Enrich.FromLogContext());

        return builder;
    }

    public static WebApplication UseStructuredLogging(this WebApplication app)
    {
        app.UseSerilogRequestLogging();
        return app;
    }
}
