using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using MSSQL.MCP.IntegrationTests.Infrastructure;
using MSSQL.MCP.Resources;
using Xunit;

namespace MSSQL.MCP.IntegrationTests.Resources;

/// <summary>
/// Integration tests for MCP database resources.
/// Uses Testcontainers SQL Server to validate resources return real database metadata.
/// </summary>
[Collection("Database")]
public class DatabaseResourcesTests(DatabaseTestFixture fixture) : IAsyncLifetime
{
    private readonly DatabaseResources _resources = new(
        fixture.ConnectionFactory, NullLogger<DatabaseResources>.Instance);

    public async Task InitializeAsync()
    {
        await fixture.CreateTestDatabaseAsync();
    }

    public async Task DisposeAsync()
    {
        await fixture.CleanupTestDataAsync();
    }

    #region GetSchemas Tests

    [Fact]
    public async Task GetSchemas_ReturnsJsonWithSchemas()
    {
        // Act
        var result = await _resources.GetSchemas();

        // Assert
        Assert.NotNull(result);
        var doc = JsonDocument.Parse(result);
        Assert.True(doc.RootElement.TryGetProperty("schemas", out var schemas));
        Assert.True(schemas.GetArrayLength() > 0);
    }

    [Fact]
    public async Task GetSchemas_ContainsDboSchema()
    {
        // Act
        var result = await _resources.GetSchemas();

        // Assert
        var doc = JsonDocument.Parse(result);
        var schemas = doc.RootElement.GetProperty("schemas");
        var schemaNames = schemas.EnumerateArray()
            .Select(s => s.GetProperty("name").GetString())
            .ToList();

        Assert.Contains("dbo", schemaNames);
    }

    [Fact]
    public async Task GetSchemas_ContainsTestSchema()
    {
        // Act
        var result = await _resources.GetSchemas();

        // Assert
        var doc = JsonDocument.Parse(result);
        var schemas = doc.RootElement.GetProperty("schemas");
        var schemaNames = schemas.EnumerateArray()
            .Select(s => s.GetProperty("name").GetString())
            .ToList();

        Assert.Contains("TestSchema", schemaNames);
    }

    [Fact]
    public async Task GetSchemas_ExcludesSystemSchemas()
    {
        // Act
        var result = await _resources.GetSchemas();

        // Assert
        var doc = JsonDocument.Parse(result);
        var schemas = doc.RootElement.GetProperty("schemas");
        var schemaNames = schemas.EnumerateArray()
            .Select(s => s.GetProperty("name").GetString())
            .ToList();

        Assert.DoesNotContain("sys", schemaNames);
        Assert.DoesNotContain("INFORMATION_SCHEMA", schemaNames);
    }

    #endregion

    #region GetTables Tests

    [Fact]
    public async Task GetTables_ForDboSchema_ReturnsUsersAndOrders()
    {
        // Act
        var result = await _resources.GetTables("dbo");

        // Assert
        var doc = JsonDocument.Parse(result);
        var tables = doc.RootElement.GetProperty("tables");
        var tableNames = tables.EnumerateArray()
            .Select(t => t.GetProperty("name").GetString())
            .ToList();

        Assert.Contains("Users", tableNames);
        Assert.Contains("Orders", tableNames);
    }

    [Fact]
    public async Task GetTables_ForTestSchema_ReturnsProducts()
    {
        // Act
        var result = await _resources.GetTables("TestSchema");

        // Assert
        var doc = JsonDocument.Parse(result);
        var tables = doc.RootElement.GetProperty("tables");
        var tableNames = tables.EnumerateArray()
            .Select(t => t.GetProperty("name").GetString())
            .ToList();

        Assert.Contains("Products", tableNames);
    }

    [Fact]
    public async Task GetTables_IncludesRowCounts()
    {
        // Act
        var result = await _resources.GetTables("dbo");

        // Assert
        var doc = JsonDocument.Parse(result);
        var tables = doc.RootElement.GetProperty("tables");
        var usersTable = tables.EnumerateArray()
            .First(t => t.GetProperty("name").GetString() == "Users");

        Assert.True(usersTable.GetProperty("rowCount").GetInt64() > 0);
    }

    [Fact]
    public async Task GetTables_IncludesSchemaInResponse()
    {
        // Act
        var result = await _resources.GetTables("dbo");

        // Assert
        var doc = JsonDocument.Parse(result);
        Assert.Equal("dbo", doc.RootElement.GetProperty("schema").GetString());
    }

    #endregion

    #region GetTableDefinition Tests

    [Fact]
    public async Task GetTableDefinition_ForUsersTable_ReturnsColumns()
    {
        // Act
        var result = await _resources.GetTableDefinition("dbo", "Users");

        // Assert
        var doc = JsonDocument.Parse(result);
        var columns = doc.RootElement.GetProperty("columns");
        Assert.True(columns.GetArrayLength() > 0);

        var columnNames = columns.EnumerateArray()
            .Select(c => c.GetProperty("name").GetString())
            .ToList();

        Assert.Contains("Id", columnNames);
        Assert.Contains("Name", columnNames);
        Assert.Contains("Email", columnNames);
    }

    [Fact]
    public async Task GetTableDefinition_IncludesDataTypes()
    {
        // Act
        var result = await _resources.GetTableDefinition("dbo", "Users");

        // Assert
        var doc = JsonDocument.Parse(result);
        var columns = doc.RootElement.GetProperty("columns");
        var nameColumn = columns.EnumerateArray()
            .First(c => c.GetProperty("name").GetString() == "Name");

        Assert.Equal("nvarchar", nameColumn.GetProperty("dataType").GetString());
    }

    [Fact]
    public async Task GetTableDefinition_IncludesNullability()
    {
        // Act
        var result = await _resources.GetTableDefinition("dbo", "Users");

        // Assert
        var doc = JsonDocument.Parse(result);
        var columns = doc.RootElement.GetProperty("columns");

        // Name column is NOT NULL
        var nameColumn = columns.EnumerateArray()
            .First(c => c.GetProperty("name").GetString() == "Name");
        Assert.False(nameColumn.GetProperty("isNullable").GetBoolean());

        // CreatedDate column IS NULL (nullable)
        var createdDateColumn = columns.EnumerateArray()
            .First(c => c.GetProperty("name").GetString() == "CreatedDate");
        Assert.True(createdDateColumn.GetProperty("isNullable").GetBoolean());
    }

    [Fact]
    public async Task GetTableDefinition_IncludesSchemaAndTableInResponse()
    {
        // Act
        var result = await _resources.GetTableDefinition("dbo", "Users");

        // Assert
        var doc = JsonDocument.Parse(result);
        Assert.Equal("dbo", doc.RootElement.GetProperty("schema").GetString());
        Assert.Equal("Users", doc.RootElement.GetProperty("table").GetString());
    }

    [Fact]
    public async Task GetTableDefinition_ForTestSchemaProducts_ReturnsColumns()
    {
        // Act
        var result = await _resources.GetTableDefinition("TestSchema", "Products");

        // Assert
        var doc = JsonDocument.Parse(result);
        var columns = doc.RootElement.GetProperty("columns");
        var columnNames = columns.EnumerateArray()
            .Select(c => c.GetProperty("name").GetString())
            .ToList();

        Assert.Contains("Name", columnNames);
        Assert.Contains("Price", columnNames);
        Assert.Contains("Category", columnNames);
    }

    #endregion
}
