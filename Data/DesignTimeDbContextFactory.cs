using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace SmartWard.Data;

public class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<ApplicationDbContext>
{
    public ApplicationDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<ApplicationDbContext>();
        var conn = Environment.GetEnvironmentVariable("SMARTWARD_DESIGN_CONN")
                   ?? "Host=localhost;Database=smartward_design;Username=postgres;Password=postgres";
        optionsBuilder.UseNpgsql(conn);
        return new ApplicationDbContext(optionsBuilder.Options);
    }
}
