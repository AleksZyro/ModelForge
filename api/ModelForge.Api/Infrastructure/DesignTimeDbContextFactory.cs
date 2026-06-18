using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ModelForge.Api.Infrastructure;

public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<ModelForgeDbContext>
{
    public ModelForgeDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<ModelForgeDbContext>();
        var connectionString = Environment.GetEnvironmentVariable("DATABASE_CONNECTION_STRING")
            ?? "Host=localhost;Port=5432;Database=modelforge;Username=modelforge;Password=modelforge";

        optionsBuilder.UseNpgsql(connectionString);
        return new ModelForgeDbContext(optionsBuilder.Options);
    }
}
