using System.Reflection;
using System.Security.Claims;
using Aurum.Api.Auth;
using Aurum.Api.Controllers;
using Aurum.App.Application.Sessions.Commands;
using Aurum.App.Application.Users.Requests;
using Aurum.App.DTOs.Users;
using Aurum.App.Logging;
using Aurum.App.SharedKernel.Constants;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Moq;

namespace Aurum.Api.Tests.Controllers;

/// <summary>
/// Every controller's <c>catch (OperationCanceledException) when (ct.IsCancellationRequested)</c>: a
/// caller who hangs up is not a server fault, but a timeout inside the app is.
/// </summary>
/// <remarks>One row per action, since each owes the same two answers. A missing row fails a test.</remarks>
public class CancelledRequestTests
{
    private delegate Task<ActionResult?> ActionCall(IMediator mediator, List<Exception> loggedErrors, CancellationToken ct);

    private static readonly UserProfileDto Profile = new("Alice", "Smith", "Al", "alice@example.com");

    private static readonly Dictionary<string, ActionCall> Calls = new()
    {
        ["Prices.GetLive"] = On<PricesController>(async (c, ct) => (await c.GetLive(null, ct)).Result),
        ["Prices.GetHistory"] = On<PricesController>(async (c, ct) => (await c.GetHistory(null, null, null, null, null, ct)).Result),
        ["Prices.GetSources"] = On<PricesController>(async (c, ct) => (await c.GetSources(ct)).Result),
        ["PriceEvents.GetEvents"] = On<PriceEventsController>(async (c, ct) => (await c.GetEvents(null, null, null, null, null, ct)).Result),
        ["Macro.GetSnapshot"] = On<MacroController>(async (c, ct) => (await c.GetSnapshot(null, ct)).Result),
        ["Explanations.GetExplanations"] = On<ExplanationsController>(async (c, ct) => (await c.GetExplanations(null, null, null, null, ct)).Result),
        ["Explanations.GetExplanation"] = On<ExplanationsController>(async (c, ct) => (await c.GetExplanation(7, ct)).Result),
        ["Sessions.Create"] = On<SessionsController>(async (c, ct) => (await c.Create(new SignInCommand("alice", "the password"), ct)).Result),
        ["Sessions.DeleteCurrent"] = On<SessionsController>(async (c, ct) => (await c.DeleteCurrent(ct)).Result),
        ["Sessions.DeleteAll"] = On<SessionsController>(async (c, ct) => (await c.DeleteAll(ct)).Result),
        ["Users.Register"] = On<UsersController>(async (c, ct) => (await c.Register(new RegisterRequest("alice", "the password", null), ct)).Result),
        ["Users.GetAll"] = On<UsersController>(async (c, ct) => (await c.GetAll(ct)).Result),
        ["Users.GetMe"] = On<UsersController>(async (c, ct) => (await c.GetMe(ct)).Result),
        ["Users.ChangeOwnPassword"] = On<UsersController>(async (c, ct) => (await c.ChangeOwnPassword(new ChangeOwnPasswordRequest("the password", "the new password"), ct)).Result),
        ["Users.CompleteSetup"] = On<UsersController>(async (c, ct) => (await c.CompleteSetup(new CompleteSetupRequest("the new password", Profile), ct)).Result),
        ["Users.SaveOwnProfile"] = On<UsersController>(async (c, ct) => (await c.SaveOwnProfile(Profile, ct)).Result),
        ["Users.SetPassword"] = On<UsersController>(async (c, ct) => (await c.SetPassword(9, new SetUserPasswordRequest("the new password"), ct)).Result),
        ["Users.SetStatus"] = On<UsersController>(async (c, ct) => (await c.SetStatus(9, new SetUserStatusRequest(UserStatuses.Locked), ct)).Result),
    };

    public static TheoryData<string> Actions => new(Calls.Keys);

    [Fact]
    public void EveryControllerAction_HasARow()
    {
        var actions = typeof(PricesController).Assembly.GetTypes()
            .Where(t => t.IsSubclassOf(typeof(ControllerBase)))
            .SelectMany(t => t.GetMethods())
            .Where(m => m.GetCustomAttribute<HttpMethodAttribute>() is not null)
            .Select(m => $"{m.DeclaringType!.Name.Replace("Controller", "")}.{m.Name}");

        Assert.Equal(actions.Order(), Calls.Keys.Order());
    }

    [Theory]
    [MemberData(nameof(Actions))]
    public async Task WhenCallerCancels_RethrowsWithoutLoggingAnError(string action)
    {
        using var request = new CancellationTokenSource();
        await request.CancelAsync();
        var failure = new OperationCanceledException(request.Token);
        var loggedErrors = new List<Exception>();

        var thrown = await Assert.ThrowsAsync<OperationCanceledException>(
            () => Calls[action](MediatorThrowing(failure), loggedErrors, request.Token));

        Assert.Same(failure, thrown);
        Assert.Empty(loggedErrors);
    }

    [Theory]
    [MemberData(nameof(Actions))]
    public async Task WhenSomethingInsideTimesOut_Returns500AndLogsTheError(string action)
    {
        // The caller is still there: only the catch's "when" tells this apart from a hang-up.
        using var request = new CancellationTokenSource();
        var failure = new OperationCanceledException("timed out");
        var loggedErrors = new List<Exception>();

        var result = await Calls[action](MediatorThrowing(failure), loggedErrors, request.Token);

        Assert.Equal(500, Assert.IsType<ObjectResult>(result).StatusCode);
        Assert.Same(failure, Assert.Single(loggedErrors));
    }

    private static IMediator MediatorThrowing(Exception failure)
    {
        var mediator = new Mock<IMediator>();
        mediator.Setup(m => m.Send(It.IsAny<IRequest<It.IsAnyType>>(), It.IsAny<CancellationToken>())).Throws(failure);
        return mediator.Object;
    }

    /// <summary>Builds the controller signed in, and collects what it logs as an error.</summary>
    private static ActionCall On<TController>(Func<TController, CancellationToken, Task<ActionResult?>> act)
        where TController : ControllerBase =>
        (mediator, loggedErrors, ct) =>
        {
            var log = new Mock<IAppLogService<TController>>();
            log.Setup(l => l.LogErrorAsync(It.IsAny<string>(), Capture.In(loggedErrors), It.IsAny<int>(),
                    It.IsAny<string?>(), It.IsAny<LogType>(), It.IsAny<CancellationToken>()))
                .Returns(Task.CompletedTask);

            var controller = (TController)Activator.CreateInstance(typeof(TController), mediator, log.Object)!;
            controller.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { User = SignedIn() } };
            return act(controller, ct);
        };

    private static ClaimsPrincipal SignedIn() => new(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, "7"),
            new Claim(ClaimTypes.Role, UserRoles.Admin),
            new Claim(SessionAuthenticationHandler.SessionHashClaim, new string('a', 64)),
        ],
        SessionAuthenticationHandler.SchemeName));
}
