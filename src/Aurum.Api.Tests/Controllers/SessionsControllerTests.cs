using System.Reflection;
using System.Security.Claims;
using Aurum.Api.Auth;
using Aurum.Api.Controllers;
using Aurum.App.Application.Sessions.Commands;
using Aurum.App.DTOs.Sessions;
using Aurum.App.Logging;
using Aurum.App.SharedKernel.Common;
using Aurum.App.SharedKernel.Constants;
using FluentValidation;
using FluentValidation.Results;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Moq;

namespace Aurum.Api.Tests.Controllers;

public class SessionsControllerTests
{
    private const string Token = "the-raw-token";
    private const string Password = "the password";
    private static readonly string Hash = new('a', 64);
    private static readonly SessionDto Session = new(Token, new DateTimeOffset(2026, 11, 30, 17, 0, 0, TimeSpan.Zero));

    private readonly Mock<IMediator> _mediator = new();
    private readonly Mock<IAppLogService<SessionsController>> _appLog = new();
    private readonly List<string?> _logDetails = [];

    public SessionsControllerTests() =>
        _appLog.Setup(l => l.LogAsync(It.IsAny<LogType>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<int?>(),
                It.IsAny<long?>(), It.IsAny<LogLevel>(), It.IsAny<CancellationToken>()))
            .Callback<LogType, string, string?, int?, long?, LogLevel, CancellationToken>((_, _, d, _, _, _, _) => _logDetails.Add(d))
            .Returns(Task.CompletedTask);

