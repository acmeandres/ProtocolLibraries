using System.Collections.Generic;
using Axl.Base.Models;

namespace Axl.Base.Snmp.Core
{
    /// <summary>
    /// Contract for version-specific SNMP protocol executors (V1, V2c, V3).
    /// Decouples higher-level services and factories from underlying SNMP wire drivers.
    /// </summary>
    public interface ISnmpExecutor
    {
        Dictionary<string, string> ExecuteGet(SnmpRequest request, out string error);
        Dictionary<string, string> ExecuteWalk(SnmpRequest request, out string error);
    }
}
