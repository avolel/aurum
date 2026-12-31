using Aurum.Api.Auth;
using Aurum.App.Application.Sessions.Commands;
using Aurum.App.DTOs.Sessions;
using Aurum.App.Application.Validation;
using Aurum.App.Logging;
using Aurum.App.SharedKernel.Common;
using Aurum.App.SharedKernel.Constants;
using FluentValidation;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Aurum.Api.Controllers;

/// <summary>Sign in and sign out. A session is the resource: POST creates one, DELETE current ends the caller's, DELETE ends everyone else's.</summary>
/// <remarks>Log rows never carry the user name, password or token: a name field often holds a mistyped password.</remarks>
[ApiController]
[Authorize]
[Route("api/v1/sessions")]
[Produces("application/json")]
public sealed class SessionsController(IMediator mediator, IAppLogService<SessionsController> appLogService)
    : ControllerBase
{
    /// <summary>Signs in. 201 with the token; one 401 for every refusal, so the reply never says why.</summary>
    [HttpPost]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<SessionDto>>> Create([FromBody] SignInCommand command, CancellationToken ct = default)
    {
        const string action = nameof(Create);

        try
        {
            var session = await mediator.Send(command, ct);

            var response = session is null
                ? ApiResponse<SessionDto>.CreateError(UserErrorMessages.SignInFailedMessage, StatusCodes.Status401Unauthorized)
                : ApiResponse<SessionDto>.CreateSuccess(session, StatusCodes.Status201Created);

            await appLogService.LogAsync(
                LogType.ActionLog, action, session is null ? "Sign-in refused." : "Signed in.", response.StatusCode, ct: ct);
            return StatusCode(response.StatusCode, response);
        }
        catch (ValidationException ex)
        {
            await appLogService.LogAsync(LogType.ActionLog, action, ex.Message, StatusCodes.Status400BadRequest, ct: ct);
            return BadRequest(ApiResponse<SessionDto>.CreateValidationError(ex.ToErrors()));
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
                ApiResponse<SessionDto>.CreateError(ErrorMessages.UnexpectedErrorMessage));
        }
    }

    /// <summary>Signs out of this session only; the user's other sessions stay.</summary>
    [HttpDelete("current")]
    [AllowDuringSetup]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteCurrent(CancellationToken ct = default)
    {
        const string action = nameof(DeleteCurrent);

        try
        {
            await mediator.Send(new SignOutCommand(User.UserId(), User.SessionHash()), ct);

            await appLogService.LogAsync(LogType.ActionLog, action, "Signed out.", StatusCodes.Status200OK, ct: ct);
            return Ok(ApiResponse<bool>.CreateSuccess(true));
        }
        catch (ValidationException ex)
        {
            await appLogService.LogAsync(LogType.ActionLog, action, ex.Message, StatusCodes.Status400BadRequest, ct: ct);
            return BadRequest(ApiResponse<bool>.CreateValidationError(ex.ToErrors()));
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
                ApiResponse<bool>.CreateError(ErrorMessages.UnexpectedErrorMessage));
        }
    }

    /// <summary>Admin only: signs out everyone, other Admins and the caller's other devices included, but this session (D-38).</summary>
    [HttpDelete]
    [Authorize(Policy = AuthConstants.AdminPolicy)]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteAll(CancellationToken ct = default)
    {
        const string action = nameof(DeleteAll);

        try
        {
            await mediator.Send(new SignOutEveryoneCommand(User.UserId(), User.SessionHash()), ct);

            await appLogService.LogAsync(LogType.ActionLog, action, "Signed out everyone else.", StatusCodes.Status200OK, ct: ct);
            return Ok(ApiResponse<bool>.CreateSuccess(true));
        }
        catch (ValidationException ex)
        {
            await appLogService.LogAsync(LogType.ActionLog, action, ex.Message, StatusCodes.Status400BadRequest, ct: ct);
            return BadRequest(ApiResponse<bool>.CreateValidationError(ex.ToErrors()));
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
                ApiResponse<bool>.CreateError(ErrorMessages.UnexpectedErrorMessage));
        }
    }
}
