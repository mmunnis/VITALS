using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Vitals.Data.Sqlite;

/// <summary>
/// Used only by <c>dotnet ef</c>, so making migrations never runs the API's startup and never needs a secret key.
/// Adding a migration does not open the connection.
/// </summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<VitalsDbContext>
{
    public VitalsDbContext CreateDbContext(string[] args)
    {
        var builder = new DbContextOptionsBuilder<VitalsDbContext>();
        VitalsDbOptions.Configure(builder, DatabaseProvider.Sqlite, "Data Source=vitals-design-time.db");
        return new VitalsDbContext(builder.Options);
    }
}
