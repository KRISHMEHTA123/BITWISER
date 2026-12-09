using PCGuardian.Core.Models;

namespace PCGuardian.Core.Interfaces;

public interface IPerformanceCollector
{
    Task<PerformanceSample> CollectAsync(CancellationToken cancellationToken = default);
}
