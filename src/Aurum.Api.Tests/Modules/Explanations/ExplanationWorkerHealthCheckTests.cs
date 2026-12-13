using Aurum.Api.Health;
using Aurum.App.Application.Explanations;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Aurum.Api.Tests.Modules.Explanations;

/// <summary>Degraded, never Unhealthy: a stopped explanation worker leaves the rest of the app serving.</summary>
public class ExplanationWorkerHealthCheckTests
{
    private static Task<HealthCheckResult> CheckAsync(ExplanationWorkerState state) =>
        new ExplanationWorkerHealthCheck(state).CheckHealthAsync(new HealthCheckContext());

    [Fact]
    public async Task Running_worker_is_healthy()
    {
        var result = await CheckAsync(new ExplanationWorkerState());

        Assert.Equal(HealthStatus.Healthy, result.Status);
    }

    [Fact]
    public async Task Stopped_worker_is_degraded_with_the_reason()
    {
        var state = new ExplanationWorkerState();
        state.MarkStopped("Object reference not set to an instance of an object.");

        var result = await CheckAsync(state);

        Assert.Equal(HealthStatus.Degraded, result.Status);
        Assert.Equal("Explanations stopped until the next restart: Object reference not set to an instance of an object.",
            result.Description);
    }
}
