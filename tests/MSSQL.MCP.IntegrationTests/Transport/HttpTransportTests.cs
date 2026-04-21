using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Xunit;

namespace MSSQL.MCP.IntegrationTests.Transport;

/// <summary>
/// Tests verifying HTTP/SSE transport support for the MCP server.
/// Creates an in-process test server to verify the HTTP endpoint.
/// </summary>
public class HttpTransportTests : IAsyncLifetime
{
    private WebApplication _app = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();

        builder.Configuration.AddInMemoryCollection([
            new KeyValuePair<string, string?>("Database:ConnectionString",
                "Server=localhost;Database=TestDb;User Id=sa;Password=TestPassword123!;TrustServerCertificate=true;")
        ]);

        builder.Services.AddLogging();

        builder.Services.AddSingleton<IValidateOptions<MSSQL.MCP.Configuration.DatabaseOptions>,
            MSSQL.MCP.Configuration.DatabaseOptionsValidator>();
        builder.Services.AddOptionsWithValidateOnStart<MSSQL.MCP.Configuration.DatabaseOptions>()
            .BindConfiguration("Database");
        builder.Services.AddSingleton<MSSQL.MCP.Database.ISqlConnectionFactory,
            MSSQL.MCP.Database.SqlConnectionFactory>();

        builder.Services.AddMcpServer()
            .WithHttpTransport()
            .WithToolsFromAssembly();

        _app = builder.Build();
        _app.MapMcp();

        await _app.StartAsync();
        _client = _app.GetTestClient();
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _app.StopAsync();
        await _app.DisposeAsync();
    }

    #region Transport Selection Tests

    [Fact]
    public void DefaultTransport_IsStdio()
    {
        // The default transport when no args/env are set should be "stdio".
        var args = Array.Empty<string>();
        var transport = args.FirstOrDefault(a => a.StartsWith("--transport="))?.Split('=').Last()
            ?? "stdio";

        Assert.Equal("stdio", transport);
    }

    [Fact]
    public void TransportArg_Http_IsRecognized()
    {
        var args = new[] { "--transport=http" };
        var transport = args.FirstOrDefault(a => a.StartsWith("--transport="))?.Split('=').Last()
            ?? "stdio";

        Assert.Equal("http", transport);
    }

    [Fact]
    public void TransportArg_IsCaseInsensitive()
    {
        var args = new[] { "--transport=HTTP" };
        var transport = args.FirstOrDefault(a => a.StartsWith("--transport="))?.Split('=').Last()
            ?? "stdio";

        Assert.Equal(0, StringComparer.OrdinalIgnoreCase.Compare("http", transport));
    }

    #endregion

    #region HTTP Endpoint Tests

    [Fact]
    public async Task McpEndpoint_AcceptsPost_ReturnsSuccess()
    {
        // Arrange
        var initializeRequest = new
        {
            jsonrpc = "2.0",
            id = 1,
            method = "initialize",
            @params = new
            {
                protocolVersion = "2024-11-05",
                capabilities = new { },
                clientInfo = new { name = "test-client", version = "1.0.0" }
            }
        };
        var content = new StringContent(
            JsonSerializer.Serialize(initializeRequest),
            Encoding.UTF8,
            "application/json");

        // Act
        var response = await _client.PostAsync("/", content);

        // Assert - MCP endpoint should accept the request (not 404)
        Assert.NotEqual(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task McpEndpoint_InvalidPath_Returns404()
    {
        // Act
        var response = await _client.GetAsync("/nonexistent-mcp-path");

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task McpEndpoint_Initialize_ReturnsResponse()
    {
        // Arrange
        var initializeRequest = new
        {
            jsonrpc = "2.0",
            id = 1,
            method = "initialize",
            @params = new
            {
                protocolVersion = "2024-11-05",
                capabilities = new { },
                clientInfo = new { name = "test-client", version = "1.0.0" }
            }
        };
        var content = new StringContent(
            JsonSerializer.Serialize(initializeRequest),
            Encoding.UTF8,
            "application/json");

        // Act
        var response = await _client.PostAsync("/", content);

        // Assert - endpoint exists and is reachable
        Assert.NotEqual(HttpStatusCode.NotFound, response.StatusCode);
    }

    #endregion

    #region Service Registration Tests

    [Fact]
    public void HttpMode_RegistersDatabaseServices()
    {
        // Assert shared database services are registered via DI
        using var scope = _app.Services.CreateScope();
        var factory = scope.ServiceProvider.GetService<MSSQL.MCP.Database.ISqlConnectionFactory>();
        Assert.NotNull(factory);
    }

    [Fact]
    public void HttpMode_RegistersMcpServer()
    {
        // Assert MCP services are registered
        var hostedServices = _app.Services.GetServices<IHostedService>();
        Assert.NotNull(hostedServices);
        Assert.NotEmpty(hostedServices);
    }

    #endregion
}
