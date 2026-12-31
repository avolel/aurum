using System.Security.Claims;
using Aurum.Api.Auth;
using Aurum.App.Application.Users.Commands;
using Aurum.App.Application.Users.Requests;
using Aurum.App.DTOs.Users;
using Aurum.App.Application.Users.Queries;
using Aurum.App.Application.Validation;
using Aurum.App.Logging;
using Aurum.App.SharedKernel.Common;
using Aurum.App.SharedKernel.Constants;
using FluentValidation;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Aurum.Api.Controllers;

/// <summary>Accounts: register, the user list, the current user, profiles, passwords and status.</summary>
/// <remarks>
/// Ids, the session hash and the caller's role come from claims, never the body. Log rows never carry
/// a password or anything from a profile. Lock, unlock, deactivate, reactivate and password changes log a success row like any action.
/// </remarks>
[ApiController]
[Authorize]
[Route("api/v1/users")]
[Produces("application/json")]
public sealed class UsersController(IMediator mediator, IAppLogService<UsersController> appLogService)
    : ControllerBase
{
    /// <summary>
    /// Creates an account. Open while there are no users (the first becomes Admin); Admin-only after,
    /// which the handler decides, because an attribute can't depend on the table being empty.
    /// </summary>
    [HttpPost]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<UserDto>>> Register([FromBody] RegisterRequest request, CancellationToken ct = default)
    {
        const string action = nameof(Register);

        try
        {
            var result = await mediator.Send(
                new RegisterCommand(request.UserName, request.Password, request.Role, User.FindFirstValue(ClaimTypes.Role)), ct);

            var response = result.Outcome == UserCommandOutcome.Done
                ? ApiResponse<UserDto>.CreateSuccess(result.User!, StatusCodes.Status201Created)
                : Refusal<UserDto>(result.Outcome);

            await appLogService.LogAsync(
                LogType.ActionLog, action, $"outcome={result.Outcome} id={result.User?.Id} role={result.User?.Role}",
                response.StatusCode, ct: ct);
            return StatusCode(response.StatusCode, response);
        }
        catch (ValidationException ex)
        {
            await appLogService.LogAsync(LogType.ActionLog, action, ex.Message, StatusCodes.Status400BadRequest, ct: ct);
            return BadRequest(ApiResponse<UserDto>.CreateValidationError(ex.ToErrors()));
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
                ApiResponse<UserDto>.CreateError(ErrorMessages.UnexpectedErrorMessage));
        }
    }

    /// <summary>An Admin lists every user, oldest first.</summary>
    [HttpGet]
    [Authorize(Policy = AuthConstants.AdminPolicy)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<UserDto>>>> GetAll(CancellationToken ct = default)
    {
        const string action = nameof(GetAll);

        try
        {
            var users = await mediator.Send(new GetUsersQuery(), ct);

            await appLogService.LogAsync(LogType.ActionLog, action, $"users={users.Count}", StatusCodes.Status200OK, ct: ct);
            return Ok(ApiResponse<IReadOnlyList<UserDto>>.CreateSuccess(users));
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
                ApiResponse<IReadOnlyList<UserDto>>.CreateError(ErrorMessages.UnexpectedErrorMessage));
        }
    }

    /// <summary>The signed-in user.</summary>
    [HttpGet("me")]
    [AllowDuringSetup]
    public async Task<ActionResult<ApiResponse<UserDto>>> GetMe(CancellationToken ct = default)
    {
        const string action = nameof(GetMe);

        try
        {
            var user = await mediator.Send(new GetCurrentUserQuery(User.UserId()), ct);

            var response = user is null
                ? ApiResponse<UserDto>.CreateError(UserErrorMessages.UserNotFoundMessage, StatusCodes.Status404NotFound)
                : ApiResponse<UserDto>.CreateSuccess(user);

            await appLogService.LogAsync(LogType.ActionLog, action, details: null, response.StatusCode, ct: ct);
            return StatusCode(response.StatusCode, response);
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
                ApiResponse<UserDto>.CreateError(ErrorMessages.UnexpectedErrorMessage));
        }
    }

    /// <summary>Changes the signed-in user's password. Every other session of theirs ends.</summary>
    [HttpPut("me/password")]
    public Task<ActionResult<ApiResponse<bool>>> ChangeOwnPassword(
        [FromBody] ChangeOwnPasswordRequest request, CancellationToken ct = default) =>
        SendAsync(
            nameof(ChangeOwnPassword),
            () => new ChangeOwnPasswordCommand(User.UserId(), User.SessionHash(), request.CurrentPassword, request.NewPassword),
            // The row's UserId column already names the caller.
            details: "own password",
            ct);

    /// <summary>
    /// First sign-in: the user replaces the password an Admin chose and saves their profile. Every
    /// other session of theirs ends.
    /// </summary>
    [HttpPut("me/setup")]
    [AllowDuringSetup]
    public Task<ActionResult<ApiResponse<bool>>> CompleteSetup(
        [FromBody] CompleteSetupRequest request, CancellationToken ct = default) =>
        SendAsync(
            nameof(CompleteSetup),
            () => new CompleteSetupCommand(User.UserId(), User.SessionHash(), request.NewPassword, request.Profile),
            details: "own setup",
            ct);

    /// <summary>Creates or replaces the signed-in user's profile.</summary>
    [HttpPut("me/profile")]
    public Task<ActionResult<ApiResponse<bool>>> SaveOwnProfile(
        [FromBody] UserProfileDto profile, CancellationToken ct = default) =>
        SendAsync(nameof(SaveOwnProfile), () => new SaveOwnProfileCommand(User.UserId(), profile), details: "own profile", ct);

    /// <summary>An Admin sets a user's password. Every session of that user ends.</summary>
    [HttpPut("{id:long}/password")]
    [Authorize(Policy = AuthConstants.AdminPolicy)]
    public Task<ActionResult<ApiResponse<bool>>> SetPassword(
        long id, [FromBody] SetUserPasswordRequest request, CancellationToken ct = default) =>
        SendAsync(nameof(SetPassword), () => new SetUserPasswordCommand(id, request.NewPassword), $"id={id}", ct);

    /// <summary>An Admin locks, unlocks, deactivates or reactivates a user. Anything but Active ends their sessions.</summary>
    [HttpPut("{id:long}/status")]
    [Authorize(Policy = AuthConstants.AdminPolicy)]
    public Task<ActionResult<ApiResponse<bool>>> SetStatus(
        long id, [FromBody] SetUserStatusRequest request, CancellationToken ct = default) =>
        SendAsync(nameof(SetStatus), () => new SetUserStatusCommand(id, request.Status), $"id={id} status={request.Status}", ct);

    // The PUTs differ only in the command and the log details, so they share one body.
    // The command is built inside the try, so a missing claim lands in the 500 branch.
    private async Task<ActionResult<ApiResponse<bool>>> SendAsync(
        string action, Func<IRequest<UserCommandOutcome>> command, string details, CancellationToken ct)
    {
        try
        {
            var outcome = await mediator.Send(command(), ct);

            var response = outcome == UserCommandOutcome.Done
                ? ApiResponse<bool>.CreateSuccess(true)
                : Refusal<bool>(outcome);

            await appLogService.LogAsync(LogType.ActionLog, action, $"{details} outcome={outcome}", response.StatusCode, ct: ct);
            return StatusCode(response.StatusCode, response);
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

    private ApiResponse<T> Refusal<T>(UserCommandOutcome outcome) => outcome switch
    {
        UserCommandOutcome.NotFound =>
            ApiResponse<T>.CreateError(UserErrorMessages.UserNotFoundMessage, StatusCodes.Status404NotFound),
        // Not signed in (or an expired token): 401, so the client knows signing in as an Admin would help.
        UserCommandOutcome.Forbidden => ApiResponse<T>.CreateError(
            UserErrorMessages.RegisterNeedsAdminMessage,
            User.Identity?.IsAuthenticated == true ? StatusCodes.Status403Forbidden : StatusCodes.Status401Unauthorized),
        UserCommandOutcome.NameTaken =>
            ApiResponse<T>.CreateError(UserErrorMessages.UserNameTakenMessage, StatusCodes.Status409Conflict),
        UserCommandOutcome.WrongPassword =>
            ApiResponse<T>.CreateError(UserErrorMessages.WrongCurrentPasswordMessage, StatusCodes.Status400BadRequest),
        UserCommandOutcome.LastActiveAdmin =>
            ApiResponse<T>.CreateError(UserErrorMessages.LastActiveAdminMessage, StatusCodes.Status409Conflict),
        UserCommandOutcome.Deactivated =>
            ApiResponse<T>.CreateError(UserErrorMessages.UserDeactivatedMessage, StatusCodes.Status409Conflict),
        UserCommandOutcome.SetupNotNeeded =>
            ApiResponse<T>.CreateError(UserErrorMessages.SetupNotNeededMessage, StatusCodes.Status409Conflict),
        UserCommandOutcome.SamePassword =>
            ApiResponse<T>.CreateError(UserErrorMessages.SamePasswordMessage, StatusCodes.Status400BadRequest),
        _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "Not a refusal."),
    };
}
