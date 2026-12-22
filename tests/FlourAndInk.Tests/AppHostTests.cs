using Aspire.Hosting;
using Aspire.Hosting.Testing;
using Npgsql;
using Xunit;

public class AppHostTests
{
    [Fact]
    public async Task CookbookCoverIsServedWhenPostgresIsReady()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(3));
        var token = timeout.Token;
        var builder = await DistributedApplicationTestingBuilder.CreateAsync<Program>(token);
        await using var app = await builder.BuildAsync(token);
        await app.StartAsync(token);

        await app.ResourceNotifications.WaitForResourceHealthyAsync("cookbook", token);
        var connection = await app.GetConnectionStringAsync("cookbook", token);
        await using var database = NpgsqlDataSource.Create(connection!);
        await using var query = database.CreateCommand("select current_database()");
        Assert.Equal("cookbook", await query.ExecuteScalarAsync(token));

        await app.ResourceNotifications.WaitForResourceHealthyAsync("web", token);
        using var client = app.CreateHttpClient("web");
        Assert.Equal("Healthy", await client.GetStringAsync("/health", token));
        Assert.Contains("<title>Flour &amp; Ink</title>", await client.GetStringAsync("/", token));
    }
}