    private SessionsController CreateController(ClaimsPrincipal? user = null) =>
        new(_mediator.Object, _appLog.Object)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { User = user ?? new ClaimsPrincipal() } },
        };

    private static ClaimsPrincipal SignedIn() => new(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, "7"),
            new Claim(ClaimTypes.Role, UserRoles.User),
            new Claim(SessionAuthenticationHandler.SessionHashClaim, Hash),
        ],
        SessionAuthenticationHandler.SchemeName));

    private static (int? StatusCode, ApiResponse<T> Body) Unwrap<T>(ActionResult<ApiResponse<T>> result)
    {
        var objectResult = Assert.IsAssignableFrom<ObjectResult>(result.Result);
        return (objectResult.StatusCode, Assert.IsType<ApiResponse<T>>(objectResult.Value));
    }

    private void SignInReturns(SessionDto? session) =>
        _mediator.Setup(m => m.Send(It.IsAny<SignInCommand>(), It.IsAny<CancellationToken>())).ReturnsAsync(session);

    [Fact]
    public async Task Create_WithCorrectCredentials_Returns201WithTokenAndLogsSuccessWithoutSecrets()
    {
        SignInReturns(Session);

        var (status, body) = Unwrap(await CreateController().Create(new SignInCommand("alice", Password)));

        Assert.Equal(201, status);
        Assert.Same(Session, body.Data);
        _appLog.Verify(l => l.LogAsync(LogType.ActionLog, nameof(SessionsController.Create), It.IsAny<string?>(), 201,
            It.IsAny<long?>(), LogLevel.Information, It.IsAny<CancellationToken>()), Times.Once);
        Assert.All(_logDetails, d =>
        {
            Assert.DoesNotContain(Token, d);
            Assert.DoesNotContain(Password, d);
            Assert.DoesNotContain("alice", d);
        });
    }

    [Fact]
    public async Task Create_Refused_Returns401WithTheOneSignInMessage()
    {
        SignInReturns(null);

        var (status, body) = Unwrap(await CreateController().Create(new SignInCommand("alice", Password)));

        Assert.Equal(401, status);
        Assert.False(body.Success);
        Assert.Equal(UserErrorMessages.SignInFailedMessage, body.Message);
    }

    [Fact]
    public async Task Create_WithInvalidInput_Returns400WithFieldErrors()
    {
        _mediator.Setup(m => m.Send(It.IsAny<SignInCommand>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new ValidationException([new ValidationFailure("Password", "'password' is required.")]));

        var (status, body) = Unwrap(await CreateController().Create(new SignInCommand("alice", "")));

        Assert.Equal(400, status);
        Assert.Contains("Password", body.Errors!.Keys);
    }

    [Fact]
    public async Task Create_WhenSendThrows_Returns500AndLogsTheError()
    {
        var failure = new InvalidOperationException("redis down");
        _mediator.Setup(m => m.Send(It.IsAny<SignInCommand>(), It.IsAny<CancellationToken>())).ThrowsAsync(failure);

        var (status, body) = Unwrap(await CreateController().Create(new SignInCommand("alice", Password)));

        Assert.Equal(500, status);
        Assert.Equal(ErrorMessages.UnexpectedErrorMessage, body.Message);
        _appLog.Verify(l => l.LogErrorAsync(nameof(SessionsController.Create), failure, 500, null, LogType.ActionLog,
            CancellationToken.None), Times.Once);
    }

    [Fact]
    public async Task DeleteCurrent_SignedIn_EndsTheSessionNamedByTheClaims()
    {
        var (status, body) = Unwrap(await CreateController(SignedIn()).DeleteCurrent());

        Assert.Equal(200, status);
        Assert.True(body.Success);
        _mediator.Verify(m => m.Send(new SignOutCommand(7, Hash), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task DeleteCurrent_WhenSendThrows_Returns500()
    {
        _mediator.Setup(m => m.Send(It.IsAny<SignOutCommand>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("redis down"));

        var (status, _) = Unwrap(await CreateController(SignedIn()).DeleteCurrent());

        Assert.Equal(500, status);
    }

    [Fact]
    public async Task DeleteCurrent_WithoutSessionClaims_Returns500NotAnEscapedException()
    {
        var (status, _) = Unwrap(await CreateController().DeleteCurrent());

        Assert.Equal(500, status);
        _mediator.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task DeleteAll_SignedIn_SendsTheIdsFromTheClaimsAndLogs()
    {
        var (status, body) = Unwrap(await CreateController(SignedIn()).DeleteAll());

        Assert.Equal(200, status);
        Assert.True(body.Success);
        _mediator.Verify(m => m.Send(new SignOutEveryoneCommand(7, Hash), It.IsAny<CancellationToken>()), Times.Once);
        _appLog.Verify(l => l.LogAsync(LogType.ActionLog, nameof(SessionsController.DeleteAll), It.IsAny<string?>(), 200,
            It.IsAny<long?>(), LogLevel.Information, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task DeleteAll_WithInvalidInput_Returns400WithFieldErrors()
    {
        _mediator.Setup(m => m.Send(It.IsAny<SignOutEveryoneCommand>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new ValidationException([new ValidationFailure("SessionHash", "bad hash")]));

        var (status, body) = Unwrap(await CreateController(SignedIn()).DeleteAll());

        Assert.Equal(400, status);
        Assert.Contains("SessionHash", body.Errors!.Keys);
    }

    [Fact]
    public async Task DeleteAll_WhenSendThrows_Returns500AndLogsTheError()
    {
        var failure = new InvalidOperationException("redis down");
        _mediator.Setup(m => m.Send(It.IsAny<SignOutEveryoneCommand>(), It.IsAny<CancellationToken>())).ThrowsAsync(failure);

        var (status, body) = Unwrap(await CreateController(SignedIn()).DeleteAll());

        Assert.Equal(500, status);
        Assert.Equal(ErrorMessages.UnexpectedErrorMessage, body.Message);
        _appLog.Verify(l => l.LogErrorAsync(nameof(SessionsController.DeleteAll), failure, 500, null, LogType.ActionLog,
            CancellationToken.None), Times.Once);
    }

    [Fact]
    public void Authorization_SignInIsOpenAndSignOutNeedsASession()
    {
        // These tests call actions directly, past the middleware, so the attributes are pinned here.
        Assert.NotNull(typeof(SessionsController).GetCustomAttribute<AuthorizeAttribute>());
        Assert.NotNull(typeof(SessionsController).GetMethod(nameof(SessionsController.Create))!.GetCustomAttribute<AllowAnonymousAttribute>());
        Assert.Null(typeof(SessionsController).GetMethod(nameof(SessionsController.DeleteCurrent))!.GetCustomAttribute<AllowAnonymousAttribute>());
        Assert.Equal(AuthConstants.AdminPolicy,
            typeof(SessionsController).GetMethod(nameof(SessionsController.DeleteAll))!.GetCustomAttribute<AuthorizeAttribute>()?.Policy);
    }
}
