using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace TaskList.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddTaskDatabase(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<DatabaseOptions>()
            .Bind(configuration.GetSection(DatabaseOptions.SectionName))
            .Validate(
                options => DatabaseConfiguration.IsSqlite(options.Provider) || DatabaseConfiguration.IsSqlServer(options.Provider),
                "Database:Provider must be 'Sqlite' or 'SqlServer'.")
            .Validate(
                options => !string.IsNullOrWhiteSpace(options.ConnectionString),
                "Database:ConnectionString is required.")
            .ValidateOnStart();

        services.AddDbContext<TaskDbContext>((serviceProvider, options) =>
        {
            var database = serviceProvider.GetRequiredService<IOptions<DatabaseOptions>>().Value;
            DatabaseConfiguration.ConfigureProvider(options, database);

            var environment = serviceProvider.GetRequiredService<IHostEnvironment>();
            if (environment.IsDevelopment())
            {
                options.EnableDetailedErrors();
            }
        });

        services.AddHostedService<DatabaseMigrationHostedService>();
        return services;
    }
}
