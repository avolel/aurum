using Aurum.App.Application.Explanations;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Aurum.Api.Health;

/// <summary>
/// Degraded, not Unhealthy, once the explanation worker stops on a bug: the rest of the app still
/// serves every request, so nothing reading "ready" should treat it as down. Degraded is still 200.
/// </summary>
public sealed class ExplanationWorkerHealthCheck(ExplanationWorkerState state) : IHealthCheck
{
    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default) =>
        Task.FromResult(state.StoppedReason is { } reason
            ? HealthCheckResult.Degraded($"Explanations stopped until the next restart: {reason}")
            : HealthCheckResult.Healthy());
}
