using Aurum.App.Application.Sessions.Commands;
using Aurum.App.Application.Sessions.Handlers.Commands;
using Aurum.App.Infrastructure.Auth.Sessions;
using Moq;

namespace Aurum.Api.Tests.Handlers;

public class SignOutCommandHandlerTests
{
    [Fact]
    public async Task Handle_AnySession_EndsOnlyThatSession()
    {
        var sessions = new Mock<ISessionStore>();
        var hash = new string('a', 64);

        await new SignOutCommandHandler(sessions.Object).Handle(new SignOutCommand(7, hash), CancellationToken.None);

        sessions.Verify(s => s.RevokeAsync(7, hash, It.IsAny<CancellationToken>()), Times.Once);
        sessions.Verify(s => s.RevokeAllAsync(It.IsAny<long>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
