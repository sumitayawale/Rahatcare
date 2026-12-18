using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ElderCare.Api.Data;

/// <summary>
/// CR-010: used only by the `dotnet ef` tools (migrations add / script), so they don't need to start the web host
/// (which requires a JWT key). The connection string here is irrelevant for generating migrations or scripts.
/// </summary>
public class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseSqlite("Data Source=eldercare.db").Options);
}

/// <summary>CR-043: the same for the PostgreSQL migrations (`dotnet ef … --context PostgresDbContext`); no server needed.</summary>
public class PostgresDesignTimeDbContextFactory : IDesignTimeDbContextFactory<PostgresDbContext>
{
    public PostgresDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<PostgresDbContext>().UseNpgsql("Host=localhost;Database=design_time_only").Options);
}
