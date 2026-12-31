using System.Reflection;
using System.Security.Claims;
using Aurum.Api.Auth;
using Aurum.Api.Controllers;
using Aurum.App.Application.Users.Commands;
using Aurum.App.Application.Users.Requests;
using Aurum.App.DTOs.Users;
using Aurum.App.Application.Users.Queries;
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

public class UsersControllerTests
{
    private const long CallerId = 7;
    private const string Password = "a long enough password";
    private const string NewPassword = "the brand new password";
    private static readonly string Hash = new('a', 64);
    private static readonly UserDto Alice = new(
        CallerId, "alice", UserRoles.User, UserStatuses.Active, new DateTimeOffset(2026, 11, 30, 9, 0, 0, TimeSpan.Zero),
        MustChangePassword: false, Profile: null);

    private readonly Mock<IMediator> _mediator = new();
    private readonly Mock<IAppLogService<UsersController>> _appLog = new();
    private readonly List<string?> _logDetails = [];

    public UsersControllerTests() =>
        _appLog.Setup(l => l.LogAsync(It.IsAny<LogType>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<int?>(),
                It.IsAny<long?>(), It.IsAny<LogLevel>(), It.IsAny<CancellationToken>()))
            .Callback<LogType, string, string?, int?, long?, LogLevel, CancellationToken>((_, _, d, _, _, _, _) => _logDetails.Add(d))
            .Returns(Task.CompletedTask);

