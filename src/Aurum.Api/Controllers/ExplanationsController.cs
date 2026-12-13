using Aurum.App.Application.Explanations.Queries;
using Aurum.App.Application.Validation;
using Aurum.App.DTOs.Explanations;
using Aurum.App.Logging;
using Aurum.App.SharedKernel.Common;
using Aurum.App.SharedKernel.Constants;
using FluentValidation;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Aurum.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/explanations")]
[Produces("application/json")]
public sealed class ExplanationsController(
    IMediator mediator,
    IAppLogService<ExplanationsController> appLogService)
    : ControllerBase
{
    /// <summary>Explanations of saved moves, every status, newest queued first.</summary>
    [HttpGet]
    public async Task<ActionResult<ApiResponse<CursorPage<ExplanationListItemDto>>>> GetExplanations(
        [FromQuery] string? symbol,
        [FromQuery] string? status,
        [FromQuery] int? limit,
        [FromQuery] string? cursor,
        CancellationToken ct = default)
    {
        const string action = nameof(GetExplanations);
        symbol ??= SupportedSymbol.Gold;

        try
        {
            var page = await mediator.Send(new GetExplanationsQuery(symbol, status, limit, cursor), ct);

            await appLogService.LogAsync(
                LogType.ActionLog, action, $"symbol={symbol} status={status} rows={page.Items.Count}",
                StatusCodes.Status200OK, ct: ct);
            return Ok(ApiResponse<CursorPage<ExplanationListItemDto>>.CreateSuccess(page));
        }
        catch (ValidationException ex)
        {
            await appLogService.LogAsync(LogType.ActionLog, action, ex.Message, StatusCodes.Status400BadRequest, ct: ct);
            return BadRequest(ApiResponse<CursorPage<ExplanationListItemDto>>.CreateValidationError(ex.ToErrors()));
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // The caller hung up; nobody reads a reply, and it is not a server fault.
            throw;
        }
        catch (Exception ex)
        {
            await appLogService.LogErrorAsync(action, ex, ct: CancellationToken.None);
            return StatusCode(
                StatusCodes.Status500InternalServerError,
                ApiResponse<CursorPage<ExplanationListItemDto>>.CreateError(ErrorMessages.UnexpectedErrorMessage));
        }
    }

    /// <summary>One explanation in full. Its news sources go to Admins only (D-29, D-37).</summary>
    [HttpGet("{id:long}")]
    public async Task<ActionResult<ApiResponse<ExplanationDto>>> GetExplanation(long id, CancellationToken ct = default)
    {
        const string action = nameof(GetExplanation);

        try
        {
            // The role comes from the session's claims, never the request.
            var explanation = await mediator.Send(new GetExplanationQuery(id, User.IsInRole(UserRoles.Admin)), ct);

            var response = explanation is null
                ? ApiResponse<ExplanationDto>.CreateError(ErrorMessages.ExplanationNotFoundMessage, StatusCodes.Status404NotFound)
                : ApiResponse<ExplanationDto>.CreateSuccess(explanation);

            await appLogService.LogAsync(LogType.ActionLog, action, $"id={id}", response.StatusCode, ct: ct);
            return StatusCode(response.StatusCode, response);
        }
        catch (ValidationException ex)
        {
            await appLogService.LogAsync(LogType.ActionLog, action, ex.Message, StatusCodes.Status400BadRequest, ct: ct);
            return BadRequest(ApiResponse<ExplanationDto>.CreateValidationError(ex.ToErrors()));
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            await appLogService.LogErrorAsync(action, ex, ct: CancellationToken.None);
            return StatusCode(
                StatusCodes.Status500InternalServerError,
                ApiResponse<ExplanationDto>.CreateError(ErrorMessages.UnexpectedErrorMessage));
        }
    }
}
