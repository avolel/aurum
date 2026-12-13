using Aurum.App.Application.Common.Behaviors;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.DependencyInjection;

namespace Aurum.App.ServiceRegistration;

public static class CqrsRegistration
{
    /// <summary>MediatR, the validators and the pipeline behaviors.</summary>
    public static IServiceCollection AddAurumCqrs(this IServiceCollection services)
    {
        // Anchored on a type in Aurum.App.Application; the executing assembly is Aurum.Api.
        services.AddMediatR(cfg =>
            cfg.RegisterServicesFromAssemblyContaining<LoggingBehavior<IRequest<Unit>, Unit>>());

        services.AddValidatorsFromAssemblyContaining<ValidationBehavior<IRequest<Unit>, Unit>>();

        // Registration order is pipeline order. Logging outermost so a ValidationException is logged;
        // Transaction innermost so a validation failure never opens a transaction.
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(LoggingBehavior<,>));
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(TransactionBehavior<,>));
        return services;
    }
}
