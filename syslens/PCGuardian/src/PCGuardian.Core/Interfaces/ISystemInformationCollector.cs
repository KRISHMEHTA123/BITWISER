using PCGuardian.Core.Models;

namespace PCGuardian.Core.Interfaces;

public interface ISystemInformationCollector
{
    Task<SystemSnapshot> CollectAsync(CancellationToken cancellationToken = default);
}
