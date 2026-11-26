using System.Text.Json;
using System.Text.Json.Serialization;

using Azure.Monitor.OpenTelemetry.AspNetCore;

using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;

using TaskList.Api.Contracts;
using TaskList.Api.Tasks;
using TaskList.Infrastructure;

namespace TaskList.Api.Hosting;

public static class TaskListApplication
{
    public static WebApplicationBuilder AddTaskList(this WebApplicationBuilder builder)
    {
        if (builder.Environment.IsProduction())
        {
            builder.Logging.ClearProviders();
            builder.Logging.AddJsonConsole(options =>
            {
                options.IncludeScopes = true;
                options.TimestampFormat = "O";
            });
        }

        builder.Services.ConfigureHttpJsonOptions(options =>
        {
            options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
        });

        // Throw so the exception handler below can write a problem-details body.
        // Leaving the framework default makes Development return 500 and other environments an empty 400.
        builder.Services.Configure<RouteHandlerOptions>(options =>
        {
            options.ThrowOnBadRequest = true;
        });

        builder.Services.AddProblemDetails();
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddTaskDatabase(builder.Configuration);
        builder.Services.AddHealthChecks()
            .AddDbContextCheck<TaskDbContext>("database", tags: ["ready"]);

        builder.Services.AddEndpointsApiExplorer();
        builder.Services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc("v1", new Microsoft.OpenApi.Models.OpenApiInfo
            {
                Title = "Task List API",
                Version = "v1",
                Description = "Small task-list microservice used to demonstrate an agent-driven software factory.",
            });
        });

        var insights = builder.Configuration["APPLICATIONINSIGHTS_CONNECTION_STRING"];
        if (!string.IsNullOrWhiteSpace(insights))
        {
            builder.Services.AddOpenTelemetry().UseAzureMonitor();
        }

        return builder;
    }

    public static WebApplication UseTaskList(this WebApplication app)
    {
        var provider = app.Configuration["Database:Provider"] ?? "unconfigured";
        TaskLog.Starting(app.Logger, provider);

        app.UseExceptionHandler(exceptionApp =>
        {
            exceptionApp.Run(async context =>
            {
                var error = context.Features.Get<IExceptionHandlerFeature>()?.Error;
                if (error is BadHttpRequestException badRequest)
                {
                    await Results.Problem(
                        title: "The request body is invalid.",
                        detail: badRequest.Message,
                        statusCode: StatusCodes.Status400BadRequest).ExecuteAsync(context);
                    return;
                }

                TaskLog.Unhandled(
                    context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("TaskList.Api"),
                    error ?? new InvalidOperationException("Unknown failure."),
                    context.Request.Method,
                    context.Request.Path.Value ?? "/");
                await Results.Problem(statusCode: StatusCodes.Status500InternalServerError).ExecuteAsync(context);
            });
        });

        if (SwaggerEnabled(app))
        {
            app.UseSwagger();
            app.UseSwaggerUI(options =>
            {
                options.SwaggerEndpoint("/swagger/v1/swagger.json", "Task List API v1");
                options.DocumentTitle = "Task List API";
            });
        }

        app.MapHealthChecks("/health/live", new HealthCheckOptions
        {
            Predicate = _ => false,
            ResponseWriter = HealthResponses.WriteAsync,
        });
        app.MapHealthChecks("/health/ready", new HealthCheckOptions
        {
            Predicate = check => check.Tags.Contains("ready"),
            ResponseWriter = HealthResponses.WriteAsync,
        });
        app.MapHealthChecks("/health", new HealthCheckOptions
        {
            ResponseWriter = HealthResponses.WriteAsync,
        });

        app.MapGet("/", () => Results.Ok(new
        {
            service = "Task List API",
            tasks = "/tasks",
            health = "/health",
            docs = SwaggerEnabled(app) ? "/swagger" : null,
        })).ExcludeFromDescription();

        app.MapTaskEndpoints();
        app.MapProviderStates();
        return app;
    }

    private static bool SwaggerEnabled(WebApplication app)
    {
        return app.Environment.IsDevelopment() || app.Configuration.GetValue("Swagger:Enabled", false);
    }
}
