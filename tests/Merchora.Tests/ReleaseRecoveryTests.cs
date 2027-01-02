using System.Net;
using Merchora.Infrastructure;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Merchora.Tests;

public sealed class ReleaseRecoveryTests
{
    [Fact]
    public async Task RestoreOwnedSnapshotBeforeReturningToService()
    {
        await using var factory=new ApiFactory {SeedStore=true};
        using var client=factory.CreateClient();
        using var scope=factory.Services.CreateScope();
        var db=scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var live=Assert.IsType<SqliteConnection>(db.Database.GetDbConnection());
        Assert.Equal(":memory:",new SqliteConnectionStringBuilder(live.ConnectionString).DataSource);
        await using var backup=new SqliteConnection("Data Source=:memory:");
        await backup.OpenAsync();
        async Task Check(HttpStatusCode ready)
        {
            Assert.Equal(ready,(await client.GetAsync("/health/ready")).StatusCode);
            Assert.Equal(HttpStatusCode.OK,(await client.GetAsync("/health/live")).StatusCode);
        }
        await Check(HttpStatusCode.OK);
        var before=await db.Stores.AsNoTracking().Select(s=>s.Id).ToArrayAsync();
        Assert.NotEmpty(before);
        live.BackupDatabase(backup);
        await db.Database.ExecuteSqlRawAsync("ALTER TABLE \"StoreMemberships\" RENAME TO \"UnavailableMemberships\"");
        await Check(HttpStatusCode.ServiceUnavailable);
        backup.BackupDatabase(live);
        await Check(HttpStatusCode.OK);
        Assert.Equal(before,await db.Stores.AsNoTracking().Select(s=>s.Id).ToArrayAsync());
    }
}
