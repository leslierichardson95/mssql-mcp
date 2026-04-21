using System.ComponentModel;
using ModelContextProtocol.Server;

namespace MSSQL.MCP.Prompts;

/// <summary>
/// MCP prompt templates that help AI agents perform common database tasks.
/// These prompts provide structured guidance for explaining schemas,
/// writing queries, and optimizing SQL.
/// </summary>
[McpServerPromptType]
public static class SqlPrompts
{
    [McpServerPrompt, Description("Generate a prompt that explains the structure and purpose of a database table, including its columns, data types, and relationships.")]
    public static string ExplainTable(
        [Description("The name of the table to explain (e.g., 'dbo.Users' or 'Users')")] string tableName)
    {
        return $"""
            Please explain the following database table in detail:
            
            Table: {tableName}
            
            Instructions:
            1. First, run this query to get the table's column definitions:
               SELECT COLUMN_NAME, DATA_TYPE, IS_NULLABLE, CHARACTER_MAXIMUM_LENGTH, COLUMN_DEFAULT
               FROM INFORMATION_SCHEMA.COLUMNS
               WHERE TABLE_NAME = '{ExtractTableName(tableName)}'
               ORDER BY ORDINAL_POSITION
            
            2. Then check for indexes and constraints:
               SELECT i.name AS IndexName, i.type_desc AS IndexType, 
                      STRING_AGG(c.name, ', ') AS Columns
               FROM sys.indexes i
               JOIN sys.index_columns ic ON i.object_id = ic.object_id AND i.index_id = ic.index_id
               JOIN sys.columns c ON ic.object_id = c.object_id AND ic.column_id = c.column_id
               WHERE i.object_id = OBJECT_ID('{tableName}')
               GROUP BY i.name, i.type_desc
            
            3. Check for foreign key relationships:
               SELECT fk.name AS ForeignKey,
                      OBJECT_NAME(fk.parent_object_id) AS FromTable,
                      COL_NAME(fkc.parent_object_id, fkc.parent_column_id) AS FromColumn,
                      OBJECT_NAME(fk.referenced_object_id) AS ToTable,
                      COL_NAME(fkc.referenced_object_id, fkc.referenced_column_id) AS ToColumn
               FROM sys.foreign_keys fk
               JOIN sys.foreign_key_columns fkc ON fk.object_id = fkc.constraint_object_id
               WHERE fk.parent_object_id = OBJECT_ID('{tableName}')
                  OR fk.referenced_object_id = OBJECT_ID('{tableName}')
            
            Based on the results, provide:
            - A summary of the table's purpose
            - Description of each column and its role
            - Key relationships with other tables
            - Any notable indexes or constraints
            """;
    }

    [McpServerPrompt, Description("Generate a prompt that helps write a SQL SELECT query based on a natural language description of the desired data.")]
    public static string WriteQuery(
        [Description("A natural language description of the data you want to retrieve (e.g., 'find all active users who placed orders in the last 30 days')")] string description)
    {
        return $"""
            Please write a T-SQL SELECT query for the following request:
            
            "{description}"
            
            Instructions:
            1. First, examine the available tables:
               SELECT TABLE_SCHEMA, TABLE_NAME 
               FROM INFORMATION_SCHEMA.TABLES 
               WHERE TABLE_TYPE = 'BASE TABLE'
            
            2. For relevant tables, check their columns:
               SELECT TABLE_NAME, COLUMN_NAME, DATA_TYPE 
               FROM INFORMATION_SCHEMA.COLUMNS
               WHERE TABLE_NAME IN (/* relevant tables */)
            
            3. Write a query that:
               - Uses explicit column names (avoid SELECT *)
               - Includes appropriate JOINs for related tables
               - Adds WHERE clauses for filtering
               - Uses ORDER BY for meaningful sorting
               - Includes comments explaining complex logic
            
            4. Provide the final query and a brief explanation of how it works.
            """;
    }

    [McpServerPrompt, Description("Generate a prompt that analyzes a SQL query and suggests performance optimizations.")]
    public static string OptimizeQuery(
        [Description("The T-SQL query to analyze and optimize")] string sqlQuery)
    {
        return $"""
            Please analyze and optimize the following T-SQL query:
            
            ```sql
            {sqlQuery}
            ```
            
            Instructions:
            1. First, get the estimated execution plan:
               SET SHOWPLAN_TEXT ON
               GO
               {sqlQuery}
               GO
               SET SHOWPLAN_TEXT OFF
            
            2. Check for missing indexes that could help:
               SELECT 
                   mig.index_group_handle,
                   mid.statement AS TableName,
                   mid.equality_columns,
                   mid.inequality_columns,
                   mid.included_columns,
                   migs.avg_user_impact
               FROM sys.dm_db_missing_index_groups mig
               JOIN sys.dm_db_missing_index_group_stats migs ON mig.index_group_handle = migs.group_handle
               JOIN sys.dm_db_missing_index_details mid ON mig.index_handle = mid.index_handle
               WHERE mid.database_id = DB_ID()
            
            3. Analyze and suggest improvements for:
               - Index usage and missing indexes
               - JOIN efficiency and order
               - WHERE clause sargability
               - Unnecessary columns in SELECT
               - Potential for query rewriting (e.g., EXISTS vs IN)
               - Parameter sniffing concerns
            
            4. Provide the optimized query with explanations for each change.
            """;
    }

    private static string ExtractTableName(string fullTableName)
    {
        var parts = fullTableName.Split('.');
        return parts[^1]; // Return the last part (table name without schema)
    }
}
