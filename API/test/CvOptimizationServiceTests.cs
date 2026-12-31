using System.Net;
using Xunit;
using System.Net.Http.Json;
using System.Text;
using CvAi.Application.Abstractions.CvOptimization;
using CvAi.Application.Abstractions.Files;
using CvAi.Application.Common.Settings;
using CvAi.Application.DTOs.CvOptimization;
using CvAi.Infrastructure.CvOptimization.Services;
using CvAi.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace CvAi.Tests;

public sealed class CvOptimizationServiceTests
{
    private static ApplicationDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

    private sealed class FakeStorage : IDocumentStorageService
    {
        public string? LastUploadedKey { get; private set; }
        public string? DeletedKey { get; private set; }

        public Task<string> UploadAsync(
            string key,
            Stream content,
            string contentType,
            CancellationToken cancellationToken = default)
        {
            LastUploadedKey = key;
            return Task.FromResult(key);
        }

        public Task<string?> GetDownloadUrlAsync(
            string? key,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(key is null ? null : $"https://storage.test/{key}");

        public Task<Stream> DownloadAsync(
            string key,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<Stream>(
                new MemoryStream(Encoding.UTF8.GetBytes("\\documentclass{article}cv")));

        public Task DeleteAsync(
            string? key,
            CancellationToken cancellationToken = default)
        {
            DeletedKey = key;
            return Task.CompletedTask;
        }
    }

    private sealed class FakeEmailService : CvAi.Application.Abstractions.Email.IEmailService
    {
        public Task SendEmailAsync(
            string to,
            string subject,
            string body,
            CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }

    private sealed class StubAiHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) =>
            responder(request, cancellationToken);
    }

    private sealed class FakeHttpClientFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) =>
            new(handler, disposeHandler: false)
            {
                BaseAddress = new Uri("http://ai.test")
            };
    }

    private static CvOptimizationService CreateService(
        ApplicationDbContext context,
        IDocumentStorageService storage,
        HttpMessageHandler? aiHandler = null,
        AiServiceSettings? settings = null)
    {
        var handler = aiHandler
            ?? new StubAiHandler((_, _) => Task.FromResult(
                new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(
                        """
                        {"score":0.9,"optimization_summary":"ok","critique_history":"",
                         "optimized_cv":"\\documentclass{article}done","source_format":"latex","output_format":"latex"}
                        """,
                        Encoding.UTF8,
                        "application/json")
                }));
        var factory = new FakeHttpClientFactory(handler);

        return new CvOptimizationService(
            context,
            storage,
            factory,
            settings ?? new AiServiceSettings(),
            new FakeEmailService(),
            NullLogger<CvOptimizationService>.Instance);
    }

    private static MemoryStream TexStream() =>
        new(Encoding.UTF8.GetBytes("\\documentclass{article}cv"));

    [Fact]
    public async Task StartAsync_ValidInput_ReturnsPendingRunAndStagesJob()
    {
        await using var context = CreateContext();
        await context.Database.EnsureCreatedAsync();
        var storage = new FakeStorage();
        var service = CreateService(context, storage);

        var result = await service.StartAsync(
            "user-1",
            TexStream(),
            "cv.tex",
            "text/x-tex",
            20,
            "Senior developer role");

        Assert.True(result.Success);
        Assert.Equal("Pending", result.Data!.Status);
        Assert.Equal("latex", result.Data.SourceFormat);
        Assert.Single(await context.OptimizationRuns.ToListAsync());
        Assert.Single(await context.OptimizationRunJobs.ToListAsync());
        Assert.NotNull(storage.LastUploadedKey);
    }

    [Fact]
    public async Task StartAsync_UnsupportedExtension_FailsWithoutPersisting()
    {
        await using var context = CreateContext();
        await context.Database.EnsureCreatedAsync();
        var service = CreateService(context, new FakeStorage());

        var result = await service.StartAsync(
            "user-1",
            new MemoryStream(new byte[] { 1 }),
            "evil.exe",
            "application/octet-stream",
            1,
            "role");

        Assert.False(result.Success);
        Assert.Empty(await context.OptimizationRuns.ToListAsync());
    }

    [Fact]
    public async Task StartAsync_DailyQuotaReached_Fails()
    {
        await using var context = CreateContext();
        await context.Database.EnsureCreatedAsync();

        for (var i = 0; i < 2; i++)
        {
            context.OptimizationRuns.Add(new CvAi.Domain.Entities.OptimizationRun
            {
                Id = Guid.NewGuid(),
                UserId = "user-1",
                Status = CvAi.Domain.Entities.OptimizationRunStatus.Completed,
                SourceFileName = "cv.tex",
                SourceFormat = "latex",
                CreatedAtUtc = DateTime.UtcNow
            });
        }
        await context.SaveChangesAsync();

        var settings = new AiServiceSettings { MaxRunsPerUserPerDay = 2 };
        var service = CreateService(context, new FakeStorage(), settings: settings);

        var result = await service.StartAsync(
            "user-1",
            TexStream(),
            "cv.tex",
            "text/x-tex",
            20,
            "role");

        Assert.False(result.Success);
        Assert.Contains("limit", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ProcessPendingAsync_Success_CompletesRunWithDownloadUrl()
    {
        await using var context = CreateContext();
        await context.Database.EnsureCreatedAsync();
        var storage = new FakeStorage();
        var service = CreateService(context, storage);

        var started = await service.StartAsync(
            "user-1",
            TexStream(),
            "cv.tex",
            "text/x-tex",
            20,
            "role description with enough detail");
        Assert.True(started.Success);

        await service.ProcessPendingAsync();

        var run = await context.OptimizationRuns.SingleAsync();
        Assert.Equal(CvAi.Domain.Entities.OptimizationRunStatus.Completed, run.Status);
        Assert.Equal(0.9, run.Score);

        var fetched = await service.GetAsync("user-1", run.Id);
        Assert.True(fetched.Success);
        Assert.Equal("Completed", fetched.Data!.Status);
        Assert.Contains("storage.test", fetched.Data.DownloadUrl);
    }

    [Fact]
    public async Task GetAsync_OtherUsersRun_ReturnsNotFound()
    {
        await using var context = CreateContext();
        await context.Database.EnsureCreatedAsync();
        var service = CreateService(context, new FakeStorage());

        var started = await service.StartAsync(
            "owner",
            TexStream(),
            "cv.tex",
            "text/x-tex",
            20,
            "role");
        Assert.True(started.Success);

        var other = await service.GetAsync("someone-else", started.Data!.Id);

        Assert.False(other.Success);
    }

    [Fact]
    public async Task DeleteAsync_RemovesRunAndDeletesStorageObject()
    {
        await using var context = CreateContext();
        await context.Database.EnsureCreatedAsync();
        var storage = new FakeStorage();
        var service = CreateService(context, storage);

        var started = await service.StartAsync(
            "user-1",
            TexStream(),
            "cv.tex",
            "text/x-tex",
            20,
            "role");
        Assert.True(started.Success);

        var result = await service.DeleteAsync("user-1", started.Data!.Id);

        Assert.True(result.Success);
        Assert.Empty(await context.OptimizationRuns.ToListAsync());
        Assert.NotNull(storage.DeletedKey);
    }
}
