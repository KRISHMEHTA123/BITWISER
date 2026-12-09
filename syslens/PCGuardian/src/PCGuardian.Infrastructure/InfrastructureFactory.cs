using Microsoft.EntityFrameworkCore;
using PCGuardian.Core.Interfaces;
using PCGuardian.Infrastructure.Storage;

namespace PCGuardian.Infrastructure;

public static class InfrastructureFactory
{
    public static ISnapshotStore CreateSnapshotStore(string databasePath)
    {
        var options = new DbContextOptionsBuilder<GuardianDbContext>()
            .UseSqlite($"Data Source={databasePath};Pooling=False")
            .Options;
        return new SqliteSnapshotStore(options);
    }
}
