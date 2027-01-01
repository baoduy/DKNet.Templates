namespace Minimal.Api.Configs.Healthz;

[ExcludeFromCodeCoverage]
internal sealed class HealthCheckHandler(ILogger<HealthCheckHandler> logger) : IHealthCheck
{
    #region Methods

    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        // Perform basic health check - this is a template implementation
        const string message = "TEMP Services is in GOOD health";
        logger.LogInformation(message);
        return Task.FromResult(HealthCheckResult.Healthy(message));
    }

    #endregion
}