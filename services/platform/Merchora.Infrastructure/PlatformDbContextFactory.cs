using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Merchora.Infrastructure;

// Migration generation is offline. Applying migrations requires an explicit connection string.
public sealed class PlatformDbContextFactory : IDesignTimeDbContextFactory<PlatformDbContext>
{
    public PlatformDbContext CreateDbContext(string[] args) => new(new DbContextOptionsBuilder<PlatformDbContext>()
        .UseNpgsql(Environment.GetEnvironmentVariable("ConnectionStrings__Platform") ??
            "Host=127.0.0.1;Database=merchora;Username=merchora")
        .Options);
}
