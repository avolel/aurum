using Aurum.Api.Tests.Infrastructure;
using Aurum.App.Application.Sessions.Commands;
using Aurum.App.Application.Sessions.Handlers.Commands;
using Aurum.App.Infrastructure.Auth.Sessions;
using Aurum.App.Infrastructure.Data.Repositories.Users;
using Aurum.App.Logging;
using Microsoft.Extensions.Logging;
using Moq;

namespace Aurum.Api.Tests.Handlers;

public class SignOutEveryoneCommandHandlerTests
{
    private const long CallerId = 2;
    private static readonly string Hash = new('a', 64);

    private readonly Mock<IUserRepository> _users = new();
    private readonly Mock<ISessionStore> _sessions = new();
    private readonly ListAppLog<SignOutEveryoneCommandHandler> _log = new();
    private readonly List<string> _calls = [];

    public SignOutEveryoneCommandHandlerTests()
    {
        _users.Setup(u => u.LockUserAdministrationAsync(It.IsAny<CancellationToken>()))
            .Callback(() => _calls.Add("lock")).Returns(Task.CompletedTask);
    }

    // The ids stand for users of any role: the handler never looks at roles, so Admins are included.
    private void Users(params long[] ids) =>
        _users.Setup(u => u.GetAllIdsForUpdateAsync(It.IsAny<CancellationToken>()))
            .Callback(() => _calls.Add("rows"))
            .ReturnsAsync([.. ids]);

    private Task HandleAsync() =>
        new SignOutEveryoneCommandHandler(_users.Object, _sessions.Object, _log)
            .Handle(new SignOutEveryoneCommand(CallerId, Hash), CancellationToken.None);

    [Fact]
    public async Task Handle_AnyUsers_TakesTheAdministrationLockBeforeTheRows()
    {
        Users(1, CallerId);

        await HandleAsync();

        Assert.Equal(["lock", "rows"], _calls);
    }

    [Fact]
    public async Task Handle_SeveralUsers_EndsEveryOtherUsersSessions()
    {
        Users(1, CallerId, 3);

        await HandleAsync();

        _sessions.Verify(s => s.RevokeAllAsync(1, It.IsAny<CancellationToken>()), Times.Once);
        _sessions.Verify(s => s.RevokeAllAsync(3, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_SeveralUsers_KeepsOnlyTheCallersOwnSession()
    {
        Users(1, CallerId, 3);

        await HandleAsync();

        _sessions.Verify(s => s.RevokeOthersAsync(CallerId, Hash, It.IsAny<CancellationToken>()), Times.Once);
        _sessions.Verify(s => s.RevokeAllAsync(CallerId, It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_OnlyTheCaller_OnlyEndsTheCallersOtherSessions()
    {
        Users(CallerId);

        await HandleAsync();

        _sessions.Verify(s => s.RevokeOthersAsync(CallerId, Hash, It.IsAny<CancellationToken>()), Times.Once);
        _sessions.Verify(s => s.RevokeAllAsync(It.IsAny<long>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_AnyUsers_WritesOneSecurityLogRowWithTheCallerAndTheCount()
    {
        Users(1, CallerId, 3);

        await HandleAsync();

        var entry = Assert.Single(_log.Entries);
        Assert.Equal((LogType.SecurityLog, LogLevel.Warning, "AllSessionsEnded"), (entry.LogType, entry.Level, entry.Action));
        Assert.Contains($"User {CallerId}", entry.Details);
        Assert.Contains("all 3 users", entry.Details);
    }
}
