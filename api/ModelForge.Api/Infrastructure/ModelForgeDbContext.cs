using Microsoft.EntityFrameworkCore;
using ModelForge.Api.Domain;

namespace ModelForge.Api.Infrastructure;

public sealed class ModelForgeDbContext(DbContextOptions<ModelForgeDbContext> options) : DbContext(options)
{
    public DbSet<ApplicationSetting> ApplicationSettings => Set<ApplicationSetting>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<BenchmarkCase> BenchmarkCases => Set<BenchmarkCase>();
    public DbSet<BenchmarkJob> BenchmarkJobs => Set<BenchmarkJob>();
    public DbSet<BenchmarkResult> BenchmarkResults => Set<BenchmarkResult>();
    public DbSet<BenchmarkRun> BenchmarkRuns => Set<BenchmarkRun>();
    public DbSet<BenchmarkRunModel> BenchmarkRunModels => Set<BenchmarkRunModel>();
    public DbSet<BenchmarkSuite> BenchmarkSuites => Set<BenchmarkSuite>();
    public DbSet<BenchmarkSuiteTag> BenchmarkSuiteTags => Set<BenchmarkSuiteTag>();
    public DbSet<EvaluationDetail> EvaluationDetails => Set<EvaluationDetail>();
    public DbSet<ModelEndpoint> ModelEndpoints => Set<ModelEndpoint>();
    public DbSet<ModelEndpointSecret> ModelEndpointSecrets => Set<ModelEndpointSecret>();
    public DbSet<ModelEndpointTag> ModelEndpointTags => Set<ModelEndpointTag>();
    public DbSet<ProviderRequest> ProviderRequests => Set<ProviderRequest>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Tag> Tags => Set<Tag>();
    public DbSet<User> Users => Set<User>();
    public DbSet<UserSettings> UserSettings => Set<UserSettings>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<User>().HasIndex(x => x.Email).IsUnique();
        modelBuilder.Entity<RefreshToken>().HasIndex(x => x.TokenHash).IsUnique();
        modelBuilder.Entity<ModelEndpoint>().HasIndex(x => new { x.UserId, x.DisplayName });
        modelBuilder.Entity<ModelEndpointSecret>().HasIndex(x => x.ModelEndpointId).IsUnique();
        modelBuilder.Entity<BenchmarkSuite>().HasIndex(x => new { x.UserId, x.Name });
        modelBuilder.Entity<BenchmarkCase>().HasIndex(x => new { x.BenchmarkSuiteId, x.SortOrder }).IsUnique();
        modelBuilder.Entity<BenchmarkRun>().HasIndex(x => new { x.UserId, x.Status, x.CreatedAt });
        modelBuilder.Entity<BenchmarkRunModel>().HasIndex(x => new { x.BenchmarkRunId, x.ModelEndpointId }).IsUnique();
        modelBuilder.Entity<BenchmarkJob>().HasIndex(x => new { x.Status, x.AvailableAt });
        modelBuilder.Entity<BenchmarkJob>().HasIndex(x => new { x.BenchmarkRunId, x.Status });
        modelBuilder.Entity<BenchmarkJob>().HasIndex(x => new { x.BenchmarkRunModelId, x.BenchmarkCaseId, x.SequenceNumber }).IsUnique();
        modelBuilder.Entity<BenchmarkResult>().HasIndex(x => x.BenchmarkJobId).IsUnique();
        modelBuilder.Entity<Tag>().HasIndex(x => new { x.UserId, x.Slug }).IsUnique();
        modelBuilder.Entity<ApplicationSetting>().HasIndex(x => x.Key).IsUnique();
        modelBuilder.Entity<UserSettings>().HasIndex(x => x.UserId).IsUnique();

        modelBuilder.Entity<BenchmarkSuiteTag>().HasKey(x => new { x.BenchmarkSuiteId, x.TagId });
        modelBuilder.Entity<ModelEndpointTag>().HasKey(x => new { x.ModelEndpointId, x.TagId });

        modelBuilder.Entity<BenchmarkRun>()
            .Property(x => x.Visibility)
            .HasDefaultValue("private");

        modelBuilder.Entity<User>()
            .HasOne(x => x.Settings)
            .WithOne(x => x.User)
            .HasForeignKey<UserSettings>(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<ModelEndpoint>()
            .HasOne(x => x.Secret)
            .WithOne(x => x.ModelEndpoint)
            .HasForeignKey<ModelEndpointSecret>(x => x.ModelEndpointId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<ProviderRequest>()
            .HasOne(x => x.BenchmarkJob)
            .WithMany()
            .HasForeignKey(x => x.BenchmarkJobId)
            .OnDelete(DeleteBehavior.SetNull);

        modelBuilder.Entity<BenchmarkResult>()
            .HasOne(x => x.ProviderRequest)
            .WithMany()
            .HasForeignKey(x => x.ProviderRequestId)
            .OnDelete(DeleteBehavior.SetNull);

        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            var enumProperties = entityType.ClrType
                .GetProperties()
                .Where(property => property.PropertyType.IsEnum);

            foreach (var property in enumProperties)
            {
                modelBuilder.Entity(entityType.ClrType)
                    .Property(property.Name)
                    .HasConversion<string>();
            }
        }
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        TouchTrackedEntities();
        return base.SaveChangesAsync(cancellationToken);
    }

    public override int SaveChanges()
    {
        TouchTrackedEntities();
        return base.SaveChanges();
    }

    private void TouchTrackedEntities()
    {
        var utcNow = DateTimeOffset.UtcNow;
        var entries = ChangeTracker.Entries<EntityBase>();

        foreach (var entry in entries)
        {
            if (entry.State == EntityState.Added)
            {
                entry.Entity.CreatedAt = utcNow;
                entry.Entity.UpdatedAt = utcNow;
                entry.Entity.ConcurrencyToken = Guid.NewGuid().ToString("N");
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.UpdatedAt = utcNow;
                entry.Entity.ConcurrencyToken = Guid.NewGuid().ToString("N");
            }
        }
    }
}
