using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Vitals.Data.SqlServer;

/// <summary>
/// Used only by <c>dotnet ef</c>, so making migrations never runs the API's startup and never needs a secret key.
/// Adding a migration does not open the connection, so no SQL Server is needed (this Mac has none).
/// </summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<VitalsDbContext>
{
    public VitalsDbContext CreateDbContext(string[] args)
    {
        var builder = new DbContextOptionsBuilder<VitalsDbContext>();
        VitalsDbOptions.Configure(builder, DatabaseProvider.SqlServer, "Server=(localdb)\\mssqllocaldb;Database=VitalsDesignTime;Trusted_Connection=True;TrustServerCertificate=True");
        return new VitalsDbContext(builder.Options);
    }
}
