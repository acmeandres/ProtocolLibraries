using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Axl.Base.Models;

namespace Axl.Base.Interfaces
{
    public interface IOpc : IDisposable
    {
        Task ConnectAsync(System.Threading.CancellationToken cancellationToken = default);
        Task<Result<Dictionary<string, string>>> ReadNodesAsync(List<string> nodeIds, System.Threading.CancellationToken cancellationToken = default);
        Task<Result<Dictionary<string, string>>> BrowseNodesAsync(string rootNodeId, System.Threading.CancellationToken cancellationToken = default);
    }
}

