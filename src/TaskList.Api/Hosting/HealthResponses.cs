using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace TaskList.Api.Hosting;

internal static class HealthResponses
{
    public static Task WriteAsync(HttpContext context, HealthReport report)
    {
        context.Response.ContentType = "application/json";
        var payload = new
        {
            status = report.Status.ToString(),
            checks = report.Entries.Select(entry => new
            {
                name = entry.Key,
                status = entry.Value.Status.ToString(),
            }),
        };
        return context.Response.WriteAsJsonAsync(payload);
    }
}
