using System.ComponentModel;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Server;
using MSSQL.MCP.Database;

namespace MSSQL.MCP.Resources;

/// <summary>
/// MCP resources that expose database metadata as read-only, URI-addressable data.
/// Resources allow AI agents to discover and browse database structure without
/// executing ad-hoc queries.
/// </summary>
[McpServerResourceType]
public class DatabaseResources(ISqlConnectionFactory connectionFactory, ILogger<DatabaseResources> logger)
{
    [McpServerResource(UriTemplate = "mssql://schemas", Name = "Database Schemas", MimeType = "application/json"),
     Description("List all schemas in the connected SQL Server database.")]
    public async Task<string> GetSchemas(CancellationToken cancellationToken = default)
    {
        logger.LogInformation("Fetching database schemas");

        try
        {
            await using var connection = await connectionFactory.CreateOpenConnectionAsync(cancellationToken);
            var query = @"
                SELECT SCHEMA_NAME, SCHEMA_OWNER
                FROM INFORMATION_SCHEMA.SCHEMATA
                WHERE SCHEMA_NAME NOT IN ('sys', 'INFORMATION_SCHEMA', 'guest')
                ORDER BY SCHEMA_NAME";

            await using var command = new SqlCommand(query, connection);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);

            var schemas = new List<object>();
            while (await reader.ReadAsync(cancellationToken))
            {
                schemas.Add(new
                {
                    name = reader.GetString(0),
                    owner = reader.GetString(1)
                });
            }

            return JsonSerializer.Serialize(new { schemas }, new JsonSerializerOptions { WriteIndented = true });
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to fetch schemas");
            return JsonSerializer.Serialize(new { error = ex.Message });
        }
    }

    [McpServerResource(UriTemplate = "mssql://schemas/{schema}/tables", Name = "Schema Tables", MimeType = "application/json"),
     Description("List all tables in a specific schema with row counts.")]
    public async Task<string> GetTables(
        [Description("The schema name (e.g., 'dbo')")] string schema,
        CancellationToken cancellationToken = default)
    {
        logger.LogInformation("Fetching tables for schema: {Schema}", schema);

        try
        {
            await using var connection = await connectionFactory.CreateOpenConnectionAsync(cancellationToken);
            var query = @"
                SELECT 
                    t.TABLE_NAME,
                    ISNULL(p.rows, 0) AS ROW_COUNT
                FROM INFORMATION_SCHEMA.TABLES t
                LEFT JOIN (
                    SELECT 
                        SCHEMA_NAME(o.schema_id) AS schema_name,
                        o.name AS table_name,
                        SUM(p.rows) AS rows
                    FROM sys.objects o
                    JOIN sys.partitions p ON o.object_id = p.object_id
                    WHERE o.type = 'U' AND p.index_id IN (0,1)
                    GROUP BY o.schema_id, o.name
                ) p ON t.TABLE_SCHEMA = p.schema_name AND t.TABLE_NAME = p.table_name
                WHERE t.TABLE_TYPE = 'BASE TABLE' AND t.TABLE_SCHEMA = @Schema
                ORDER BY t.TABLE_NAME";

            await using var command = new SqlCommand(query, connection);
            command.Parameters.AddWithValue("@Schema", schema);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);

            var tables = new List<object>();
            while (await reader.ReadAsync(cancellationToken))
            {
                tables.Add(new
                {
                    name = reader.GetString(0),
                    rowCount = reader.GetInt64(1)
                });
            }

            return JsonSerializer.Serialize(new { schema, tables }, new JsonSerializerOptions { WriteIndented = true });
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to fetch tables for schema: {Schema}", schema);
            return JsonSerializer.Serialize(new { error = ex.Message });
        }
    }

    [McpServerResource(UriTemplate = "mssql://schemas/{schema}/tables/{table}/columns", Name = "Table Columns", MimeType = "application/json"),
     Description("Get detailed column definitions for a specific table including data types, nullability, and defaults.")]
    public async Task<string> GetTableDefinition(
        [Description("The schema name (e.g., 'dbo')")] string schema,
        [Description("The table name (e.g., 'Users')")] string table,
        CancellationToken cancellationToken = default)
    {
        logger.LogInformation("Fetching table definition for {Schema}.{Table}", schema, table);

        try
        {
            await using var connection = await connectionFactory.CreateOpenConnectionAsync(cancellationToken);
            var query = @"
                SELECT 
                    COLUMN_NAME,
                    DATA_TYPE,
                    CHARACTER_MAXIMUM_LENGTH,
                    IS_NULLABLE,
                    COLUMN_DEFAULT,
                    ORDINAL_POSITION
                FROM INFORMATION_SCHEMA.COLUMNS
                WHERE TABLE_SCHEMA = @Schema AND TABLE_NAME = @Table
                ORDER BY ORDINAL_POSITION";

            await using var command = new SqlCommand(query, connection);
            command.Parameters.AddWithValue("@Schema", schema);
            command.Parameters.AddWithValue("@Table", table);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);

            var columns = new List<object>();
            while (await reader.ReadAsync(cancellationToken))
            {
                columns.Add(new
                {
                    name = reader.GetString(0),
                    dataType = reader.GetString(1),
                    maxLength = reader.IsDBNull(2) ? (int?)null : reader.GetInt32(2),
                    isNullable = reader.GetString(3) == "YES",
                    defaultValue = reader.IsDBNull(4) ? null : reader.GetString(4),
                    position = reader.GetInt32(5)
                });
            }

            return JsonSerializer.Serialize(new { schema, table, columns },
                new JsonSerializerOptions { WriteIndented = true });
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to fetch table definition for {Schema}.{Table}", schema, table);
            return JsonSerializer.Serialize(new { error = ex.Message });
        }
    }
}
