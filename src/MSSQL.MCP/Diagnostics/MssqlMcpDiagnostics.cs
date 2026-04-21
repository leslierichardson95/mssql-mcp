using System.Diagnostics;

namespace MSSQL.MCP.Diagnostics;

/// <summary>
/// Central diagnostics definitions for OpenTelemetry tracing.
/// Provides an ActivitySource for creating spans across MCP tool operations.
/// </summary>
public static class MssqlMcpDiagnostics
{
    public const string ActivitySourceName = "MSSQL.MCP";
    public const string Version = "0.1.1";

    public static readonly ActivitySource ActivitySource = new(ActivitySourceName, Version);

    // Semantic convention tag names
    public static class Tags
    {
        public const string DbSystem = "db.system";
        public const string DbOperation = "db.operation.name";
        public const string DbStatement = "db.statement";
        public const string McpTool = "mcp.tool.name";
        public const string DbRowsAffected = "db.response.rows_affected";
    }

    // Standard values
    public static class Values
    {
        public const string DbSystemMssql = "mssql";
    }
}
