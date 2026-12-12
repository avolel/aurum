using Aurum.App.Application.Users.Commands;
using Aurum.App.DTOs.Users;
using MediatR;

namespace Aurum.Api.Tests.Common;

/// <summary>
/// <see cref="UserCredentials"/> carries the password hash, so no reply may hold it (D-31, D-35).
/// Controllers only send requests through <c>IMediator</c>, so a request's reply type is what an
/// endpoint can return.
/// </summary>
public class UserCredentialsBoundaryTests
{
    [Fact]
    public void No_request_replies_with_user_credentials()
    {
        var replies = typeof(RegisterCommand).Assembly.GetTypes()
            .SelectMany(t => t.GetInterfaces())
            .Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IRequest<>))
            .Select(i => i.GetGenericArguments()[0])
            .Distinct()
            .ToList();

        Assert.NotEmpty(replies);
        Assert.DoesNotContain(replies, Carries);
    }

    // The type itself, a generic argument (a list, a page), or a property one level down (RegisterResult).
    private static bool Carries(Type type) =>
        Names(type) || type.GetProperties().Any(p => Names(p.PropertyType));

    private static bool Names(Type type) =>
        type == typeof(UserCredentials) || type.GetGenericArguments().Any(Names);
}
