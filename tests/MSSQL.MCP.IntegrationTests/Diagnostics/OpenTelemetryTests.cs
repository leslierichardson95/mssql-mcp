using System.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using MSSQL.MCP.Database;
using MSSQL.MCP.Diagnostics;
using MSSQL.MCP.IntegrationTests.Infrastructure;
using MSSQL.MCP.Tools;
using OpenTelemetry;
using OpenTelemetry.Trace;
using Xunit;

namespace MSSQL.MCP.IntegrationTests.Diagnostics;

/// <summary>
/// Tests verifying OpenTelemetry instrumentation emits activities
/// with correct attributes for MCP tool operations.
/// Requires Docker for Testcontainers SQL Server.
/// </summary>
[Collection("Database")]
public class OpenTelemetryTests(DatabaseTestFixture fixture) : IAsyncLifetime, IDisposable
{
    private readonly List<Activity> _exportedActivities = new();
    private TracerProvider? _tracerProvider;
    private SqlExecutionTool _tool = null!;

    public async Task InitializeAsync()
    {
        await fixture.CreateTestDatabaseAsync();

        _tracerProvider = Sdk.CreateTracerProviderBuilder()
            .AddSource(MssqlMcpDiagnostics.ActivitySourceName)
            .SetSampler(new AlwaysOnSampler())
            .AddInMemoryExporter(_exportedActivities)
            .Build();

        _tool = new SqlExecutionTool(fixture.ConnectionFactory, NullLogger<SqlExecutionTool>.Instance);
    }

    public async Task DisposeAsync()
    {
        await fixture.CleanupTestDataAsync();
    }

    public void Dispose()
    {
        _tracerProvider?.Dispose();
    }

    #region Activity Emission Tests

    [Fact]
    public async Task ExecuteSql_EmitsActivity()
    {
        // Act
        await _tool.ExecuteSql("SELECT 1");
        _tracerProvider!.ForceFlush();

        // Assert
        var activity = _exportedActivities.FirstOrDefault(a => a.OperationName == "ExecuteSql");
        Assert.NotNull(activity);
    }

    [Fact]
    public async Task ListTables_EmitsActivity()
    {
        // Act
        await _tool.ListTables();
        _tracerProvider!.ForceFlush();

        // Assert
        var activity = _exportedActivities.FirstOrDefault(a => a.OperationName == "ListTables");
        Assert.NotNull(activity);
    }

    [Fact]
    public async Task ListSchemas_EmitsActivity()
    {
        // Act
        await _tool.ListSchemas();
        _tracerProvider!.ForceFlush();

        // Assert
        var activity = _exportedActivities.FirstOrDefault(a => a.OperationName == "ListSchemas");
        Assert.NotNull(activity);
    }

    #endregion

    #region Activity Tag Tests

    [Fact]
    public async Task ExecuteSql_SetsDbSystemTag()
    {
        // Act
        await _tool.ExecuteSql("SELECT 1");
        _tracerProvider!.ForceFlush();

        // Assert
        var activity = _exportedActivities.First(a => a.OperationName == "ExecuteSql");
        Assert.Equal("mssql", activity.GetTagItem(MssqlMcpDiagnostics.Tags.DbSystem)?.ToString());
    }

    [Fact]
    public async Task ExecuteSql_SetsMcpToolTag()
    {
        // Act
        await _tool.ExecuteSql("SELECT 1");
        _tracerProvider!.ForceFlush();

        // Assert
        var activity = _exportedActivities.First(a => a.OperationName == "ExecuteSql");
        Assert.Equal("ExecuteSql", activity.GetTagItem(MssqlMcpDiagnostics.Tags.McpTool)?.ToString());
    }

    [Fact]
    public async Task ExecuteSql_SelectQuery_SetsOperationTag()
    {
        // Act
        await _tool.ExecuteSql("SELECT * FROM dbo.Users");
        _tracerProvider!.ForceFlush();

        // Assert
        var activity = _exportedActivities.First(a => a.OperationName == "ExecuteSql");
        Assert.Equal("SELECT", activity.GetTagItem(MssqlMcpDiagnostics.Tags.DbOperation)?.ToString());
    }

    [Fact]
    public async Task ExecuteSql_InsertQuery_SetsOperationTag()
    {
        // Act
        await _tool.ExecuteSql("INSERT INTO dbo.Users (Name, Email) VALUES ('OTelTest', 'otel@test.com')");
        _tracerProvider!.ForceFlush();

        // Assert
        var activity = _exportedActivities.First(a => a.OperationName == "ExecuteSql");
        Assert.Equal("EXECUTE", activity.GetTagItem(MssqlMcpDiagnostics.Tags.DbOperation)?.ToString());
    }

    [Fact]
    public async Task ExecuteSql_SetsDbStatementTag()
    {
        // Act
        var query = "SELECT 1 AS Value";
        await _tool.ExecuteSql(query);
        _tracerProvider!.ForceFlush();

        // Assert
        var activity = _exportedActivities.First(a => a.OperationName == "ExecuteSql");
        Assert.Equal(query, activity.GetTagItem(MssqlMcpDiagnostics.Tags.DbStatement)?.ToString());
    }

    [Fact]
    public async Task ListTables_SetsDbSystemAndOperationTags()
    {
        // Act
        await _tool.ListTables();
        _tracerProvider!.ForceFlush();

        // Assert
        var activity = _exportedActivities.First(a => a.OperationName == "ListTables");
        Assert.Equal("mssql", activity.GetTagItem(MssqlMcpDiagnostics.Tags.DbSystem)?.ToString());
        Assert.Equal("SELECT", activity.GetTagItem(MssqlMcpDiagnostics.Tags.DbOperation)?.ToString());
        Assert.Equal("ListTables", activity.GetTagItem(MssqlMcpDiagnostics.Tags.McpTool)?.ToString());
    }

    #endregion

    #region Error Handling Tests

    [Fact]
    public async Task ExecuteSql_OnError_SetsErrorStatus()
    {
        // Act - query an invalid table to trigger a SQL error
        await _tool.ExecuteSql("SELECT * FROM NonExistentTable123");
        _tracerProvider!.ForceFlush();

        // Assert
        var activity = _exportedActivities.First(a => a.OperationName == "ExecuteSql");
        Assert.Equal(ActivityStatusCode.Error, activity.Status);
    }

    [Fact]
    public async Task ExecuteSql_OnSuccess_DoesNotSetErrorStatus()
    {
        // Act
        await _tool.ExecuteSql("SELECT 1");
        _tracerProvider!.ForceFlush();

        // Assert
        var activity = _exportedActivities.First(a => a.OperationName == "ExecuteSql");
        Assert.NotEqual(ActivityStatusCode.Error, activity.Status);
    }

    #endregion
}

/// <summary>
/// Unit tests for ActivitySource configuration that don't require a database.
/// </summary>
public class MssqlMcpDiagnosticsTests
{
    [Fact]
    public void ActivitySource_HasCorrectName()
    {
        Assert.Equal("MSSQL.MCP", MssqlMcpDiagnostics.ActivitySource.Name);
    }

    [Fact]
    public void ActivitySource_HasCorrectVersion()
    {
        Assert.Equal("0.1.1", MssqlMcpDiagnostics.ActivitySource.Version);
    }
}
