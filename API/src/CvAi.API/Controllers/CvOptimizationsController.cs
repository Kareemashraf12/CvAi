using System.Security.Claims;
using CvAi.API.Models;
using CvAi.Application.Abstractions.CvOptimization;
using CvAi.Application.Common.Models;
using CvAi.Application.DTOs.CvOptimization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace CvAi.API.Controllers;

[ApiController]
[Authorize]
[Route("api/cv-optimizations")]
public sealed class CvOptimizationsController : ControllerBase
{
    private readonly ICvOptimizationService _optimizationService;

    public CvOptimizationsController(ICvOptimizationService optimizationService)
    {
        _optimizationService = optimizationService;
    }

    [HttpPost]
    [EnableRateLimiting("cv-optimization")]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Optimize(
        [FromForm] OptimizeCvRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var cv = request.Cv;

        if (cv is null || cv.Length == 0)
        {
            return BadRequest(ApiResponse<OptimizationRunDto>.Fail(
                "A CV file is required."));
        }

        await using var stream = cv.OpenReadStream();

        var result = await _optimizationService.StartAsync(
            userId,
            stream,
            cv.FileName,
            cv.ContentType,
            cv.Length,
            request.JobDescription ?? string.Empty,
            cancellationToken);

        return result.Success ? Accepted(result) : BadRequest(result);
    }

    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var result = await _optimizationService.ListAsync(
            userId,
            cancellationToken);

        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpGet("{runId:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Get(Guid runId, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var result = await _optimizationService.GetAsync(
            userId,
            runId,
            cancellationToken);

        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpDelete("{runId:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Delete(Guid runId, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var result = await _optimizationService.DeleteAsync(
            userId,
            runId,
            cancellationToken);

        return result.Success ? Ok(result) : BadRequest(result);
    }

    private bool TryGetUserId(out string userId)
    {
        userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
        return !string.IsNullOrWhiteSpace(userId);
    }
}
