using PCGuardian.Core.Models;

namespace PCGuardian.Core.Interfaces;

public interface IDriverUpdateScanner
{
    Task<IReadOnlyList<DriverUpdateOffer>> ScanAsync();
}
