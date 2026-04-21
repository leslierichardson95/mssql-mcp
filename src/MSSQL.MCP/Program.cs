using Akka.Hosting;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using MSSQL.MCP.Configuration;
using MSSQL.MCP.Database;
using MSSQL.MCP.Actors;

var transport = args.FirstOrDefault(a => a.StartsWith("--transport="))?.Split('=').Last()
    ?? Environment.GetEnvironmentVariable("MSSQL_MCP_TRANSPORT")
    ?? "stdio";

if (string.Equals(transport, "http", StringComparison.OrdinalIgnoreCase))
{
    var builder = WebApplication.CreateBuilder(args);

    builder.Configuration.AddEnvironmentVariables();
    builder.Configuration.AddInMemoryCollection([
        new KeyValuePair<string, string?>("Database:ConnectionString",
            Environment.GetEnvironmentVariable("MSSQL_CONNECTION_STRING"))
    ]);

    ConfigureSharedServices(builder.Services, builder.Configuration);

    builder.Services.AddMcpServer()
        .WithHttpTransport()
        .WithToolsFromAssembly();

    var app = builder.Build();
    app.MapMcp();
    await app.RunAsync();
}
else
{
    var hostBuilder = new HostBuilder();

    hostBuilder
        .ConfigureAppConfiguration((context, configBuilder) =>
        {
            configBuilder.AddEnvironmentVariables();
            configBuilder.AddInMemoryCollection([
                new KeyValuePair<string, string?>("Database:ConnectionString",
                    Environment.GetEnvironmentVariable("MSSQL_CONNECTION_STRING"))
            ]);
        })
        .ConfigureServices((context, services) =>
        {
            ConfigureSharedServices(services, context.Configuration);

            services.AddMcpServer()
                .WithStdioServerTransport()
                .WithToolsFromAssembly();
        });

    var host = hostBuilder.Build();
    await host.RunAsync();
}

/// <summary>
/// Registers shared services used by both stdio and HTTP transport modes.
/// </summary>
static void ConfigureSharedServices(IServiceCollection services, IConfiguration configuration)
{
    services.AddLogging(builder =>
    {
        builder.AddConsole(consoleLogOptions =>
        {
            consoleLogOptions.LogToStandardErrorThreshold = Microsoft.Extensions.Logging.LogLevel.Trace;
        });
    });

    services.AddSingleton<IValidateOptions<DatabaseOptions>, DatabaseOptionsValidator>();
    services.AddOptionsWithValidateOnStart<DatabaseOptions>()
        .BindConfiguration("Database");

    services.AddSingleton<ISqlConnectionFactory, SqlConnectionFactory>();

    services.AddAkka("MSSQLMcpActorSystem", (builder, sp) =>
    {
        builder
            .ConfigureLoggers(configBuilder =>
            {
                configBuilder.ClearLoggers();
                configBuilder.AddLoggerFactory();
            })
            .WithActors((system, registry, resolver) =>
            {
                var dbValidationActorProps = resolver.Props<DatabaseValidationActor>();
                system.ActorOf(dbValidationActorProps, "database-validation");
            });
    });
}

/// <summary>
/// Enables WebApplicationFactory-based integration tests.
/// </summary>
public partial class Program { }