using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace CinemaBooking.Infrastructure.Persistence;

/// <summary>Used by dotnet-ef only, to build SQL Server migrations. It never opens a connection.</summary>
internal sealed class AppDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer("Server=localhost,1433;Database=CinemaBooking;Integrated Security=false;TrustServerCertificate=true")
            .Options;

        return new AppDbContext(options);
    }
}
