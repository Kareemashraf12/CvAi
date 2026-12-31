using CvAi.API.Extensions;
using CvAi.Infrastructure;
using CvAi.Infrastructure.Identity;

var builder = WebApplication.CreateBuilder(args);

builder.AddAppConfiguration();
builder.AddStructuredLogging();

// --- Authentication & identity ---
builder.Services.AddJwtAuthentication(builder.Configuration);
builder.Services.AddAuthenticationSettings(builder.Configuration);
builder.Services.AddApplicationIdentity();
builder.Services.AddPendingRegistrationSettings(builder.Configuration);
builder.Services.AddPasswordResetSettings(builder.Configuration);

// --- Persistence ---
builder.Services.AddApplicationDatabase(builder.Configuration);

// --- Web pipeline services ---
builder.Services.AddControllers();
builder.Services.AddProblemDetails();
builder.Services.AddSwaggerDocumentation();
builder.Services.AddConfiguredCors(builder.Configuration);
builder.Services.AddApplicationHealthChecks();
builder.Services.AddCvOptimizationRateLimiting(builder.Configuration);

// --- Infrastructure services ---
builder.Services.AddS3StorageServices(builder.Configuration);
builder.Services.AddIdentitySeeding(builder.Configuration);
builder.Services.AddJwtServices();
builder.Services.AddEmailServices();
builder.Services.AddEmailSettings(builder.Configuration);
builder.Services.AddRegistrationServices();
builder.Services.AddPasswordResetServices();
builder.Services.AddUserProfileServices();
builder.Services.AddAiService(builder.Configuration);

var app = builder.Build();

// Seed identity data
using (var scope = app.Services.CreateScope())
{
    var seeder = scope.ServiceProvider
        .GetRequiredService<IdentitySeeder>();

    await seeder.SeedAsync();
}

// HTTP request pipeline
app.UseStructuredLogging();
app.UseSwaggerDocumentation();
app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.UseCvOptimizationRateLimiting();

app.MapHealthEndpoints();
app.MapControllers();

app.Run();
