using System.Security.Claims;
using Aurum.Api.Controllers;
using Aurum.App.Application.Explanations.Queries;
using Aurum.App.DTOs.Explanations;
using Aurum.App.Logging;
using Aurum.App.SharedKernel.Common;
using Aurum.App.SharedKernel.Constants;
using FluentValidation;
using FluentValidation.Results;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Moq;

namespace Aurum.Api.Tests.Controllers;

public class ExplanationsControllerTests
{
    private static readonly DateTimeOffset QueuedAt = new(2026, 11, 3, 9, 0, 0, TimeSpan.Zero);

    private static readonly CursorPage<ExplanationListItemDto> Page = new(
        [
            new ExplanationListItemDto(
                7, SupportedSymbol.Gold, PriceEventDirection.Up, QueuedAt.AddHours(-1), QueuedAt, 0.31m,
                ExplanationStatus.Published, null, "DollarStrength", 60, 85, "Gold rose.", QueuedAt, QueuedAt.AddMinutes(7)),
        ],
        NextCursor: null);

    private static readonly ExplanationDto Explanation = new(
        7, SupportedSymbol.Gold, PriceEventDirection.Up, QueuedAt.AddHours(-1), QueuedAt, 0.31m,
        ExplanationStatus.Published, null, "DollarStrength", 60, 85, "Gold rose.", QueuedAt, QueuedAt.AddMinutes(7),
        1, "gemma3:12b", "sha256:abc", "0.12.0", "v1", "v1", 0.2, 42, 8192, SourceCount: 0, [], []);

    private readonly Mock<IMediator> _mediator = new();
    private readonly Mock<IAppLogService<ExplanationsController>> _appLog = new();

    private ExplanationsController CreateController(string role = UserRoles.User) =>
        new(_mediator.Object, _appLog.Object)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, role)], "Test")),
                },
            },
        };

    private static (int? StatusCode, T Body) Unwrap<T>(ActionResult<T> result)
    {
        var objectResult = Assert.IsAssignableFrom<ObjectResult>(result.Result);
        return (objectResult.StatusCode, Assert.IsType<T>(objectResult.Value));
    }

    private void VerifyLogged(string action, int status) =>
        _appLog.Verify(
            l => l.LogAsync(LogType.ActionLog, action, It.IsAny<string?>(), status,
                It.IsAny<long?>(), LogLevel.Information, It.IsAny<CancellationToken>()),
            Times.Once);

    private void VerifyErrorLogged(string action, Exception failure) =>
        _appLog.Verify(
            l => l.LogErrorAsync(action, failure, 500, null, LogType.ActionLog, CancellationToken.None),
            Times.Once);

    // ── GetExplanations ─────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task GetExplanations_WithRows_Returns200AndLogsSuccess()
    {
        _mediator.Setup(m => m.Send(It.IsAny<GetExplanationsQuery>(), It.IsAny<CancellationToken>())).ReturnsAsync(Page);

        var (status, body) = Unwrap(await CreateController().GetExplanations(null, null, null, null));

        Assert.Equal(200, status);
        Assert.Same(Page, body.Data);
        VerifyLogged(nameof(ExplanationsController.GetExplanations), 200);
    }

    [Fact]
    public async Task GetExplanations_PassesEveryParameterThroughAndDefaultsSymbolToGold()
    {
        _mediator.Setup(m => m.Send(It.IsAny<GetExplanationsQuery>(), It.IsAny<CancellationToken>())).ReturnsAsync(Page);

        await CreateController().GetExplanations(null, ExplanationStatus.Failed, 25, "abc");

        _mediator.Verify(
            m => m.Send(new GetExplanationsQuery(SupportedSymbol.Gold, ExplanationStatus.Failed, 25, "abc"), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task GetExplanations_WithUnknownStatus_Returns400WithFieldErrors()
    {
        _mediator.Setup(m => m.Send(It.IsAny<GetExplanationsQuery>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new ValidationException([new ValidationFailure("Status", "'status' must be one of: Waiting.")]));

        var (status, body) = Unwrap(await CreateController().GetExplanations(null, "Done", null, null));

        Assert.Equal(400, status);
        Assert.NotNull(body.Errors);
        Assert.Equal(["'status' must be one of: Waiting."], body.Errors["Status"]);
        VerifyLogged(nameof(ExplanationsController.GetExplanations), 400);
    }

    [Fact]
    public async Task GetExplanations_WhenHandlerThrows_Returns500AndLogsError()
    {
        var failure = new InvalidOperationException("BOOM!!");
        using var request = new CancellationTokenSource();
        _mediator.Setup(m => m.Send(It.IsAny<GetExplanationsQuery>(), request.Token)).ThrowsAsync(failure);

        var (status, body) = Unwrap(await CreateController().GetExplanations(null, null, null, null, request.Token));

        Assert.Equal(500, status);
        Assert.Equal(ErrorMessages.UnexpectedErrorMessage, body.Message);
        VerifyErrorLogged(nameof(ExplanationsController.GetExplanations), failure);
    }

    // ── GetExplanation ──────────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData(UserRoles.Admin, true)]
    [InlineData(UserRoles.User, false)]
    public async Task GetExplanation_SendsSourcesOnlyForAnAdmin(string role, bool includeSources)
    {
        _mediator.Setup(m => m.Send(It.IsAny<GetExplanationQuery>(), It.IsAny<CancellationToken>())).ReturnsAsync(Explanation);

        var (status, body) = Unwrap(await CreateController(role).GetExplanation(7));

        Assert.Equal(200, status);
        Assert.Same(Explanation, body.Data);
        _mediator.Verify(m => m.Send(new GetExplanationQuery(7, includeSources), It.IsAny<CancellationToken>()), Times.Once);
        VerifyLogged(nameof(ExplanationsController.GetExplanation), 200);
    }

    [Fact]
    public async Task GetExplanation_UnknownId_Returns404AndLogsIt()
    {
        _mediator.Setup(m => m.Send(It.IsAny<GetExplanationQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((ExplanationDto?)null);

        var (status, body) = Unwrap(await CreateController().GetExplanation(99));

        Assert.Equal(404, status);
        Assert.Equal(ErrorMessages.ExplanationNotFoundMessage, body.Message);
        VerifyLogged(nameof(ExplanationsController.GetExplanation), 404);
    }

    [Fact]
    public async Task GetExplanation_WithIdBelowOne_Returns400()
    {
        _mediator.Setup(m => m.Send(It.IsAny<GetExplanationQuery>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new ValidationException([new ValidationFailure("Id", "'Id' must be greater than '0'.")]));

        var (status, body) = Unwrap(await CreateController().GetExplanation(0));

        Assert.Equal(400, status);
        Assert.NotNull(body.Errors);
        Assert.True(body.Errors.ContainsKey("Id"));
        VerifyLogged(nameof(ExplanationsController.GetExplanation), 400);
    }

    [Fact]
    public async Task GetExplanation_WhenHandlerThrows_Returns500AndLogsError()
    {
        var failure = new InvalidOperationException("BOOM!!");
        using var request = new CancellationTokenSource();
        _mediator.Setup(m => m.Send(It.IsAny<GetExplanationQuery>(), request.Token)).ThrowsAsync(failure);

        var (status, body) = Unwrap(await CreateController().GetExplanation(7, request.Token));

        Assert.Equal(500, status);
        Assert.Equal(ErrorMessages.UnexpectedErrorMessage, body.Message);
        VerifyErrorLogged(nameof(ExplanationsController.GetExplanation), failure);
    }
}
