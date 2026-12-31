using Aurum.App.Application.Users.Commands;
using Aurum.App.Application.Users.Handlers.Commands;
using Aurum.App.DTOs.Users;
using Aurum.App.Infrastructure.Data.Repositories.Users;
using Moq;

namespace Aurum.Api.Tests.Handlers;

public class SaveOwnProfileCommandHandlerTests
{
    [Fact]
    public async Task Handle_Profile_SavesItForTheCallerAndReturnsDone()
    {
        var users = new Mock<IUserRepository>();
        var profile = new UserProfileDto("Alice", "Smith", null, null);

        var outcome = await new SaveOwnProfileCommandHandler(users.Object)
            .Handle(new SaveOwnProfileCommand(7, profile), CancellationToken.None);

        Assert.Equal(UserCommandOutcome.Done, outcome);
        users.Verify(u => u.SaveProfileAsync(7, profile, It.IsAny<CancellationToken>()), Times.Once);
        users.VerifyNoOtherCalls();
    }
}
