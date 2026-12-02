using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace EventManagement.Infrastructure.Persistence;

/// <summary>
/// Used only by the `dotnet ef` CLI so migrations are always generated for SQL Server
/// (the production provider), regardless of the local dev provider.
/// Override with the EF_CONNECTION environment variable if needed.
/// </summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var connection = Environment.GetEnvironmentVariable("EF_CONNECTION")
            ?? "Server=(localdb)\\MSSQLLocalDB;Database=EventManagementDb;Trusted_Connection=True;MultipleActiveResultSets=true";

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(connection)
            .Options;

        return new AppDbContext(options);
    }
}
