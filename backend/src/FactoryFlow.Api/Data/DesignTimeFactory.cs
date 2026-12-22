using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace FactoryFlow.Api.Data;

/// <summary>Used by `dotnet ef` to generate PostgreSQL migrations without running the app.</summary>
public class DesignTimeFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=localhost;Database=factoryflow;Username=factory;Password=factory")
            .Options);
}
