using Aurum.App.Application.Users.DTOs;
using Aurum.App.Application.Users.Queries;
using Aurum.App.Infrastructure.Data;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Aurum.App.Application.Users.Handlers.Queries;

public sealed class GetCurrentUserQueryHandler(AurumDbContext db) : IRequestHandler<GetCurrentUserQuery, UserDto?>
{
    public Task<UserDto?> Handle(GetCurrentUserQuery query, CancellationToken ct) =>
        db.Users.AsNoTracking()
            .Where(u => u.Id == query.UserId)
            .Select(u => new UserDto(u.Id, u.UserName, u.Role, u.Status, u.CreatedAt))
            .FirstOrDefaultAsync(ct);
}
