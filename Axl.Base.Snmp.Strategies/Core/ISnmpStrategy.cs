using System;
using System.Collections.Generic;
using Axl.Base.Snmp.Strategies.Models;

namespace Axl.Base.Snmp.Strategies.Core
{
    /// <summary>
    /// Contract for a strongly-typed Strategy profile that maps SNMP data into a domain model TResult.
    /// </summary>
    /// <typeparam name="TResult">Domain result type.</typeparam>
    public interface ISnmpStrategy<TResult>
    {
        /// <summary>
        /// Display name or vendor identifier of the strategy.
        /// </summary>
        string Name { get; }

        /// <summary>
        /// Evaluation order (higher numbers are evaluated earlier).
        /// </summary>
        int Priority { get; }

        /// <summary>
        /// Determines whether this strategy can handle the device given its sysObjectId and sysDescr.
        /// </summary>
        bool CanHandle(string sysObjectId, string sysDescr);

        /// <summary>
        /// OIDs to request in the initial bulk SNMP GET.
        /// </summary>
        IEnumerable<string> GetScalarOids();

        /// <summary>
        /// Subtree roots to walk via SNMP WALK, mapped as Key -> RootOID.
        /// </summary>
        IDictionary<string, string> GetTableRoots();

        /// <summary>
        /// Builds and maps the final strongly-typed result from the gathered execution context.
        /// </summary>
        TResult BuildResult(SnmpExecutionContext context);
    }
}