    private UsersController CreateController(ClaimsPrincipal? user = null) =>
        new(_mediator.Object, _appLog.Object)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { User = user ?? new ClaimsPrincipal() } },
        };

    private static ClaimsPrincipal SignedIn(string role = UserRoles.User) => new(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, CallerId.ToString()),
            new Claim(ClaimTypes.Role, role),
            new Claim(SessionAuthenticationHandler.SessionHashClaim, Hash),
        ],
        SessionAuthenticationHandler.SchemeName));

    private static (int? StatusCode, ApiResponse<T> Body) Unwrap<T>(ActionResult<ApiResponse<T>> result)
    {
        var objectResult = Assert.IsAssignableFrom<ObjectResult>(result.Result);
        return (objectResult.StatusCode, Assert.IsType<ApiResponse<T>>(objectResult.Value));
    }

    private void VerifyLogged(string action, int status) =>
        _appLog.Verify(l => l.LogAsync(LogType.ActionLog, action, It.IsAny<string?>(), status,
            It.IsAny<long?>(), LogLevel.Information, It.IsAny<CancellationToken>()), Times.Once);

    private void AssertNoPasswordLogged() =>
        Assert.All(_logDetails, d =>
        {
            Assert.DoesNotContain(Password, d);
            Assert.DoesNotContain(NewPassword, d);
        });

    private void Returns<TRequest, TResponse>(TResponse value) where TRequest : IRequest<TResponse> =>
        _mediator.Setup(m => m.Send(It.IsAny<TRequest>(), It.IsAny<CancellationToken>())).ReturnsAsync(value);

    private void Throws<TRequest, TResponse>(Exception ex) where TRequest : IRequest<TResponse> =>
        _mediator.Setup(m => m.Send(It.IsAny<TRequest>(), It.IsAny<CancellationToken>())).ThrowsAsync(ex);

    private static ValidationException Invalid(string property) =>
        new([new ValidationFailure(property, $"'{property}' is wrong.")]);

    // ── Register ────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Register_FirstUserAnonymous_Returns201AndSendsNoCallerRole()
    {
        Returns<RegisterCommand, RegisterResult>(new RegisterResult(UserCommandOutcome.Done, Alice));

        var (status, body) = Unwrap(await CreateController().Register(new RegisterRequest("alice", Password, null)));

        Assert.Equal(201, status);
        Assert.Same(Alice, body.Data);
        _mediator.Verify(m => m.Send(new RegisterCommand("alice", Password, null, null), It.IsAny<CancellationToken>()), Times.Once);
        VerifyLogged(nameof(UsersController.Register), 201);
        AssertNoPasswordLogged();
    }

    [Fact]
    public async Task Register_ByAdmin_SendsTheCallerRoleFromClaims()
    {
        Returns<RegisterCommand, RegisterResult>(new RegisterResult(UserCommandOutcome.Done, Alice));

        await CreateController(SignedIn(UserRoles.Admin)).Register(new RegisterRequest("bob", Password, UserRoles.Admin));

        _mediator.Verify(m => m.Send(new RegisterCommand("bob", Password, UserRoles.Admin, UserRoles.Admin),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Register_ForbiddenWhileAnonymous_Returns401()
    {
        Returns<RegisterCommand, RegisterResult>(new RegisterResult(UserCommandOutcome.Forbidden));

        var (status, body) = Unwrap(await CreateController().Register(new RegisterRequest("bob", Password, null)));

        Assert.Equal(401, status);
        Assert.Equal(UserErrorMessages.RegisterNeedsAdminMessage, body.Message);
    }

    [Fact]
    public async Task Register_ForbiddenWhileSignedInAsUser_Returns403()
    {
        Returns<RegisterCommand, RegisterResult>(new RegisterResult(UserCommandOutcome.Forbidden));

        var (status, _) = Unwrap(await CreateController(SignedIn()).Register(new RegisterRequest("bob", Password, null)));

        Assert.Equal(403, status);
    }

    [Fact]
    public async Task Register_NameTaken_Returns409()
    {
        Returns<RegisterCommand, RegisterResult>(new RegisterResult(UserCommandOutcome.NameTaken));

        var (status, body) = Unwrap(await CreateController(SignedIn(UserRoles.Admin)).Register(new RegisterRequest("alice", Password, null)));

        Assert.Equal(409, status);
        Assert.Equal(UserErrorMessages.UserNameTakenMessage, body.Message);
    }

    [Fact]
    public async Task Register_WithInvalidInput_Returns400WithFieldErrors()
    {
        Throws<RegisterCommand, RegisterResult>(Invalid("Password"));

        var (status, body) = Unwrap(await CreateController().Register(new RegisterRequest("alice", "short", null)));

        Assert.Equal(400, status);
        Assert.Contains("Password", body.Errors!.Keys);
    }

    [Fact]
    public async Task Register_WhenSendThrows_Returns500()
    {
        Throws<RegisterCommand, RegisterResult>(new InvalidOperationException("db down"));

        var (status, body) = Unwrap(await CreateController().Register(new RegisterRequest("alice", Password, null)));

        Assert.Equal(500, status);
        Assert.Equal(ErrorMessages.UnexpectedErrorMessage, body.Message);
    }

    // ── GetAll ──────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task GetAll_Returns200WithEveryUser()
    {
        IReadOnlyList<UserDto> users = [Alice];
        Returns<GetUsersQuery, IReadOnlyList<UserDto>>(users);

        var (status, body) = Unwrap(await CreateController(SignedIn(UserRoles.Admin)).GetAll());

        Assert.Equal(200, status);
        Assert.Same(users, body.Data);
        VerifyLogged(nameof(UsersController.GetAll), 200);
    }

    [Fact]
    public async Task GetAll_NoUsers_Returns200WithAnEmptyList()
    {
        Returns<GetUsersQuery, IReadOnlyList<UserDto>>([]);

        var (status, body) = Unwrap(await CreateController(SignedIn(UserRoles.Admin)).GetAll());

        Assert.Equal(200, status);
        Assert.Empty(body.Data!);
    }

    [Fact]
    public async Task GetAll_WhenSendThrows_Returns500()
    {
        Throws<GetUsersQuery, IReadOnlyList<UserDto>>(new InvalidOperationException("db down"));

        var (status, body) = Unwrap(await CreateController(SignedIn(UserRoles.Admin)).GetAll());

        Assert.Equal(500, status);
        Assert.Equal(ErrorMessages.UnexpectedErrorMessage, body.Message);
    }

    // ── GetMe ───────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task GetMe_SignedIn_Returns200ForTheIdInTheClaims()
    {
        Returns<GetCurrentUserQuery, UserDto?>(Alice);

        var (status, body) = Unwrap(await CreateController(SignedIn()).GetMe());

        Assert.Equal(200, status);
        Assert.Same(Alice, body.Data);
        _mediator.Verify(m => m.Send(new GetCurrentUserQuery(CallerId), It.IsAny<CancellationToken>()), Times.Once);
        VerifyLogged(nameof(UsersController.GetMe), 200);
    }

    [Fact]
    public async Task GetMe_UnknownId_Returns404()
    {
        Returns<GetCurrentUserQuery, UserDto?>(null);

        var (status, _) = Unwrap(await CreateController(SignedIn()).GetMe());

        Assert.Equal(404, status);
    }

    [Fact]
    public async Task GetMe_WhenSendThrows_Returns500()
    {
        Throws<GetCurrentUserQuery, UserDto?>(new InvalidOperationException("db down"));

        var (status, _) = Unwrap(await CreateController(SignedIn()).GetMe());

        Assert.Equal(500, status);
    }

    // ── ChangeOwnPassword ───────────────────────────────────────────────────────────────────

    [Fact]
    public async Task ChangeOwnPassword_Done_Returns200WithIdAndSessionFromClaims()
    {
        Returns<ChangeOwnPasswordCommand, UserCommandOutcome>(UserCommandOutcome.Done);

        var (status, _) = Unwrap(await CreateController(SignedIn())
            .ChangeOwnPassword(new ChangeOwnPasswordRequest(Password, NewPassword)));

        Assert.Equal(200, status);
        _mediator.Verify(m => m.Send(new ChangeOwnPasswordCommand(CallerId, Hash, Password, NewPassword),
            It.IsAny<CancellationToken>()), Times.Once);
        VerifyLogged(nameof(UsersController.ChangeOwnPassword), 200);
        AssertNoPasswordLogged();
    }

    [Fact]
    public async Task ChangeOwnPassword_WrongCurrentPassword_Returns400()
    {
        Returns<ChangeOwnPasswordCommand, UserCommandOutcome>(UserCommandOutcome.WrongPassword);

        var (status, body) = Unwrap(await CreateController(SignedIn())
            .ChangeOwnPassword(new ChangeOwnPasswordRequest("wrong", NewPassword)));

        Assert.Equal(400, status);
        Assert.Equal(UserErrorMessages.WrongCurrentPasswordMessage, body.Message);
    }

    [Fact]
    public async Task ChangeOwnPassword_WithInvalidInput_Returns400WithFieldErrors()
    {
        Throws<ChangeOwnPasswordCommand, UserCommandOutcome>(Invalid("NewPassword"));

        var (status, body) = Unwrap(await CreateController(SignedIn())
            .ChangeOwnPassword(new ChangeOwnPasswordRequest(Password, "short")));

        Assert.Equal(400, status);
        Assert.Contains("NewPassword", body.Errors!.Keys);
    }

    [Fact]
    public async Task ChangeOwnPassword_WithoutSessionClaims_Returns500NotAnEscapedException()
    {
        var (status, _) = Unwrap(await CreateController().ChangeOwnPassword(new ChangeOwnPasswordRequest(Password, NewPassword)));

        Assert.Equal(500, status);
        _mediator.VerifyNoOtherCalls();
    }

    // ── SaveOwnProfile ──────────────────────────────────────────────────────────────────────

    private static readonly UserProfileDto Profile = new("Alice", "Smith", "Al", "alice@example.com");

    [Fact]
    public async Task SaveOwnProfile_Done_Returns200WithIdFromClaimsAndLogsNoProfile()
    {
        Returns<SaveOwnProfileCommand, UserCommandOutcome>(UserCommandOutcome.Done);

        var (status, _) = Unwrap(await CreateController(SignedIn()).SaveOwnProfile(Profile));

        Assert.Equal(200, status);
        _mediator.Verify(m => m.Send(new SaveOwnProfileCommand(CallerId, Profile), It.IsAny<CancellationToken>()), Times.Once);
        VerifyLogged(nameof(UsersController.SaveOwnProfile), 200);
        Assert.Equal(["own profile outcome=Done"], _logDetails);
    }

    [Fact]
    public async Task SaveOwnProfile_WithInvalidInput_Returns400WithFieldErrors()
    {
        Throws<SaveOwnProfileCommand, UserCommandOutcome>(Invalid("Profile.Email"));

        var (status, body) = Unwrap(await CreateController(SignedIn()).SaveOwnProfile(Profile));

        Assert.Equal(400, status);
        Assert.Contains("Profile.Email", body.Errors!.Keys);
    }

    [Fact]
    public async Task SaveOwnProfile_WhenSendThrows_Returns500()
    {
        Throws<SaveOwnProfileCommand, UserCommandOutcome>(new InvalidOperationException("db down"));

        var (status, _) = Unwrap(await CreateController(SignedIn()).SaveOwnProfile(Profile));

        Assert.Equal(500, status);
    }

    // ── CompleteSetup ───────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task CompleteSetup_Done_Returns200WithIdAndSessionFromClaims()
    {
        Returns<CompleteSetupCommand, UserCommandOutcome>(UserCommandOutcome.Done);

        var (status, _) = Unwrap(await CreateController(SignedIn()).CompleteSetup(new CompleteSetupRequest(NewPassword, Profile)));

        Assert.Equal(200, status);
        _mediator.Verify(m => m.Send(new CompleteSetupCommand(CallerId, Hash, NewPassword, Profile),
            It.IsAny<CancellationToken>()), Times.Once);
        VerifyLogged(nameof(UsersController.CompleteSetup), 200);
        Assert.Equal(["own setup outcome=Done"], _logDetails);
    }

    [Theory]
    [InlineData(UserCommandOutcome.SetupNotNeeded, 409, UserErrorMessages.SetupNotNeededMessage)]
    [InlineData(UserCommandOutcome.SamePassword, 400, UserErrorMessages.SamePasswordMessage)]
    public async Task CompleteSetup_Refused_ReturnsTheMatchingStatus(UserCommandOutcome outcome, int expected, string message)
    {
        Returns<CompleteSetupCommand, UserCommandOutcome>(outcome);

        var (status, body) = Unwrap(await CreateController(SignedIn()).CompleteSetup(new CompleteSetupRequest(NewPassword, Profile)));

        Assert.Equal((expected, message), (status, body.Message));
    }

    [Fact]
    public async Task CompleteSetup_WithInvalidInput_Returns400WithFieldErrors()
    {
        Throws<CompleteSetupCommand, UserCommandOutcome>(Invalid("NewPassword"));

        var (status, body) = Unwrap(await CreateController(SignedIn()).CompleteSetup(new CompleteSetupRequest("short", Profile)));

        Assert.Equal(400, status);
        Assert.Contains("NewPassword", body.Errors!.Keys);
    }

    // ── SetPassword ─────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task SetPassword_Done_Returns200AndLogsSuccess()
    {
        Returns<SetUserPasswordCommand, UserCommandOutcome>(UserCommandOutcome.Done);

        var (status, _) = Unwrap(await CreateController(SignedIn(UserRoles.Admin)).SetPassword(9, new SetUserPasswordRequest(NewPassword)));

        Assert.Equal(200, status);
        _mediator.Verify(m => m.Send(new SetUserPasswordCommand(9, NewPassword), It.IsAny<CancellationToken>()), Times.Once);
        VerifyLogged(nameof(UsersController.SetPassword), 200);
        AssertNoPasswordLogged();
    }

    [Fact]
    public async Task SetPassword_UnknownUser_Returns404()
    {
        Returns<SetUserPasswordCommand, UserCommandOutcome>(UserCommandOutcome.NotFound);

        var (status, _) = Unwrap(await CreateController(SignedIn(UserRoles.Admin)).SetPassword(9, new SetUserPasswordRequest(NewPassword)));

        Assert.Equal(404, status);
    }

    [Fact]
    public async Task SetPassword_WhenSendThrows_Returns500()
    {
        Throws<SetUserPasswordCommand, UserCommandOutcome>(new InvalidOperationException("db down"));

        var (status, _) = Unwrap(await CreateController(SignedIn(UserRoles.Admin)).SetPassword(9, new SetUserPasswordRequest(NewPassword)));

        Assert.Equal(500, status);
    }

    // ── SetStatus ───────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task SetStatus_Done_Returns200AndLogsTheChange()
    {
        Returns<SetUserStatusCommand, UserCommandOutcome>(UserCommandOutcome.Done);

        var (status, _) = Unwrap(await CreateController(SignedIn(UserRoles.Admin))
            .SetStatus(9, new SetUserStatusRequest(UserStatuses.Locked)));

        Assert.Equal(200, status);
        _mediator.Verify(m => m.Send(new SetUserStatusCommand(9, UserStatuses.Locked), It.IsAny<CancellationToken>()), Times.Once);
        VerifyLogged(nameof(UsersController.SetStatus), 200);
        Assert.Contains(_logDetails, d => d!.Contains("id=9") && d.Contains(UserStatuses.Locked));
    }

    [Theory]
    [InlineData(UserCommandOutcome.NotFound, 404)]
    [InlineData(UserCommandOutcome.LastActiveAdmin, 409)]
    [InlineData(UserCommandOutcome.Deactivated, 409)]
    public async Task SetStatus_Refused_ReturnsTheMatchingStatus(UserCommandOutcome outcome, int expected)
    {
        Returns<SetUserStatusCommand, UserCommandOutcome>(outcome);

        var (status, body) = Unwrap(await CreateController(SignedIn(UserRoles.Admin))
            .SetStatus(9, new SetUserStatusRequest(UserStatuses.Locked)));

        Assert.Equal(expected, status);
        Assert.False(body.Success);
    }

    [Fact]
    public async Task SetStatus_WithInvalidInput_Returns400WithFieldErrors()
    {
        Throws<SetUserStatusCommand, UserCommandOutcome>(Invalid("Status"));

        var (status, body) = Unwrap(await CreateController(SignedIn(UserRoles.Admin)).SetStatus(9, new SetUserStatusRequest("locked")));

        Assert.Equal(400, status);
        Assert.Contains("Status", body.Errors!.Keys);
    }

    [Fact]
    public async Task SetStatus_WhenSendThrows_Returns500()
    {
        Throws<SetUserStatusCommand, UserCommandOutcome>(new InvalidOperationException("db down"));

        var (status, _) = Unwrap(await CreateController(SignedIn(UserRoles.Admin))
            .SetStatus(9, new SetUserStatusRequest(UserStatuses.Locked)));

        Assert.Equal(500, status);
    }

    // ── Authorization attributes ────────────────────────────────────────────────────────────

    [Fact]
    public void Authorization_RegisterIsOpenAndListPasswordAndStatusNeedAnAdmin()
    {
        // These tests call actions directly, past the middleware, so the attributes are pinned here.
        static MethodInfo Action(string name) => typeof(UsersController).GetMethod(name)!;

        Assert.NotNull(typeof(UsersController).GetCustomAttribute<AuthorizeAttribute>());
        Assert.NotNull(Action(nameof(UsersController.Register)).GetCustomAttribute<AllowAnonymousAttribute>());
        Assert.Equal(AuthConstants.AdminPolicy, Action(nameof(UsersController.GetAll)).GetCustomAttribute<AuthorizeAttribute>()?.Policy);
        Assert.Equal(AuthConstants.AdminPolicy, Action(nameof(UsersController.SetPassword)).GetCustomAttribute<AuthorizeAttribute>()?.Policy);
        Assert.Equal(AuthConstants.AdminPolicy, Action(nameof(UsersController.SetStatus)).GetCustomAttribute<AuthorizeAttribute>()?.Policy);
        Assert.Null(Action(nameof(UsersController.GetMe)).GetCustomAttribute<AllowAnonymousAttribute>());
        Assert.Null(Action(nameof(UsersController.ChangeOwnPassword)).GetCustomAttribute<AllowAnonymousAttribute>());
        Assert.Null(Action(nameof(UsersController.CompleteSetup)).GetCustomAttribute<AllowAnonymousAttribute>());
        Assert.Null(Action(nameof(UsersController.SaveOwnProfile)).GetCustomAttribute<AllowAnonymousAttribute>());
    }
}
