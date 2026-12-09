using System.Runtime.InteropServices;
using PCGuardian.Core.Interfaces;
using PCGuardian.Core.Models;

namespace PCGuardian.Windows;

public sealed class WindowsDriverUpdateScanner : IDriverUpdateScanner
{
    public Task<IReadOnlyList<DriverUpdateOffer>> ScanAsync() => Task.Run(Search);

    private static IReadOnlyList<DriverUpdateOffer> Search()
    {
        var sessionType = Type.GetTypeFromProgID("Microsoft.Update.Session")
            ?? throw new InvalidOperationException("Windows Update Agent is unavailable.");
        dynamic session = Activator.CreateInstance(sessionType)
            ?? throw new InvalidOperationException("Could not start Windows Update Agent.");
        object? searcher = null;
        object? result = null;
        object? updates = null;
        try
        {
            searcher = session.CreateUpdateSearcher();
            result = ((dynamic)searcher).Search("IsInstalled=0 and Type='Driver' and IsHidden=0");
            // OperationResultCode 2 is a successful search. Partial failures must not look like an empty list.
            if ((int)((dynamic)result).ResultCode != 2)
                throw new InvalidOperationException("Windows Update did not complete the driver search successfully.");

            updates = ((dynamic)result).Updates;
            var offers = new List<DriverUpdateOffer>();
            var count = (int)((dynamic)updates).Count;
            for (var index = 0; index < count; index++)
            {
                object update = ((dynamic)updates).Item(index);
                try
                {
                    dynamic offer = update;
                    offers.Add(new DriverUpdateOffer((string)offer.Title, Convert.ToDecimal(offer.MaxDownloadSize), (bool)offer.IsDownloaded));
                }
                finally { Release(update); }
            }
            return offers;
        }
        finally
        {
            Release(updates);
            Release(result);
            Release(searcher);
            Release((object)session);
        }
    }

    private static void Release(object? instance)
    {
        if (instance is not null && Marshal.IsComObject(instance))
            Marshal.ReleaseComObject(instance);
    }
}
