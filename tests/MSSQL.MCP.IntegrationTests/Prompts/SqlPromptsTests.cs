using MSSQL.MCP.Prompts;
using Xunit;

namespace MSSQL.MCP.IntegrationTests.Prompts;

/// <summary>
/// Tests for MCP prompt templates.
/// These tests validate that prompts return properly structured content
/// for common database tasks.
/// </summary>
public class SqlPromptsTests
{
    #region ExplainTable Tests

    [Fact]
    public void ExplainTable_WithSimpleTableName_ReturnsPromptContainingTableName()
    {
        // Act
        var result = SqlPrompts.ExplainTable("Users");

        // Assert
        Assert.NotNull(result);
        Assert.Contains("Users", result);
        Assert.Contains("INFORMATION_SCHEMA.COLUMNS", result);
    }

    [Fact]
    public void ExplainTable_WithSchemaQualifiedName_ReturnsPromptWithFullName()
    {
        // Act
        var result = SqlPrompts.ExplainTable("dbo.Users");

        // Assert
        Assert.NotNull(result);
        Assert.Contains("dbo.Users", result);
        // Should extract just 'Users' for INFORMATION_SCHEMA query
        Assert.Contains("TABLE_NAME = 'Users'", result);
    }

    [Fact]
    public void ExplainTable_ReturnsPromptWithForeignKeyInstructions()
    {
        // Act
        var result = SqlPrompts.ExplainTable("Orders");

        // Assert
        Assert.NotNull(result);
        Assert.Contains("foreign_keys", result);
        Assert.Contains("relationships", result.ToLowerInvariant());
    }

    [Fact]
    public void ExplainTable_ReturnsPromptWithIndexInstructions()
    {
        // Act
        var result = SqlPrompts.ExplainTable("Users");

        // Assert
        Assert.NotNull(result);
        Assert.Contains("sys.indexes", result);
    }

    #endregion

    #region WriteQuery Tests

    [Fact]
    public void WriteQuery_WithDescription_ReturnsPromptContainingDescription()
    {
        // Act
        var result = SqlPrompts.WriteQuery("find all active users who placed orders in the last 30 days");

        // Assert
        Assert.NotNull(result);
        Assert.Contains("find all active users who placed orders in the last 30 days", result);
    }

    [Fact]
    public void WriteQuery_ReturnsPromptWithSchemaDiscoveryInstructions()
    {
        // Act
        var result = SqlPrompts.WriteQuery("get total sales by category");

        // Assert
        Assert.NotNull(result);
        Assert.Contains("INFORMATION_SCHEMA.TABLES", result);
        Assert.Contains("INFORMATION_SCHEMA.COLUMNS", result);
    }

    [Fact]
    public void WriteQuery_ReturnsPromptWithBestPracticeGuidance()
    {
        // Act
        var result = SqlPrompts.WriteQuery("list all products");

        // Assert
        Assert.NotNull(result);
        // Should recommend explicit column names
        Assert.Contains("explicit column names", result.ToLowerInvariant());
        // Should recommend JOINs
        Assert.Contains("JOIN", result);
        // Should recommend ORDER BY
        Assert.Contains("ORDER BY", result);
    }

    #endregion

    #region OptimizeQuery Tests

    [Fact]
    public void OptimizeQuery_WithQuery_ReturnsPromptContainingQuery()
    {
        // Arrange
        var query = "SELECT * FROM Users WHERE Name LIKE '%john%'";

        // Act
        var result = SqlPrompts.OptimizeQuery(query);

        // Assert
        Assert.NotNull(result);
        Assert.Contains(query, result);
    }

    [Fact]
    public void OptimizeQuery_ReturnsPromptWithExecutionPlanInstructions()
    {
        // Act
        var result = SqlPrompts.OptimizeQuery("SELECT * FROM Users");

        // Assert
        Assert.NotNull(result);
        Assert.Contains("SHOWPLAN_TEXT", result);
    }

    [Fact]
    public void OptimizeQuery_ReturnsPromptWithIndexAnalysis()
    {
        // Act
        var result = SqlPrompts.OptimizeQuery("SELECT * FROM Users WHERE Email = 'test@test.com'");

        // Assert
        Assert.NotNull(result);
        Assert.Contains("missing_index", result);
        Assert.Contains("sargability", result.ToLowerInvariant());
    }

    [Fact]
    public void OptimizeQuery_ReturnsPromptWithOptimizationCategories()
    {
        // Act
        var result = SqlPrompts.OptimizeQuery("SELECT u.*, o.* FROM Users u JOIN Orders o ON u.Id = o.UserId");

        // Assert
        Assert.NotNull(result);
        // Should mention various optimization areas
        Assert.Contains("JOIN", result);
        Assert.Contains("SELECT", result);
    }

    #endregion
}
