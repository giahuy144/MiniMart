using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace InventoryService.Data;

public sealed class InventoryDbContextFactory : IDesignTimeDbContextFactory<InventoryDbContext>
{
    public InventoryDbContext CreateDbContext(string[] args)
    {
        var configuration = new ConfigurationBuilder()
            .SetBasePath(Directory.GetCurrentDirectory())
            .AddJsonFile("appsettings.json", optional: false)
            .AddJsonFile("appsettings.Development.json", optional: true)
            .AddEnvironmentVariables()
            .Build();
        var provider = configuration["Database:Provider"] ?? "MySql";
        var connectionString = configuration.GetConnectionString("DefaultConnection");
        var options = new DbContextOptionsBuilder<InventoryDbContext>();

        if (provider.Equals("MySql", StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(connectionString))
                throw new InvalidOperationException("ConnectionStrings:DefaultConnection is required for MySQL.");
            options.UseMySql(connectionString, new MySqlServerVersion(new Version(8, 0, 36)));
        }
        else if (provider.Equals("InMemory", StringComparison.OrdinalIgnoreCase))
        {
            options.UseInMemoryDatabase("MiniMart_InventoryDb");
        }
        else
        {
            throw new InvalidOperationException($"Unsupported Database:Provider '{provider}'.");
        }

        return new InventoryDbContext(options.Options);
    }
}
