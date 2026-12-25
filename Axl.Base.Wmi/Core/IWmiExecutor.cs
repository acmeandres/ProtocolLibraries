using System.Collections.Generic;
using Axl.Base.Models;

namespace Axl.Base.Wmi.Core
{
    /// <summary>
    /// Contract for WMI query execution engines. Decouples WmiService from System.Management.
    /// </summary>
    public interface IWmiExecutor
    {
        List<Dictionary<string, string>> Execute(WmiRequest request, out string error);
    }
}
