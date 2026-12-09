using PCGuardian.Core.Models;

namespace PCGuardian.Core.Interfaces;

public interface IDriverInventoryCollector
{
    Task<IReadOnlyList<DriverInformation>> CollectAsync(CancellationToken cancellationToken = default);
}
