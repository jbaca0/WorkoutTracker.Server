using System.Reflection;

namespace WorkoutTracker.Server.Routes;

public static class MonitoringRoutes
{
    // The build stamps the commit after the "+" in the version, e.g. "1.0.0+2e5514d...".
    private static readonly string Commit = typeof(MonitoringRoutes).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
        .Split('+').ElementAtOrDefault(1) ?? "unknown";

    public static void MapMonitoringRoutes(this WebApplication app)
    {
        var group = app.MapGroup("/monitoring");

        // Deliberately anonymous, so it returns only constants. The deploy workflows
        // compare the commit to confirm the new version is the one answering.
        group.MapGet("/status", () => Results.Ok(new { status = "running", commit = Commit }))
            .WithOpenApi();

        // There is intentionally no log endpoint here. Logs are served by
        // GET /admin/logs, which requires the AdminOnly policy.
    }
}
