using Azure;
using CoreHelpers.WindowsAzure.Storage.Table.Tests.Models;

namespace CoreHelpers.WindowsAzure.Storage.Table.Tests;

public class ITS25GetEntity
{
    private readonly IStorageContext _context;

    public ITS25GetEntity(IStorageContext context)
    {
        _context = context;
        _context.AddAttributeMapper<DemoEntityQuery>();
        _context.SetTableNamePrefix("Get" + Guid.NewGuid().ToString("N"));
    }

    [Theory]
    [InlineData("partition", "row")]
    [InlineData("München's", "O'Brien 東京")]
    public async Task ReadsOnlyTheExactKeyPair(string partitionKey, string rowKey)
    {
        await _context.CreateTableAsync<DemoEntityQuery>();
        try
        {
            await _context.InsertOrReplaceAsync(new DemoEntityQuery { P = "other", R = rowKey });
            await _context.InsertOrReplaceAsync(new DemoEntityQuery { P = partitionKey, R = "other" });
            Assert.Null(await _context.GetAsync<DemoEntityQuery>(partitionKey, rowKey));

            await _context.InsertOrReplaceAsync(new DemoEntityQuery
            {
                P = partitionKey, R = rowKey, StringField = "match", LongField = 42
            });

            var result = await _context.GetAsync<DemoEntityQuery>(partitionKey, rowKey);
            Assert.NotNull(result);
            Assert.Equal(partitionKey, result.P);
            Assert.Equal(rowKey, result.R);
            Assert.Equal("match", result.StringField);
            Assert.Equal(42L, result.LongField);
        }
        finally
        {
            await _context.DropTableAsync<DemoEntityQuery>();
        }
    }

    [Fact]
    public async Task MissingTableRespectsAutoCreateWithoutCreatingTheTable()
    {
        var error = await Assert.ThrowsAsync<RequestFailedException>(
            () => _context.GetAsync<DemoEntityQuery>("p", "r"));
        Assert.Equal("TableNotFound", error.ErrorCode);

        _context.EnableAutoCreateTable();
        Assert.Null(await _context.GetAsync<DemoEntityQuery>("p", "r"));
        Assert.False(await _context.ExistsTableAsync<DemoEntityQuery>());
    }

    [Theory]
    [InlineData(null, "r", "partitionKey")]
    [InlineData("", "r", "partitionKey")]
    [InlineData("p", null, "rowKey")]
    [InlineData("p", "", "rowKey")]
    public async Task RejectsMissingKeys(string? partitionKey, string? rowKey, string parameter)
    {
        var error = await Assert.ThrowsAnyAsync<ArgumentException>(
            () => _context.GetAsync<DemoEntityQuery>(partitionKey, rowKey));
        Assert.Equal(parameter, error.ParamName);
    }
}
