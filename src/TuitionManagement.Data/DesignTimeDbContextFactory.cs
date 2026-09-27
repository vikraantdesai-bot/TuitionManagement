using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace TuitionManagement.Data;

/// <summary>
/// Used only by the EF Core tooling (dotnet ef / Package Manager Console) to build
/// the model at design time and generate migrations. Reads the same appsettings.json
/// as the running application so migrations match runtime configuration.
/// </summary>
public class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var basePath = Directory.GetCurrentDirectory();
        // When run from the solution root, fall back to the project directory.
        var projectDir = Path.Combine(basePath, "src", "TuitionManagement");
        if (!File.Exists(Path.Combine(basePath, "appsettings.json")) && Directory.Exists(projectDir))
            basePath = projectDir;

        var config = new ConfigurationBuilder()
            .SetBasePath(basePath)
            .AddJsonFile("appsettings.json", optional: true)
            .AddEnvironmentVariables()
            .Build();

        var connectionString = config.GetConnectionString("DefaultConnection")
            ?? "Server=localhost;Database=TuitionManagementDB;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=True";

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(connectionString)
            .Options;

        return new AppDbContext(options);
    }
}
